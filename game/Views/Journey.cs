using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;
using static ScenicMesh;
using static RollingStock;
using V=Godot.Vector3;
using Env=Godot.Environment;

/// <summary>Close camera for a selected service. Local motion is illustrative and never edits the transport ledger.</summary>
public partial class Journey : Node3D
{
    public float Speed { get; set; } = 1;
    RailSignals signals;
    string indication="Green";
    double signalMetres=double.PositiveInfinity;
    public float LocalSpeedKph=>signals?.SpeedKph??pace*3.6f;
    public void SetSignal(string aspect,double distanceMetres,bool stationary=false)
    {
        indication=aspect;
        signalMetres=distanceMetres;
        signals?.Indicate(aspect,distanceMetres,stationary);
    }
    sealed record View(string Mode,string From,string To,string Cargo,double Lat,double Lon,bool Port,long Population,int Year,bool Electric);
    View view;
    Node3D stage,vessel;
    Camera3D camera;
    StandardMaterial3D paint;
    ShaderMaterial water;
    readonly List<(Node3D Node,float X,float Y,float Z,float Rate,float Repeat)> actors=new();
    readonly List<(Node3D Load,Node3D Lines,int Side,float Offset)> hoists=new();
    float travelled,time,pace,distance,azimuth,elevation,zoom=1,targetZoom=1,targetAz,targetEl;
    V aim;
    bool dragging;
    public bool Overhead { get; private set; }
    float aerialZoom=1, aerialYaw;
    public void ToggleOverhead()
    {
        Overhead=!Overhead;
        dragging=false;
        Animate(0);
    }
    public void Configure(string mode,string origin,string destination,string cargo,double latitude,double longitude,bool atPort,long population,int year,bool? electrified=null)
    {
        view=new View(mode,origin,destination,cargo,latitude,longitude,atPort,population,year,electrified??year>=2060);
        if(IsNodeReady()) Build();
    }
    public override void _Ready()
    {
        if(view!=null)Build();
    }
    public void CameraInput(InputEvent e)
    {
        if(e is InputEventMouseButton b)
        {
            if(b.ButtonIndex is MouseButton.Left or MouseButton.Right)dragging=b.Pressed;
            if(!b.Pressed)return;
            if(Overhead){
                if(b.ButtonIndex==MouseButton.WheelUp)aerialZoom=Max(.45f,aerialZoom*.875f);
                if(b.ButtonIndex==MouseButton.WheelDown)aerialZoom=Min(1.85f,aerialZoom/.875f);
                if(b.ButtonIndex==MouseButton.Middle){aerialZoom=1;aerialYaw=0;}
                return;
            }
            if(b.ButtonIndex==MouseButton.WheelUp)targetZoom=Max(.54f,targetZoom*.875f);
            if(b.ButtonIndex==MouseButton.WheelDown)targetZoom=Min(1.86f,targetZoom/.875f);
            if(b.ButtonIndex==MouseButton.Middle){targetZoom=1; targetAz=.64f; targetEl=.39f;}
        }
        if(e is InputEventMouseMotion m && dragging)
        {
            if(Overhead){aerialYaw-=m.Relative.X*.006f;return;}
            targetAz=Math.Clamp(targetAz-m.Relative.X*.006f,-1.22f,1.22f);
            targetEl=Math.Clamp(targetEl+m.Relative.Y*.006f,.13f,1.24f);
        }
    }
    void Build()
    {
        if(stage!=null){RemoveChild(stage);stage.QueueFree();}
        stage=new Node3D(); AddChild(stage);
        water=null;vessel=null;signals=null;actors.Clear();hoists.Clear();travelled=time=0;dragging=false;
        string mode=view.Mode;
        bool sea=mode=="Sea", air=mode=="Air", pipe=mode=="Pipe", road=mode=="Road";
        bool coast=sea||(!air&&!pipe&&view.Port);
        bool electric=view.Electric;
        bool tanker=view.Cargo is "Fuel" or "Gas" or "Oil" or "Chemicals";
        int seed=33;
        foreach(char c in view.From+" "+view.To)seed=unchecked(seed*31+c);
        var scenery=new RouteScenery(seed,mode,view.Lat,view.Lon,coast,view.Population,view.Electric,view.From);
        if(GetViewport() is SubViewport sub) sub.Msaa3D=Viewport.Msaa.Msaa4X;
        paint=new StandardMaterial3D {VertexColorUseAsAlbedo=true,VertexColorIsSrgb=true,Roughness=.82f};
        Lighting();
        Place(stage,scenery.Mountains().Build(paint));
        if(air){
            var skyline=new ScenicMesh();
            scenery.Skyline(skyline,true);
            var mesh=skyline.Build(paint);
            for(int i=-1;i<=1;i++)Move(Place(stage,mesh),i*672,0,0,-1,3*672);
        }
        const int size=RouteScenery.Size;
        var lines=sea?null:scenery.Lineside().Build(paint);
        var ground=LandscapeMaterial();
        for(int i=0;i<6;i++)
        {
            var tile=Place(stage,scenery.Sector(i).Build(ground));
            if(scenery.Harbour(i) && i%2==1)
            {
                int side=sea?1:-1;
                float x=sea?5:0;
                float z=sea?-38:Min(scenery.Road-6.8f,scenery.Track-7.8f)-7;
                var load=new ScenicMesh();
                Container(load,0,-2.6f,0,Livery[i],true);
                load.Box(0,.04f,0,12.2f,.38f,2.33f,Gold);
                var linesMesh=new ScenicMesh();
                foreach(int d in new[]{-1,1}){
                    linesMesh.Box(d*5,-.5f,0,.085f,1,.085f,Ink);
                }
                var crane=new Node3D {Position=new V(x,0,z)};
                tile.AddChild(crane);
                hoists.Add((Place(crane,load.Build(paint)),Place(crane,linesMesh.Build(paint)),side,i));
            }
            if(!sea) Place(tile,lines);
            if(!sea&&!pipe&&!coast&&i==0)
            {
                var sign=new Label3D{ Text=view.From.ToUpperInvariant(), FontSize=62,PixelSize=.027f*Min(1,22f/view.From.Length),Modulate=Tint(Ivory),OutlineSize=1,
                    Position=new V(-7,6.17f,scenery.StationPosition-3.61f) };
                tile.AddChild(sign);
            }
            Move(tile,i*size,0,0,-1,size*6);
        }
        if(coast)Ocean(sea);
        if(sea)
        {
            vessel=Place(stage,Passage.Ship(true,tanker).Build(paint));
            var cargo=Passage.Ship(false).Build(paint);
            Move(Place(stage,cargo,0,0,0,PI),-99,0,-24,-1,448);
            pace=6.8f;distance=114;aim=new(-3,7,-4);elevation=.41f;
        }
        else if(air)
        {
            vessel=Place(stage,Passage.Plane().Build(paint));
            pace=48;distance=68;aim=new(-1,75,-1);elevation=.48f;
        }
        else if(pipe)
        {
            pace=9.5f;distance=40;aim=new(0,1.8f,-2);elevation=.39f;
        }
        else if(road)
        {
            Place(stage,Truck(Orange,false,tanker,true).Build(paint),0,.035f,2.07f);
            pace=16;distance=32;aim=new(-1.5f,1.7f,.85f);elevation=.34f;
        }
        else
        {
            pace=13;distance=36;aim=new(-2.45f,2.76f,-.9f);elevation=.202f;
            Train(stage,view.Cargo,electric,false,11);
            signals=new RailSignals(stage,paint);
            signals.Indicate(indication,signalMetres);
        }
        if(air||road||pipe||sea)
        {
            Node3D passing=new();
            stage.AddChild(passing);
            Train(passing,"Freight",electric,true,8);
            Move(passing,road?22:-9,sea?1.01f:0,scenery.Track,-1+9f/pace,531);
        }
        if(!sea&&coast){
            var ship=Passage.Ship(false,tanker).Build(paint);
            float z=Min(scenery.Road-6.8f,scenery.Track-7.8f)-21.9f;
            Move(Place(stage,ship,0,0,0,PI),-58,-.59f,z,-1,size*6);
            Move(Place(stage,ship),99,-.59f,z,-1,size*6);
        }
        var truck=Truck(0x177585).Build(paint);
        var van=Truck(Ivory,true).Build(paint);
        // Local scene axis +X follows the service. Traffic speeds are relative to this moving frame.
        for(int i=0;i<5;i++){
            var mesh=i%2==0?truck:van;
            Move(Place(stage,mesh,0,0,0,PI),i*101-26,sea?1.01f:.03f,scenery.Road-2.07f,-1-13/pace,505);
            if(!road)Move(Place(stage,i%2==0?van:truck),i*105+11,sea?1.01f:.03f,scenery.Road+2.07f,-1+16/pace,525);
        }
        camera=new Camera3D{Near=.22f,Far=710,Fov=38};
        stage.AddChild(camera); camera.Current=true;
        targetEl=elevation;
        targetAz=azimuth=sea?.51f:.79f;
        targetZoom=zoom=1;
        Animate(0);
    }
    void Train(Node3D parent,string cargo,bool electric,bool passing,int count)
    {
        var head=Place(parent,Engine(electric,passing).Build(paint));
        head.AddChild(new Label3D { Text="AR   07", Position=new V(1.25f,2.63f,1.32f),FontSize=52,PixelSize=.008f,
            Modulate=Tint(Ink),OutlineSize=0});
        var headlights=new ScenicMesh();
        foreach(int d in new[]{-1,1})headlights.Cyl(new(9.126f,2.32f,d*1.03f),new(9.16f,2.32f,d*1.03f),.13f,0xfff7c4);
        headlights.Box(9.13f,3.09f,0,.043f,.16f,.85f,0xfff4c0);
        Place(head,headlights.Build(new StandardMaterial3D {
            AlbedoColor=Tint(Ivory), EmissionEnabled=true, Emission=Tint(0xffde8c), EmissionEnergyMultiplier=2.48f
        }));
        if(!passing)head.AddChild(new SpotLight3D{
            Position=new(9.42f,2.56f,0), RotationDegrees=new(-14,-90,0),
            LightColor=Tint(0xffdf95),LightEnergy=2, SpotRange=21,SpotAngle=27
        });
        var meshes=new Mesh[6];
        for(int i=0;i<count;i++)
        {
            int idx=i%6;
            meshes[idx]??=Wagon(cargo,Livery[idx],!passing&&i<3).Build(paint);
            Place(parent,meshes[idx],-16.47f-i*14.31f);
        }
    }
    void Lighting()
    {
        var env=new Env {
            BackgroundMode=Env.BGMode.Sky,
            Sky=new Sky { SkyMaterial=new ProceduralSkyMaterial {
                SkyTopColor=Tint(0x419dd6),SkyHorizonColor=Tint(0xc3e0ee),
                GroundHorizonColor=Tint(0xf8dfbe),GroundBottomColor=Tint(0x6e8585) } },
            AmbientLightSource=Env.AmbientSource.Color,AmbientLightColor=Tint(0xb7daff),AmbientLightEnergy=.48f,
            TonemapMode=Env.ToneMapper.Aces,TonemapExposure=.64f,TonemapWhite=4.8f,
            FogEnabled=true,FogMode=Env.FogModeEnum.Depth,FogDensity=.9f,FogDepthBegin=69,FogDepthEnd=380,FogDepthCurve=1.17f,
            FogLightColor=Tint(0xa1cddc),FogLightEnergy=.86f,FogSkyAffect=.24f,
            SsaoEnabled=true,SsaoRadius=1.65f,SsaoPower=1.5f,SsaoIntensity=2.2f,SsaoLightAffect=.52f,
            AdjustmentEnabled=true,AdjustmentSaturation=1.08f,
        };
        stage.AddChild(new WorldEnvironment{Environment=env});
        stage.AddChild(new DirectionalLight3D{
            LightColor=Tint(0xffdeae), LightEnergy=1.76f, RotationDegrees=new V(-38,-49,0),ShadowEnabled=true,
            DirectionalShadowMaxDistance=150,ShadowNormalBias=.75f,ShadowBias=.035f,ShadowOpacity=.92f,
            LightAngularDistance=.49f, ShadowBlur=1.21f, DirectionalShadowBlendSplits=true
        });
    }
    // Local coordinates keep the grass, dust and grit locked to the travelling landscape.
    static Material LandscapeMaterial()
    {
        var shader=new Shader { Code=@"
shader_type spatial;
varying vec3 location;
varying float top;
float hash(vec2 uv) {
    vec3 p=fract(uv.xyx * vec3(.1031, .1030, .0973));
    p+=dot(p,p.yzx + 33.33);
    return fract((p.x+p.y)*p.z);
}
float noise(vec2 p) {
    vec2 i=floor(p);
    vec2 f=fract(p);
    f=f*f*(3.0-2.0*f);
    return mix(mix(hash(i),hash(i+vec2(1.,0.)),f.x),mix(hash(i+vec2(0.,1.)),hash(i+vec2(1.,1.)),f.x),f.y);
}
void vertex(){
    location=VERTEX;
    top=clamp(NORMAL.y*2.0-1.0,0.,1.);
    COLOR.rgb=pow(COLOR.rgb,vec3(2.2));
}
void fragment(){
    vec3 tint=COLOR.rgb;
    vec2 p=location.xz;
    float d=length(VERTEX);
    if(top>.5 && location.y < .18 && d < 145.) {
        float close=1.-smoothstep(24.,100.,d);
        float large=noise(p*.29)-.5;
        float edge=noise(p*1.25)-.5;
        float grain=noise(p*9.5)-.5;
        float broad=tint.g>tint.b*1.6?.69:.25;
        float roughness=1.+broad*(large+edge*.6+grain*close*.76);
        tint*=roughness;
    }
    ALBEDO=tint;
    ROUGHNESS=.86;
}"};
        return new ShaderMaterial {Shader=shader};
    }
    void Ocean(bool sea)
    {
        var shader=new Shader();
        shader.Code=@"
shader_type spatial;
uniform float phase;
varying vec2 sea;
void vertex() { sea=VERTEX.xz; }
void fragment() {
    vec2 uv=sea*vec2(0.19,1.68);
    float p=sin(uv.x*0.4+phase*0.35+0.5*sin(uv.y*0.4));
    float h=sin(uv.y+p*1.4+phase*0.45)*cos(uv.x*2.15+sin(uv.y*0.9+phase*0.2));
    vec3 tint=mix(vec3(0.008,0.125,0.162),vec3(0.019,0.39,0.358),0.4+p*0.22+h*0.31);
    ALBEDO=tint+smoothstep(0.928,0.99,h)*vec3(0.23,0.26,0.25);
    ROUGHNESS=0.38;
}";
        water=new ShaderMaterial { Shader=shader };
        Place(stage,new PlaneMesh{Size=new Vector2(1200,700),Material=water},0,sea?0:-.61f,sea?0:-350);
    }
    void Move(Node3D actor,float x,float y,float z,float rate,float repeat) => actors.Add((actor,x,y,z,rate,repeat));
    public override void _Process(double delta)
    {
        if(camera!=null&&stage!=null)Animate((float)Math.Min(.08,delta));
    }
    void Animate(float dt)
    {
        float motion=dt*ClampMotion(Speed);
        time+=motion;
        travelled+=signals?.Advance(motion)??motion*pace;
        foreach(var a in actors){
            float x=a.X-travelled+(a.Rate+1)*time*pace;
            x-=Floor(x/a.Repeat+.5f)*a.Repeat;
            a.Node.Position=new V(x,a.Y,a.Z);
        }
        foreach(var h in hoists){
            float t=time*.45f+h.Offset;
            float y=18.6f+2.22f*Sin(t);
            float z=(13f+4.3f*Cos(t))*h.Side;
            h.Load.Position=new V(0,y,z);
            h.Lines.Position=new V(0,23,z);
            h.Lines.Scale=new V(1,23-y,1);
        }
        if(water!=null)water.SetShaderParameter("phase",time);
        if(vessel!=null) {
            if(view.Mode=="Air"){
                vessel.Position=new V(0,75+1.4f*Sin(time*.62f),0);
                vessel.Rotation=new V(.115f*Sin(time*.37f),.026f*Sin(time*.5f),.026f*Cos(time*.62f));
            }else{
                vessel.Position=new V(0,.093f*Sin(time*1.06f),0);
                vessel.Rotation=new V(.015f*Sin(time*.74f),0,.006f*Cos(time*.91f));
            }
        }
        if(Overhead){
            // At nadir a vertical up vector is singular. Keep +X along the
            // direction of travel and allow the viewer to rotate the ground.
            float height=view.Mode switch {"Sea"=>178,"Air"=>129,"Rail"=>110,_=>88};
            var center=view.Mode switch {
                "Sea"=>new V(0,5,-18), "Air"=>new V(0,75,0),
                "Rail"=>new V(-22*aerialZoom,2,-6*aerialZoom),_=>new V(0,2,-5*aerialZoom)
            };
            camera.Position=center+V.Up*(height*aerialZoom);
            camera.LookAt(center,new V(Sin(aerialYaw),0,-Cos(aerialYaw)));
            return;
        }
        float smoothing=1-Exp(-12*dt);
        azimuth+=(targetAz-azimuth)*smoothing;
        zoom+=(targetZoom-zoom)*smoothing;
        elevation+=(targetEl-elevation)*smoothing;
        var direction=new V(Sin(azimuth)*Cos(elevation),Sin(elevation),Cos(azimuth)*Cos(elevation));
        camera.Position=aim+distance*zoom*direction;
        camera.LookAt(aim,V.Up);
    }
    static float ClampMotion(float speed)=>Math.Min(2.4f,Sqrt(Max(0,speed)));
}
