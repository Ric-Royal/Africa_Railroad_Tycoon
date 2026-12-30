using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Numerics;
using System.Runtime.CompilerServices;

// Reader for the Geofabrik January 2020 extract. Reject unsupported encoding
// variants instead of silently interpreting coordinates in the wrong units.
ref struct Proto
{
    public ReadOnlySpan<byte> Data;
    public Proto(ReadOnlySpan<byte> data) => Data=data;
    public bool More => !Data.IsEmpty;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ulong Var()
    {
        if (Data[0]<128) { var x=Data[0]; Data=Data[1..]; return x; }
        ulong n=0;
        for(int shift=0;shift<=63;shift+=7){
            byte x=Data[0]; Data=Data[1..];
            n|=(ulong)(x&127)<<shift;
            if(x<128)return n;
        }
        throw new InvalidDataException("Bad varint");
    }
    public long Delta(){long a=(long)Var();return (a>>1)^-(a&1);}
    public ReadOnlySpan<byte> Bytes(){int n=checked((int)Var());var result=Data[..n];Data=Data[n..];return result;}
    public int Field()=>More?(int)Var():0;
    public void Skip(int key)
    {
        switch(key&7){
            case 0:Var();break;
            case 1:Data=Data[8..];break;
            case 2:Bytes();break;
            case 5:Data=Data[4..];break;
            default:throw new InvalidDataException($"Bad key {key}");
        }
    }
}

static class Pbf
{
    static (string,int) BlobHeader(byte[] data)
    {
        Proto h=new(data);int n=0;string name="";
        while(h.More){
            int key=h.Field();
            switch(key){
                case 10:name=Encoding.UTF8.GetString(h.Bytes());break;
                case 24:n=(int)h.Var();break;
                default:h.Skip(key);break;
            }
        }
        if(n<1||n>32*1024*1024)throw new InvalidDataException("Bad blob length");
        return (name,n);
    }
    static byte[] Unpack(byte[] data)
    {
        Proto b=new(data); int size=0;
        while(b.More){
            int key=b.Field();
            switch(key){
                case 10:return b.Bytes().ToArray();
                case 16:size=(int)b.Var();break;
                case 26:
                    if(size<1||size>32*1024*1024)throw new InvalidDataException("Bad uncompressed size");
                    var raw=b.Bytes();
                    using(var z=new ZLibStream(new MemoryStream(data,data.Length-raw.Length-b.Data.Length,raw.Length),CompressionMode.Decompress)){
                        var bytes=GC.AllocateUninitializedArray<byte>(size);z.ReadExactly(bytes);
                        if(z.ReadByte()!=-1)throw new InvalidDataException("Bad zlib stream");
                        return bytes;
                    }
                default:b.Skip(key);break;
            }
        }
        throw new InvalidDataException("Unsupported PBF compression");
    }
    static void Header(byte[] data)
    {
        Proto h=new(data);
        while(h.More){
            int k=h.Field();
            switch(k){
                case 34:Console.WriteLine("Feature: "+Encoding.UTF8.GetString(h.Bytes()));break;
                case 256:Console.WriteLine("OSM timestamp "+DateTimeOffset.FromUnixTimeSeconds((long)h.Var()).ToString("O"));break;
                default:h.Skip(k);break;
            }
        }
    }
    static IEnumerable<byte[]> Blobs(string path)
    {
        using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,1024*1024,FileOptions.SequentialScan);
        byte[] len=new byte[4];
        while(f.Position<f.Length){
            f.ReadExactly(len);
            int n=BinaryPrimitives.ReadInt32BigEndian(len);
            if(n<=0||n>=65536)throw new InvalidDataException("Bad blob header");
            byte[] h=new byte[n];f.ReadExactly(h);
            var (name,size)=BlobHeader(h);
            byte[] blob=GC.AllocateUninitializedArray<byte>(size); f.ReadExactly(blob);
            if(name=="OSMHeader")Header(Unpack(blob));
            else if(name=="OSMData")yield return blob;
            else throw new InvalidDataException(name);
        }
    }
    public static void Load(string path,Map map)
    {
        int count=0;
        foreach(var batch in Blobs(path).Chunk(64)){
            Parallel.For(0,batch.Length,new ParallelOptions{MaxDegreeOfParallelism=5},i=>batch[i]=Unpack(batch[i]));
            foreach(var block in batch)map.Block(block);
            count+=batch.Length;
            if(count%1024==0) map.Status();
        }
        map.Status();
    }
}

readonly record struct Point(int X,int Y)
{
    public double Lon=>X*1e-7;
    public double Lat=>Y*1e-7;
}

// 64 sparse OSM ids share a bitmap and the base offset into packed vertex
// pages. Sorted node order means a population count resolves the exact offset.
sealed class Nodes
{
    const int Bits=19,Mask=(1<<Bits)-1;
    class Page
    {
        public ulong[] Bits64=new ulong[1<<(Bits-6)];
        public int[] Start=new int[1<<(Bits-6)];
    }
    readonly Page?[] pages=new Page[65536];
    readonly Point[][] coords=new Point[4096][];
    long last=-1;
    public int Count;
    public void Add(long id,Point pt)
    {
        if(id<=last)throw new InvalidDataException("Unsorted node IDs");
        last=id;
        var page=pages[id>>Bits]??=new Page();
        int slot=((int)id&Mask)>>6;
        if(page.Bits64[slot]==0)page.Start[slot]=Count;
        page.Bits64[slot]|=1UL<<(int)id;
        var buf=coords[Count>>Bits]??=GC.AllocateUninitializedArray<Point>(Mask+1);
        buf[Count&Mask]=pt; Count++;
    }
    public int Index(long id)
    {
        var page=pages[id>>Bits];if(page==null)return -1;
        int slot=((int)id&Mask)>>6;
        ulong mask=page.Bits64[slot],bit=1UL<<(int)id;
        return (mask&bit)==0?-1:page.Start[slot]+BitOperations.PopCount(mask&(bit-1));
    }
    public Point this[int index]=>coords[index>>Bits][index&Mask];
}
