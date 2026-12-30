using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using AfricaSim;
using static ScenicMesh;
using static System.MathF;
using V=Godot.Vector3;
using Env=Godot.Environment;

internal partial class District : Node3D
{
    public int Footprints,Streets,Tracks,Supplement;
    public string NameHere,LandName;
    public bool Overhead;
    public bool Paused;
    public float Heading=>angle*180/PI;
    public float Altitude=>distance*Sin(Overhead?PI*.5f:pitch);
    readonly Camera3D eye=new(){Fov=43,Near=1,Far=9500};
    Vector2 origin;
    float sx,baseline;
    float yaw=.55f,tilt=.84f,range=1030,angle=.55f,pitch=.84f,distance=1030;
    V center;
    bool drag;
    Neighbourhood local;
    Random rng;
    const int extent=1680;
    const int cell=24;
    const int gap=6;
    readonly HashSet<(int,int)> occupied=new();
    readonly List<(Node3D node,V a,V b,float t,float v)> traffic=new();
    readonly List<(V a,V b,int grade)> segments=new();
    readonly int[] roofs={0xb36543,0x8f4b33,0xafa69a,0x97847a,0xb3babc,0x916a55,0xdfc799,0x6a8788};
    readonly int[] walls={0xf6e5cd,0xdac9a8,0xa56e4c,0xd7c6b5,0xc2a584,0xd9ccbe,0xecece1};
    readonly int[] groundColours={0x9ba34f,0xb8a24f,0x9caa5b,0x386545,0x999950,0x9caa5c,0xb4a369,0x6e9b8a,0xaba28c,0xd7ac72,0x327c90,0xe5f4f0};
    float R(float lo,float hi)=>lo+rng.NextSingle()*(hi-lo);
    int Pick(int[] palette)=>palette[rng.Next(palette.Length)];
    Vector2 World(float x,float z)=>origin+new Vector2(x/sx,z/111195);
    Vector2 Ground(Vector2 p)=>(p-origin)*new Vector2(sx,111195);
    float Alt(float x,float z){var p=World(x,z);return (float)Survey.Sample(p.X,-p.Y).Z-baseline;}
    V At(float x,float z,float dy=0)=>new(x,Alt(x,z)+dy,z);
    V At(Vector2 v,float dy=0)=>At(v.X,v.Y,dy);
    static (int,int) Bin(float x,float z)=>((int)Floor(x/gap),(int)Floor(z/gap));
    void Claim(float x,float z,float radius){
        var (i,j)=Bin(x,z);
        int d=(int)(radius/gap+.6f);
        for(int a=i-d;a<=i+d;a++)for(int b=j-d;b<=j+d;b++)occupied.Add((a,b));
    }
    public void Configure(Vector2 p,string name,RoadTiles atlas,Neighbourhood data,IEnumerable<Link> services,IReadOnlyDictionary<string,City> hubs,bool historical)
    {
        origin=p;NameHere=name;local=data;
        rng=new Random(unchecked((int)(p.X*1e6)^(int)(p.Y*1e7)));
        sx=111195*Cos(p.Y*PI/180);
        baseline=(float)Survey.Sample(p.X,-p.Y).Z;
        LandName=Survey.Classes[local.Land(p)];
        var bounds=new Rect2(World(-extent,-extent),World(extent,extent)-World(-extent,-extent));
        var paint=new StandardMaterial3D{VertexColorUseAsAlbedo=true,VertexColorIsSrgb=true,Roughness=.82f};
        AddChild(new WorldEnvironment{Environment=new Env{
            BackgroundMode=Env.BGMode.Color,BackgroundColor=Tint(0xbbd4d5),
            AmbientLightSource=Env.AmbientSource.Color,AmbientLightColor=Tint(0xd1e1fd),AmbientLightEnergy=.61f,
            TonemapMode=Env.ToneMapper.Aces,TonemapExposure=.72f,
            FogEnabled=true,FogMode=Env.FogModeEnum.Depth,FogDensity=.98f,FogDepthBegin=520,FogDepthEnd=4400,FogDepthCurve=1.6f,
            FogLightColor=Tint(0x9fcad7),FogLightEnergy=.95f,
            SsaoEnabled=true,SsaoRadius=6,SsaoIntensity=2.8f,SsaoPower=1.3f,
            AdjustmentEnabled=true,AdjustmentSaturation=1.12f}});
        AddChild(new DirectionalLight3D{RotationDegrees=new V(-46,-55,0),LightColor=Tint(0xffebc8),
            LightEnergy=1.55f,ShadowEnabled=true,DirectionalShadowMaxDistance=2260,
            ShadowNormalBias=.47f,ShadowBias=.014f,ShadowOpacity=.85f,DirectionalShadowBlendSplits=true});
        var soil=new ScenicMesh();
        Landscape(soil);Place(this,soil.Build(DistrictMaterial(bounds)));
        LandName=Survey.Classes[Use(0,0)];
        var paving=new ScenicMesh();
        foreach(var path in atlas.In(bounds)){
            var pts=path.Points;
            for(int i=1;i<pts.Length;i++)Street(paving,Ground(pts[i-1]),Ground(pts[i]),path.Grade,path.Flags);
        }
        foreach(var s in services.Where(s=>!historical&&s.Owned&&(s.ReadyDays==0||s.PendingVia!=null||s.PendingLevel>0)&&s.Mode is "Rail" or "Road")){
            var a=hubs[s.A];
            Vector2 last=Ground(new Vector2((float)a.Lon,(float)-a.Lat));
            var b=hubs[s.B];
            for(int i=0;i<=s.Via.Count;i++){
                var next=i==s.Via.Count?Ground(new Vector2((float)b.Lon,(float)-b.Lat)):Ground(new Vector2((float)s.Via[i][0],(float)-s.Via[i][1]));
                if((s.PlayerBuilt||s.Realignments>0)&&!s.TracedRoute)Street(paving,last,next,s.Mode=="Rail"?0:3,0,true);
                last=next;
            }
        }
        if(segments.Count>0)Place(this,paving.Build(paint));
        var houses=new ScenicMesh();
        var sorted=local.Structures(bounds).OrderBy(h=>(h.Point-origin).LengthSquared()).Take(12500).ToList();
        foreach(var h in sorted){
            var v=Ground(h.Point);
            if(h.Width<2||h.Length<2)continue;
            float floors=h.Levels;
            if(floors==0){
                bool downtown=h.Type==3||h.Type!=2&&h.Width>15&&h.Length<65&&v.Length()<760;
                floors=downtown?R(2,Min(16,2+h.Width*.35f)):h.Width<10?1:R(1,3.7f);
            }
            Building(houses,v,Min(340,h.Length),Min(175,h.Width),PI/2-h.Heading,Math.Clamp((int)floors,1,74),h.Type);
            Footprints++;
        }
        int budget=Math.Max(0,4400-Footprints/2);
        // Infer individual lots in incompletely mapped built-up pixels.
        foreach(var s in segments.OrderBy(t=>t.a.LengthSquared())){
            if(s.grade<4||s.grade==8||budget<=0)continue;
            var a=new Vector2(s.a.X,s.a.Z);var b=new Vector2(s.b.X,s.b.Z);
            var dir=(b-a).Normalized();float heading=-dir.Angle(),length=a.DistanceTo(b);
            for(float d=9;d<length&&budget>0;d+=R(16,36)){
                foreach(int side in new[]{-1,1}){
                    var v=a+dir*d+dir.Orthogonal()*R(15,24)*side;
                    if(occupied.Contains(Bin(v.X,v.Y))||occupied.Contains(Bin(v.X+6,v.Y))||occupied.Contains(Bin(v.X-6,v.Y)))continue;
                    var cover=Use(v.X,v.Y);
                    if(cover is 3 or 5 or 7 or 10||cover!=8&&rng.Next(30)!=0||cover==8&&Footprints>2400&&rng.Next(6)!=0)continue;
                    Building(houses,v,R(9,17),R(7,12),heading,cover==8?rng.Next(1,4):1,0);
                    Supplement++;budget--;
                }
            }
        }
        if(!historical)AddProjects(houses,hubs,services,paint);
        if(Footprints+Supplement+Projects+NewHomes>0)Place(this,houses.Build(paint));
        var grove=new ScenicMesh();
        int grown=0;
        for(int i=0;i<24500&&grown<6700;i++){
            float x=R(-1590,1590),z=R(-1590,1590);
            var cover=Use(x,z);
            float chance=cover switch{3=>.97f,2=>.35f,4=>.21f,8=>.20f,1=>.075f,5=>.20f,7=>.13f,_=>.008f};
            if(cover==10||R(0,1)>chance||occupied.Contains(Bin(x,z)))continue;
            float ht=cover==3?R(9,23):R(4,12);
            float y=Alt(x,z);
            var green=Shade(cover==3?0x406a37:0x667938,R(.58f,1.22f));
            grove.Box(x,y+ht*.32f,z,ht*.12f,ht*.7f,ht*.1f,0x5b4024);
            grove.Ellipsoid(x,y+ht*.78f,z,ht*.55f,ht*.43f,ht*.50f,green,5);
            grown++;
        }
        if(grown>0)Place(this,grove.Build(paint));
        Vehicles(paint);
        AddChild(eye);eye.Current=true;
        ApplyCamera();
    }
    void Landscape(ScenicMesh m){
        for(int z=-extent;z<extent;z+=cell)for(int x=-extent;x<extent;x+=cell){
            var p=World(x+12,z+12);
            int k=local.Land(p);float tone=R(.976f,1.025f);
            if(k is 1 or 2){
                uint seed=unchecked((uint)((x/96)*79397+(z/72)*705829));
                tone*=.8f+(seed%23)/63f;
            }
            if(k==8)tone*=R(.95f,1.015f);
            var rgb=Shade(groundColours[k],tone);
            var a=At(x,z);var b=At(x+cell,z);var c=At(x+cell,z+cell);var d=At(x,z+cell);
            m.Quad(a,b,c,d,V.Up,rgb);
            if(k==1&&(x/cell)%4==0)m.Beam(a,d,1,0x978c4d,2);
        }
        // Wider, low-resolution ground beyond the district limits.
        for(int z=-6720;z<6720;z+=210)for(int x=-6720;x<6720;x+=210){
            if(x>=-extent&&x<extent&&z>=-extent&&z<extent)continue;
            var p=World(x+105,z+105);
            m.Quad(At(x,z,-1),At(x+210,z,-1),At(x+210,z+210,-1),At(x,z+210,-1),V.Up,groundColours[local.Land(p)]);
        }
    }
    void Street(ScenicMesh m,Vector2 a,Vector2 b,int grade,int flags,bool project=false){
        var clip=new Rect2(-extent,-extent,extent*2,extent*2);
        if((flags&2)!=0)return;
        if(!clip.HasPoint(a)&&!clip.HasPoint(b)){
            if((a.X<-extent&&b.X<-extent)||(a.X>extent&&b.X>extent)||(a.Y<-extent&&b.Y<-extent)||(a.Y>extent&&b.Y>extent))return;
            if(!clip.HasPoint(Geometry2D.GetClosestPointToSegment(Vector2.Zero,a,b)))return;
        }
        var delta=b-a;float length=delta.Length();if(length<.45f)return;
        if(length>extent){
            var dir=delta/length;float foot=Math.Clamp((-a).Dot(dir),0,length);
            b=a+dir*Min(length,foot+2500);a+=dir*Max(0,foot-2500);
        }
        int steps=Math.Clamp((int)Math.Ceiling(a.DistanceTo(b)/49),1,125);
        bool rail=grade<2;
        float width=grade switch{0=>5,1=>3,2=>14,3=>11,4=>9,5=>8,6=>6.5f,7=>5.8f,_=>4};
        if(rail)Tracks++;else Streets++;
        float rise=(flags&1)>0?2.45f:project?.95f:rail?.71f:.38f;
        var start=At(a,rise);
        var right=(b-a).Normalized().Orthogonal();
        var side=new V(right.X,0,right.Y);
        for(int i=1;i<=steps;i++){
            var end=At(a.Lerp(b,(float)i/steps),rise);
            var ext=side*(width*.5f);
            var off=(end-start).Normalized()*.46f;
            m.Quad(start-ext-off,start+ext-off,end+ext+off,end-ext+off,V.Up,rail?0x594942:(flags&8)>0||grade==8?0xaa8055:0x55585b);
            if(rail){
                foreach(var d in new[]{-.78f,.78f}){
                    V railBase=start+side*d+V.Up*.18f;
                    m.Beam(railBase,end+side*d+V.Up*.18f,.24f,project?0xffbf52:0xd1c8ad,.36f);
                }
            }else if(grade<=4){
                var mark=V.Up*.09f;
                m.Quad(start+mark-side*.14f,start+mark+side*.14f,end+mark+side*.14f,end+mark-side*.14f,V.Up,0xe8d489);
            }
            segments.Add((start,end,grade));
            if(segments.Count<55000){
                int n=(int)(start.DistanceTo(end)/5)+1;
                for(int j=0;j<=n;j++){var q=start.Lerp(end,(float)j/n);Claim(q.X,q.Z,width*.52f);}
            }
            start=end;
        }
    }
    void Building(ScenicMesh mesh,Vector2 at,float length,float width,float yaw,int floors,int type){
        float x=at.X,z=at.Y;float h=type==2?Max(floors*4,8):floors*3.5f+.7f;
        float y=Alt(x,z);Claim(x,z,Min(38,Max(length,width)*.61f));
        int wall=Pick(walls),roof=Pick(roofs);
        if(h>23){wall=Pick(new[]{0x647984,0x547583,0x67727c,0x50626a});roof=0xb4b0a4;}
        mesh.Box(x,y+h*.5f-1,z,length,h+2,width,wall,yaw);
        mesh.Box(x,y+h+.24f,z,length+.54f,.61f,width+.54f,roof,yaw);
        if(h>15){
            int jump=at.Length()<750?1:3;
            for(int f=1;f<floors;f+=jump)mesh.Box(x,y+f*3.5f,z,length+.27f,.61f,width+.27f,0xc1bcae,yaw);
            mesh.Box(x,y+h+1.7f,z,length*.36f,3,width*.42f,0x8b857d,yaw);
        }else if(type!=2&&width<19&&length<30&&at.Length()<800){
            var side=new V(Sin(yaw),0,Cos(yaw))*width*.25f;
            var axis=new V(Cos(yaw),0,-Sin(yaw))*length*.51f;
            V top=new(x,y+h+.46f,z);
            foreach(int sign in new[]{1,-1}){
                var outer=top+side*(2*sign);var peak=top+V.Up*Math.Min(3.2f,width*.25f);
                mesh.Quad(outer+axis,outer-axis,peak-axis,peak+axis,V.Up,roof);
                mesh.Tri(top+axis,outer+axis,peak+axis,axis,wall);
                mesh.Tri(top-axis,outer-axis,peak-axis,-axis,wall);
            }
        }
    }
    void Vehicles(Material mat){
        var fleet=new ArrayMesh[4];
        for(int i=0;i<4;i++){
            var car=new ScenicMesh();
            car.Box(0,.97f,0,4.8f,1.5f,2.1f,new[]{0xe8e9e0,0xb23923,0x477495,0xeda52b}[i]);
            car.Box(-.36f,1.9f,0,2.65f,.47f,1.85f,0x334747);fleet[i]=car.Build(mat);
        }
        foreach(var s in segments.Where(s=>s.grade is >=2 and <8&&(s.a-s.b).LengthSquared()>740).OrderBy(s=>(s.a+s.b).LengthSquared()).Take(390)){
            if(rng.Next(3)!=0)continue;
            var u=Place(this,fleet[rng.Next(4)]);
            var off=(s.b-s.a).Normalized().Cross(V.Up)*1.4f;
            u.Rotation=new V(0,-Atan2(s.b.Z-s.a.Z,s.b.X-s.a.X),0);
            traffic.Add((u,s.a+off,s.b+off,R(0,1),R(4,9)/s.a.DistanceTo(s.b)));
        }
    }
    public void CameraInput(InputEvent e){
        if(e is InputEventMouseButton m){
            if(m.ButtonIndex==MouseButton.Left)drag=m.Pressed;
            if(!m.Pressed)return;
            if(m.ButtonIndex==MouseButton.WheelUp)range=Max(125,range*.81f);
            if(m.ButtonIndex==MouseButton.WheelDown)range=Min(1680,range/.81f);
            if(m.ButtonIndex==MouseButton.Middle){range=1030;center=V.Zero;tilt=.84f;yaw=.55f;Overhead=false;}
        }
        if(drag&&e is InputEventMouseMotion d){
            yaw-=d.Relative.X*.006f;
            tilt=Math.Clamp(tilt+d.Relative.Y*.006f,.43f,1.41f);
        }
    }
    void ApplyCamera(){
        float h=Overhead?PI/2:pitch;
        var d=new V(Sin(angle)*Cos(h),Sin(h),Cos(angle)*Cos(h));
        var target=center+V.Up*Alt(center.X,center.Z);
        eye.Position=target+d*distance;
        eye.LookAt(target,new V(-Sin(angle)*Sin(h),Cos(h),-Cos(angle)*Sin(h)));
    }
    public override void _Process(double delta){
        float dt=(float)Math.Min(delta,.08),k=1-Exp(-13*dt);
        distance+=(range-distance)*k;
        pitch+=(tilt-pitch)*k;
        angle+=(yaw-angle)*k;
        var right=new V(Cos(angle),0,-Sin(angle));
        V forward=V.Up.Cross(right);
        float step=distance*dt*.63f;
        if(Input.IsKeyPressed(Key.Up))center+=forward*step;
        if(Input.IsKeyPressed(Key.Down))center-=forward*step;
        if(Input.IsKeyPressed(Key.Left))center-=right*step;
        if(Input.IsKeyPressed(Key.Right))center+=right*step;
        center.X=Math.Clamp(center.X,-1070,1070);center.Z=Math.Clamp(center.Z,-1070,1070);
        ApplyCamera();
        if(!Paused){
            for(int i=0;i<traffic.Count;i++){
                var t=traffic[i];t.t=(t.t+t.v*dt)%1;
                t.node.Position=t.a.Lerp(t.b,t.t);
                t.node.Visible=t.t>.045f&&t.t<.955f;
                traffic[i]=t;
            }
        }
    }
}
