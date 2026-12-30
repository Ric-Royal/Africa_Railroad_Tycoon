using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;
using V = Godot.Vector3;

// Geometry is batched per moving object or scenery sector instead of one draw per sleeper or tree.
internal sealed class ScenicMesh
{
    readonly List<V> vertices = new();
    readonly List<V> normals = new();
    readonly List<Color> colors = new();
    readonly List<int> indices = new();
    public static Color Tint(int rgb) => new Color((rgb>>16 & 255) / 255f, (rgb>>8 & 255) / 255f, (rgb & 255) / 255f);
    public static int Shade(int rgb, float light) =>
        (Math.Clamp((int)((rgb>>16 & 255) * light),0,255) << 16)
        | (Math.Clamp((int)((rgb>>8 & 255) * light),0,255) << 8)
        | Math.Clamp((int)((rgb & 255) * light),0,255);

    void Vert(V p, V n, Color color)
    {
        vertices.Add(p); normals.Add(n); colors.Add(color);
    }
    // Godot's front faces have clockwise winding.
    public void Quad(V a, V b, V c, V d, V outwards, int rgb)
    {
        V normal = (b - a).Cross(c - a).Normalized();
        if (normal.Dot(outwards) < 0) { (b,d) = (d,b); normal = -normal; }
        var color = Tint(rgb); int start = vertices.Count;
        Vert(a,normal,color); Vert(b,normal,color); Vert(c,normal,color); Vert(d,normal,color);
        indices.Add(start); indices.Add(start+2); indices.Add(start+1);
        indices.Add(start); indices.Add(start+3); indices.Add(start+2);
    }
    public void Tri(V a, V b, V c, V outwards, int rgb)
    {
        V normal = (b - a).Cross(c - a).Normalized();
        if (normal.Dot(outwards) < 0) { (b,c) = (c,b); normal = -normal; }
        var color = Tint(rgb); int start = vertices.Count;
        Vert(a,normal,color); Vert(b,normal,color); Vert(c,normal,color);
        indices.Add(start); indices.Add(start+2); indices.Add(start+1);
    }
    public void Box(float x,float y,float z,float sx,float sy,float sz,int rgb, float yaw=0)
    {
        var axis = yaw==0?V.Right : new V(Cos(yaw),0,-Sin(yaw));
        var side = yaw==0?V.Back : new V(Sin(yaw),0,Cos(yaw));
        Block(new(x,y,z),axis*(sx/2),V.Up*(sy/2),side*(sz/2),rgb);
    }
    void Block(V p,V ux,V uy,V uz,int rgb)
    {
        V a=p-ux-uy-uz, b=p+ux-uy-uz, c=p+ux+uy-uz, d=p-ux+uy-uz;
        V e=p-ux-uy+uz, f=p+ux-uy+uz, g=p+ux+uy+uz, h=p-ux+uy+uz;
        Quad(a,b,c,d,-uz,rgb); Quad(e,f,g,h,uz,rgb); Quad(b,c,g,f,ux,rgb);
        Quad(a,d,h,e,-ux,rgb); Quad(d,c,g,h,uy,rgb); Quad(a,b,f,e,-uy,rgb);
    }
    public void Beam(V a,V b,float thickness,int rgb,float width=0)
    {
        V v=(b-a)*.5f, dir=v.Normalized(), axis=Abs(dir.Y)>.96f?V.Right:V.Up;
        V z=dir.Cross(axis).Normalized();
        Block((a+b)*.5f,v,z.Cross(dir)*(thickness/2),z*((width==0?thickness:width)/2),rgb);
    }
    public void Cyl(V a,V b,float r,int rgb,int n=10,float endRadius=-1)
    {
        V axis=(b-a).Normalized();
        V u=axis.Cross(Abs(axis.Y)>.96f?V.Right:V.Up).Normalized();
        V v=axis.Cross(u);
        float top=endRadius<0?r:endRadius;
        V q=u;
        for(int i=1;i<=n;i++)
        {
            float ang=i*Tau/n;
            V t=u*Cos(ang)+v*Sin(ang);
            if (top==0) Tri(a+r*q,a+r*t,b,q+t,rgb);
            else {
                Quad(a+r*q,a+r*t,b+top*t,b+top*q,q+t,rgb);
                Tri(b,b+top*t,b+top*q,axis,rgb);
            }
            Tri(a,a+r*q,a+r*t,-axis,rgb);
            q=t;
        }
    }
    public void Ellipsoid(float x,float y,float z,float rx,float ry,float rz,int rgb,int n=8,float tilt=0)
    {
        V p=new(x,y,z), bottom=p-V.Up*ry, top=p+V.Up*ry;
        V Vertex(float a,float h)=>p+new V(Cos(a)*rx,h*ry,Sin(a)*rz);
        float step=Tau/n;
        V l=Vertex(tilt,-.35f), h=Vertex(tilt+step*.45f,.38f);
        for(int i=1;i<=n;i++)
        {
            V r=Vertex(tilt+step*i,-.35f), k=Vertex(tilt+step*(i+.45f),.38f);
            Tri(bottom,l,r,V.Down,rgb); Tri(h,k,top,V.Up,rgb);
            Tri(l,r,h,(l+r+h)/3-p,rgb); Tri(h,k,r,(h+k+r)/3-p,rgb);
            l=r; h=k;
        }
    }
    public void Taper(float y,float y2,float x,float z,float sx,float sz,float sx2,float sz2,int rgb,float topOffset=0)
    {
        V a=new(x-sx/2,y,z-sz/2), b=new(x+sx/2,y,z-sz/2), c=new(x+sx/2,y,z+sz/2), d=new(x-sx/2,y,z+sz/2);
        x+=topOffset;
        V e=new(x-sx2/2,y2,z-sz2/2), f=new(x+sx2/2,y2,z-sz2/2), g=new(x+sx2/2,y2,z+sz2/2), h=new(x-sx2/2,y2,z+sz2/2);
        Quad(a,b,c,d,V.Down,rgb); Quad(e,f,g,h,V.Up,rgb);
        Quad(a,b,f,e,V.Forward,rgb); Quad(c,d,h,g,V.Back,rgb);
        Quad(b,c,g,f,V.Right,rgb); Quad(a,d,h,e,V.Left,rgb);
    }
    public ArrayMesh Build(Material material)
    {
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal]=normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color]=colors.ToArray();
        arrays[(int)Mesh.ArrayType.Index]=indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0,material);
        return mesh;
    }
    public static MeshInstance3D Place(Node3D parent,Mesh mesh,float x=0,float y=0,float z=0,float yaw=0)
    {
        var m = new MeshInstance3D { Mesh=mesh, Position=new(x,y,z), Rotation=new(0,yaw,0) };
        parent.AddChild(m);
        return m;
    }
}
