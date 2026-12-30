using System.Buffers.Binary;
using System.Text.Json;

static class Audit
{
    static void Require(bool pass,string detail)
    {
        if(!pass)throw new InvalidDataException(detail);
    }
    static object Scan(string path,bool major)
    {
        using var file=File.OpenRead(path);
        using var r=new BinaryReader(file);
        Require(r.ReadUInt32()==0x314e4641,"Wrong magic");
        int n=r.ReadInt32(),offset=8+n*12;
        var tiles=new (short x,short y,int length)[n];
        HashSet<(short,short)> keys=new();
        for(int i=0;i<n;i++){
            short x=r.ReadInt16(),y=r.ReadInt16();
            Require(keys.Add((x,y)),"Duplicate tile");
            Require(x>=-720&&x<720&&y>=-360&&y<360,"Bad tile");
            Require(offset==r.ReadInt32(),"Noncontiguous tile index");
            int size=r.ReadInt32();Require(size>=12,"Empty tile");
            offset=checked(offset+size);
            tiles[i]=(x,y,size);
        }
        Require(offset==file.Length,"Index length mismatch");
        long[] lines=new long[9],points=new long[9],tags=new long[6];
        byte[] buffer=new byte[tiles.Max(t=>t.length)];
        foreach(var tile in tiles){
            var span=buffer.AsSpan(0,tile.length); file.ReadExactly(span);
            while(!span.IsEmpty){
                int type=span[0],flags=span[1];
                Require(type<=8&&(!major||type is 0 or 2 or 3 or 4),"Bad class");
                Require(flags<64&&(flags<32||type==1),"Bad flags");
                int count=BinaryPrimitives.ReadUInt16LittleEndian(span[2..]);
                Require(count>=2,"Degenerate line");
                span=span[4..]; uint last=0;
                for(int j=0;j<count;j++){
                    uint xy=BinaryPrimitives.ReadUInt32LittleEndian(span);
                    Require(j==0||xy!=last,"Duplicate consecutive position");
                    last=xy;span=span[4..];
                }
                lines[type]++;
                points[type]+=count;
                for(int j=0;j<6;j++)if((flags&(1<<j))!=0)tags[j]++;
            }
        }
        Require(file.Position==file.Length,"Trailing data");
        Console.WriteLine($"Validated {path}: {n:N0} tiles, {lines.Sum():N0} lines, {points.Sum():N0} vertices");
        return new {tiles=n,lines,points,tags};
    }
    public static void Run(string directory)
    {
        object detail=Scan(Path.Combine(directory,"network.bin"),false);
        object regional=Scan(Path.Combine(directory,"network_main.bin"),true);
        File.WriteAllText(Path.Combine(directory,"audit.json"),JsonSerializer.Serialize(new {detail,regional}));
    }
}
