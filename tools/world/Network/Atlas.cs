using System.Buffers.Binary;
using System.Collections;

// A tile contains independent records. Sharing boundary coordinates allows
// adjacent tiles to meet exactly without requiring the original OSM node ID.
sealed class Atlas
{
    const int Unit=2500000;
    readonly Dictionary<(int x,int y),MemoryStream> tiles=new();
    readonly MemoryStream major=new();
    BitArray? seen,shared;
    int[] scratch=new int[4096];
    public void Add(ReadOnlySpan<int> path,Nodes nodes,int type,int flags)
    {
        Tile(path,nodes,type,flags);
        if(type is not (0 or 2 or 3 or 4))return;
        seen??=new BitArray(nodes.Count);shared??=new BitArray(nodes.Count);
        foreach(int i in path){
            if(seen[i])shared[i]=true;
            seen[i]=true;
        }
        major.WriteByte((byte)type);major.WriteByte((byte)flags);
        Span<byte> size=stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(size,path.Length);
        major.Write(size);
        major.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(path));
    }
    static int Cell(double p)=>(int)Math.Floor(p/Unit);
    static uint Encode(int tx,int ty,double x,double y)
    {
        uint u=(uint)Math.Clamp((int)Math.Round((x-tx*Unit)*(65535.0/Unit)),0,65535);
        uint v=(uint)Math.Clamp((int)Math.Round((y-ty*Unit)*(65535.0/Unit)),0,65535);
        return u|(v<<16);
    }
    MemoryStream? current;
    (int,int) last;
    int start;
    uint tip;
    void Finish()
    {
        if(current==null)return;
        int count=((int)current.Length-start-4)/4;
        BinaryPrimitives.WriteUInt16LittleEndian(current.GetBuffer().AsSpan(start+2,2),checked((ushort)count));
        current=null;
    }
    void Edge(int tx,int ty,double x0,double y0,double x1,double y1,int style)
    {
        uint a=Encode(tx,ty,x0,y0),b=Encode(tx,ty,x1,y1);
        if(a==b)return;
        Span<byte> bytes=stackalloc byte[8];
        if(current==null||last!=(tx,ty)||tip!=a){
            Finish();
            last=(tx,ty);
            if(!tiles.TryGetValue(last,out current))tiles.Add(last,current=new MemoryStream());
            start=(int)current.Length;
            BinaryPrimitives.WriteInt32LittleEndian(bytes,style);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes[4..],a);
            current.Write(bytes);
        }
        BinaryPrimitives.WriteUInt32LittleEndian(bytes,b);current.Write(bytes[..4]);tip=b;
    }
    void Tile(ReadOnlySpan<int> path,Nodes nodes,int type,int flags)
    {
        int style=type|(flags<<8);
        var a=nodes[path[0]];
        for(int i=1;i<path.Length;i++){
            var b=nodes[path[i]];
            int tx=Cell(a.X),ty=Cell(a.Y);
            if(tx==Cell(b.X)&&ty==Cell(b.Y))Edge(tx,ty,a.X,a.Y,b.X,b.Y,style);
            else{
                double x=a.X,y=a.Y,dx=b.X-x,dy=b.Y-y;
                int sx=Math.Sign(dx),sy=Math.Sign(dy);
                while(true){
                    double u=dx==0?2:((tx+(sx>0?1:0))*Unit-a.X)/dx;
                    double v=dy==0?2:((ty+(sy>0?1:0))*Unit-a.Y)/dy;
                    double t=Math.Min(1,Math.Min(u,v));
                    double xn=a.X+t*dx,yn=a.Y+t*dy;
                    Edge(tx,ty,x,y,xn,yn,style);
                    if(t>=1)break;
                    if(u<=v)tx+=sx;
                    if(v<=u)ty+=sy;
                    x=xn;y=yn;
                }
            }
            a=b;
        }
        Finish();
    }
    void Simplify(ReadOnlySpan<int> p,Nodes nodes,ref int n)
    {
        if(p.Length<=2){scratch[n++]=p[^1];return;}
        var a=nodes[p[0]];var b=nodes[p[^1]];
        double east=Math.Cos(a.Lat*Math.PI/180)*.011132;
        double dx=(b.X-a.X)*east,dy=(b.Y-a.Y)*.011132;
        double length=dx*dx+dy*dy,best=60*60;
        int split=0;
        for(int i=1;i<p.Length-1;i++){
            var q=nodes[p[i]];
            double x=(q.X-a.X)*east,y=(q.Y-a.Y)*.011132;
            double t=length==0?0:Math.Clamp((x*dx+y*dy)/length,0,1);
            x-=dx*t;y-=dy*t;
            double d=x*x+y*y;
            if(d>best){best=d;split=i;}
        }
        if(split==0){scratch[n++]=p[^1];return;}
        Simplify(p[..(split+1)],nodes,ref n);
        Simplify(p[split..],nodes,ref n);
    }
    void Write(string file)
    {
        var order=tiles.OrderBy(t=>t.Key.y).ThenBy(t=>t.Key.x).ToArray();
        using var output=File.Create(file);
        using var writer=new BinaryWriter(output);
        writer.Write("AFN1"u8);writer.Write(order.Length);
        int offset=8+12*order.Length;
        foreach(var (key,stream) in order){
            writer.Write((short)key.x);writer.Write((short)key.y);
            writer.Write(offset);writer.Write((int)stream.Length);
            offset=checked(offset+(int)stream.Length);
        }
        foreach(var entry in order)entry.Value.WriteTo(output);
        Console.WriteLine($"{file} {order.Length:N0} tiles {offset:N0} bytes");
        tiles.Clear();
    }
    public void Save(string directory,Nodes nodes)
    {
        Write(Path.Combine(directory,"network.bin"));
        var packed=major.GetBuffer().AsSpan(0,(int)major.Length);
        while(!packed.IsEmpty){
            int type=packed[0],flags=packed[1],count=BinaryPrimitives.ReadInt32LittleEndian(packed[2..]);
            var path=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,int>(packed.Slice(6,4*count));
            if(count>scratch.Length)Array.Resize(ref scratch,count);
            packed=packed[(6+4*count)..];
            int n=1,anchor=0;scratch[0]=path[0];
            for(int j=1;j<count;j++){
                if(j<count-1&&!shared![path[j]])continue;
                Simplify(path[anchor..(j+1)],nodes,ref n);
                anchor=j;
            }
            Tile(scratch.AsSpan(0,n),nodes,type,flags);
        }
        Write(Path.Combine(directory,"network_main.bin"));
    }
}
