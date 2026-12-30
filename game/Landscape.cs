using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static System.MathF;
using static ScenicMesh;

// Scan-convert the mapped park, water and land-use boundaries at two metres
// for this district. Empty pixels fall through to the independent 2020 grid.
internal partial class District
{
    byte[] fine;
    static readonly int[] mappedUse={0,10,5,3,1,8,8,8,8,8};
    static readonly int[] mappedTone={0,0x277388,0x75994b,0x446641,0xacc065,0xad9e84,0x978b7c,0xa5a5a0,0x887864,0xacac9a};
    void Rasterize(Vector2[] pts,byte use){
        int lo=extent,hi=0;
        for(int k=0;k<pts.Length;k++){
            var p=(Ground(pts[k])+Vector2.One*extent)*.5f;
            pts[k]=p;lo=Math.Min(lo,(int)p.Y);hi=Math.Max(hi,(int)p.Y);
        }
        List<float> nodes=new();
        for(int y=Math.Max(0,lo);y<=Math.Min(extent-1,hi);y++){
            nodes.Clear();
            float sy=y+.5f;
            Vector2 a=pts[^1];
            foreach(var b in pts){
                if((a.Y>sy)!=(b.Y>sy))nodes.Add(a.X+(sy-a.Y)*(b.X-a.X)/(b.Y-a.Y));
                a=b;
            }
            nodes.Sort();
            for(int j=0;j+1<nodes.Count;j+=2){
                int l=Math.Max(0,(int)Ceiling(nodes[j]-.5f)),r=Math.Min(extent,(int)Ceiling(nodes[j+1]-.5f));
                if(l<r)Array.Fill(fine,use,y*extent+l,r-l);
            }
        }
    }
    int Use(float x,float z){
        int i=(int)((x+extent)*.5f),j=(int)((z+extent)*.5f);
        if(i>=0&&i<extent&&j>=0&&j<extent&&fine[j*extent+i]!=0)return mappedUse[fine[j*extent+i]];
        return local.Land(World(x,z));
    }
    Material DistrictMaterial(Rect2 bounds){
        fine=new byte[extent*extent];
        foreach(var p in local.LandShapes(bounds).OrderByDescending(e=>e.use))Rasterize(p.pts,(byte)p.use);
        byte[] rgb=new byte[extent*extent*3];
        for(int z=0;z<extent;z+=4)for(int x=0;x<extent;x+=4){
            int coarse=local.Land(World(2*x-extent,2*z-extent));
            int baseline=groundColours[coarse];
            // Open fields are broken up into parcel-size strips.
            if(coarse is 1 or 2){
                uint seed=unchecked((uint)((x/42)*79397+(z/35)*705829));
                baseline=Shade(baseline,.80f+(seed%23)/63f);
            }
            for(int u=0;u<4;u++)for(int v=0;v<4;v++){
                int off=(z+v)*extent+x+u;
                int color=fine[off]==0?baseline:mappedTone[fine[off]];
                color=Shade(color,R(.968f,1.03f));
                rgb[off*3]=(byte)(color>>16);rgb[off*3+1]=(byte)(color>>8);rgb[off*3+2]=(byte)color;
            }
        }
        using var map=Image.CreateFromData(extent,extent,false,Image.Format.Rgb8,rgb);
        map.GenerateMipmaps();
        var material=new ShaderMaterial{Shader=new Shader{Code=@"
shader_type spatial;
uniform sampler2D land:source_color,filter_linear_mipmap,repeat_disable;
varying vec2 geo;
void vertex(){
    geo=VERTEX.xz/3360.0+vec2(0.5);
}
void fragment(){
    vec3 ground=texture(land,geo).rgb;
    float edge=max(abs(geo.x-0.5),abs(geo.y-0.5));
    ALBEDO=mix(ground, COLOR.rgb, smoothstep(0.485,0.5,edge));
    ROUGHNESS=0.94;
}"}};
        material.SetShaderParameter("land",ImageTexture.CreateFromImage(map));
        return material;
    }
}
