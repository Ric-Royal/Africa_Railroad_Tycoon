using Godot;
using System;
using System.IO;
using System.Threading.Tasks;
using AfricaSim;

public partial class Main
{
    static string AssetPath(string name)=>Path.Combine(OS.HasFeature("editor")?ProjectSettings.GlobalizePath("res://"):Path.GetDirectoryName(OS.GetExecutablePath()),"data",name);
    readonly Texture2D[] rasters=new Texture2D[4];
    int groundView;
    bool archiveOn;
    static readonly int[] Covers={0xa0a078,0xdcc27c,0xa8ae70,0x28634b,0xa29c66,0xbfc880,0xd9b881,0x579796,0xc47058,0xe5cba2,0x267193,0xe7eef5};
    static readonly string[] Grounds={"Geography","Elevation","Land use","Works cost"};
    static readonly int[] Hues={0x386856,0x669756,0x9db766,0xcdc573,0xe3b567,0xc47f52,0x97574a,0x99766f,0xf1e6db};
    static readonly int[] Expenses={0x337666,0x6fa16b,0xdbc261,0xd99244,0xb44734,0x752547};
    static int BlendRgb(int a,int b,double t){
        int c=0;
        for(int j=0;j<24;j+=8){
            int h=(a>>j)&255;
            c|=Math.Clamp((int)(h+t*(((b>>j)&255)-h)),0,255)<<j;
        }
        return c;
    }
    static int Ramp(int[] colors,double t){
        double n=Math.Clamp(t,0,1)*(colors.Length-1);int i=Math.Min((int)n,colors.Length-2);
        return BlendRgb(colors[i],colors[i+1],n-i);
    }
    static int ReliefColour(int z,int land,bool river,double dx,double dy,int layer){
        if(land==10)return 0x236280;
        if(river)return 0x408ba4;
        double slope=Math.Sqrt(dx*dx+dy*dy);
        double shade=.96+Math.Clamp((dx+dy)*.0028,-.48,.35);
        int rgb=layer switch{
            1=>Ramp(Hues,Math.Sqrt(Math.Max(0,z)/3700.0)),
            2=>Covers[land],
            _=>Ramp(Expenses,(Survey.Premium[land]+slope*.0052)/1.32)
        };
        return ScenicMesh.Shade(rgb,(float)shade);
    }
    Texture2D Thematic(int layer){
        if(layer==0||Survey.Ground==null)return earth;
        if(rasters[layer]!=null)return rasters[layer];
        const int w=Survey.Width/2,h=Survey.Height/2;
        byte[] pixels=new byte[3*w*h];
        Parallel.For(0,h,new ParallelOptions{MaxDegreeOfParallelism=5},y=>{
            int row=(2*y+1)*Survey.Width;
            double cos=Math.Cos((40-y/30d)*Math.PI/180);
            for(int x=0;x<w;x++){
                int i=row+x*2+1;
                int z=Survey.Elevation(i),land=Survey.Cover(i);
                double dx=(Survey.Elevation(i+1)-Survey.Elevation(i-1))/cos;
                double dy=Survey.Elevation(i+Survey.Width)-Survey.Elevation(i-Survey.Width);
                int color=ReliefColour(z,land,(Survey.Ground[3*i+2]&128)!=0,dx,dy,layer);
                int n=3*(y*w+x);
                pixels[n]=(byte)(color>>16);pixels[n+1]=(byte)(color>>8);pixels[n+2]=(byte)color;
            }
        });
        using var im=Image.CreateFromData(w,h,false,Image.Format.Rgb8,pixels);
        im.GenerateMipmaps();
        return rasters[layer]=ImageTexture.CreateFromImage(im);
    }
    void InitSurveys(){
        string file=AssetPath("ground.bin");
        if(File.Exists(file))Survey.LoadGround(File.OpenRead(file));
        LoadHistory();
    }
    void LayerButtons(){
        Btn(598,100,122,46,"Satellite   V",()=>satelliteOn=!satelliteOn,satelliteOn?2:3,"Switch to NASA Blue Marble imagery");
        Btn(729,100,126,46,"Terrain   T",()=>CycleGround(),groundView>0&&!satelliteOn?2:3,"Cycle elevation, land use, construction costs and geography");
        Btn(864,100,132,46,"2020 map",()=>ToggleHistory(),archiveOn?1:3,"Inspect mapped railway tracks and roads separately from freight services");
        Btn(1005,100,124,46,"3D district",()=>OpenDistrict(Inv(new Vector2(WidthMap*.54f,442))),3,"Explore buildings, ground cover, roads and track around the centre of the map");
    }
    void CycleGround(){
        satelliteOn=false;
        groundView=(groundView+1)%Grounds.Length;
    }
    void GroundLegend(){
        if(groundView>0&&!satelliteOn){
            Box(158,158,435,60,Shade(Dark,.94f),6);
            T(171,181,Grounds[groundView],17,White,bold);
            string info=groundView switch{1=>"Metres above sea level",2=>"Land cover in 2020",_=>"Indicative land and slope premium"};
            T(581,181,info,15,Dust,null,2);
            if(groundView==2){
                int j=0;
                foreach(int i in new[]{1,3,7,8,9}){
                    var x=173+83*j++;
                    DrawCircle(new(x,201),5,ScenicMesh.Tint(Covers[i]));
                    T(x+9,206,i switch{1=>"Farms",3=>"Trees",7=>"Wet",8=>"Urban",_=>"Bare"},15,White);
                }
            }else{
                T(172,207,"0",15,White);
                for(int k=0;k<140;k++)Fill(198+2.24f*k,196,3,10,ScenicMesh.Tint(Ramp(groundView==1?Hues:Expenses,k/139d)));
                T(582,207,groundView==1?"3,700+":"132%+",15,White,null,2);
            }
        }
        if(IsMap(pointer)&&pointer.X>148&&modal==""&&Survey.Ground!=null){
            var p=Inv(pointer);
            if(p.X>=-30&&p.X<=65&&Math.Abs(p.Y)<=40&&(groundView>0&&!satelliteOn||panel=="Build"||archiveOn)){
                var q=Survey.Sample(p.X,-p.Y);
                string note=$"{-p.Y:0.000}°  {p.X:0.000}°    {Survey.Classes[q.Land]}   •   {q.Z:N0} m   •   {q.Slope:0.0}% grade"+(q.River?"   •   River":"");
                Box(158,752,Math.Min(629,TextWidth(note,16,mono)+27),35,Shade(Dark,.96f),5);
                T(171,776,note,16,White,mono,0,606);
            }
        }
        if(archiveOn){
            Box(157,795,515,34,Dark,6);
            T(173,818,"2020 mapped infrastructure   •   "+(zoom<135?"Zoom in for local roads":"Click a road, track or town"),16,Gold,bold);
        }
    }
    void LayerPane(){
        StartPane("Cartography","Map layers");
        int j=0;
        foreach(string layer in new[]{"Network","Volume","Risks"}){
            Btn(A+j*135,199,127,39,layer,()=>{style=layer;archiveOn=false;},!archiveOn&&style==layer?2:0);j++;
        }
        Para(A,264,395,archiveOn?"January 2020 OpenStreetMap. Mapped lines do not guarantee active service.":style switch{
            "Volume"=>"Red shows loads above 65% of capacity. Gold shows moderate traffic.",
            "Risks"=>"Coral marks delayed services and countries facing disruptions.",
            _=>"Heavy outlines mark your freight services. Click a mode to change visibility."
        },16,Pale,2,5);
        j=0;foreach(string name in modes){
            int y=310+41*j++;
            DrawCircle(new(A+10,y+17),7,Tone(name));T(A+31,y+23,name,17);
            Btn(1389,y,185,34,filter.Contains(name)?"Visible":"Hidden",()=>{if(!filter.Add(name))filter.Remove(name);},filter.Contains(name)?5:3);
        }
        for(int i=0;i<4;i++){
            int n=i;
            Btn(A+i%2*202,525+i/2*48,196,41,Grounds[i],()=>{satelliteOn=false;groundView=n;},!satelliteOn&&groundView==i?2:0);
        }
        Btn(A,621,196,44,"Satellite",()=>satelliteOn=!satelliteOn,satelliteOn?2:0);
        Btn(A+202,621,196,44,"2020 roads & rail",ToggleHistory,archiveOn?1:0);
        Btn(A,678,398,44,ownedOnly?"My concessions only":"All operators",()=>{archiveOn=false;ownedOnly=!ownedOnly;});
        Btn(A,734,398,44,"Reset map filters",()=>{ResetFilters();archiveOn=false;groundView=0;satelliteOn=false;},3);
    }
}
