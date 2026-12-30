using Godot;
using System;
using static RollingStock;
using static ScenicMesh;
using static System.MathF;

// The strategy map advances kilometres per second. The tracking camera compresses
// the final block into a 90 m approach. Automatic repeaters use the same indication.
internal sealed class RailSignals
{
    const float Cruise=13, Spacing=90, StopMark=12.5f;
    const int Green=0, Yellow=1, Red=2;
    readonly Node3D[] masts=new Node3D[3];
    readonly MeshInstance3D[,] lamps=new MeshInstance3D[3,3];
    float speed=Cruise, gap=1.31f;
    int aspect=Green;
    bool moving;
    bool dwell;
    public float SpeedKph=>speed*3.6f;

    public RailSignals(Node3D stage,Material paint)
    {
        var m=new ScenicMesh();
        m.Box(0,.17f,0,.98f,.4f,.94f,0xa1967f);
        m.Box(0,1.87f,0,.17f,3.3f,.17f,0x39464b);
        for(int i=0;i<4;i++)m.Box(0,.53f+i*.69f,0,.183f,.36f,.183f,Ivory);
        m.Box(.43f,1.14f,0,.38f,1.56f,.74f,Steel);
        m.Box(0,4.37f,0,.41f,2.27f,1.04f,0x4b565b);
        m.Box(0,4.37f,0,.5f,2.17f,.94f,0x172227);
        for(int i=0;i<3;i++){
            float y=3.74f+.63f*i;
            foreach(int d in new[]{-1,1}){
                m.Cyl(new(.239f*d,y,0),new(.345f*d,y,0),.28f,Ink,14);
                m.Cyl(new(.331f*d,y,0),new(.356f*d,y,0),.208f,0x0b1719,14);
                m.Box(.4f*d,y+.264f,0,.39f,.046f,.57f,Ink);
            }
            m.Box(0,y,.526f,.26f,.28f,.038f,0x081415);
        }
        var body=m.Build(paint);
        // Slim side repeater and upward-facing lens keep the aspect legible in orbit and overhead views.
        int[] color={0x03ee51,0xff9f01,0xfa0912};
        var lenses=new Mesh[3];
        for(int k=0;k<3;k++)
        {
            var lens=new ScenicMesh();
            lens.Cyl(new(-.385f,0,0),new(.385f,0,0),.233f,Ivory,16);
            lens.Box(0,0,.54f,.24f,.266f,.038f,Ivory);
            float top=5.52f-3.74f-.63f*k;
            lens.Cyl(new(0,top,0),new(0,top+.046f,0),.295f,Ivory,12);
            var c=Tint(color[k]);
            lenses[k]=lens.Build(new StandardMaterial3D {AlbedoColor=c,EmissionEnabled=true,Emission=c,EmissionEnergyMultiplier=2.74f});
        }
        for(int j=0;j<masts.Length;j++){
            masts[j]=Place(stage,body,yaw:-.35f);
            for(int k=0;k<3;k++)lamps[j,k]=Place(masts[j],lenses[k],0,3.74f+.63f*k);
        }
        Position();
    }
    public void Indicate(string name,double metres,bool stationary=false)
    {
        int next=name switch {"Red"=>Red,"Yellow"=>Yellow,_=>Green};
        dwell=stationary;
        bool waiting=next==Red&&metres<=.1;
        if(next==Red){
            float limit=waiting?0:double.IsFinite(metres)?Math.Clamp((float)metres*.012f,.8f,Spacing):Spacing;
            if(!moving){
                gap=limit;
                speed=Min(speed,Sqrt(2.1f*gap));
            }
            else if(next!=aspect){
                // A nearby automatic post can serve as the stop signal. Keep
                // a visible post fixed to the ground as the camera moves.
                if(speed<.75f&&gap<.5f)gap=0;
                else if(gap<.5f)gap+=Spacing;
                if(gap>20)gap=Math.Clamp(limit,14,gap);
            }
            else if(gap>20)gap=Min(gap,Max(20,limit));
        }else if(!moving) speed=next==Yellow?Cruise*.5f:Cruise;
        if(dwell)speed=0;
        if(waiting){gap=0;speed=0;Position();}
        if(aspect!=next || !moving) {aspect=next;Position();}
    }
    public float Advance(float dt)
    {
        if(dt<=0||dwell)return 0;
        moving=true;
        float previous=speed;
        float target=aspect==Red?Min(speed,Sqrt(2.1f*gap)):aspect==Yellow?Cruise*.5f:Cruise;
        if(aspect==Red&&gap<.04f)target=0;
        speed=Mathf.MoveToward(speed,target,(speed>target?1.25f:.91f)*dt);
        if(aspect==Red) speed=Min(speed,target);
        float dx=(speed+previous)*dt*.5f;
        if(aspect==Red && (dx>=gap||gap<.04f)){dx=gap;speed=0;}
        gap-=dx;
        if(gap< -5)gap+=Spacing;
        Position();
        return dx;
    }
    void Position()
    {
        for(int j=0;j<masts.Length;j++){
            float x=StopMark+gap-j*Spacing;
            masts[j].Position=new Vector3(x,0,-2.7f);
            int lamp=j==0?aspect:Green;
            for(int k=0;k<3;k++)lamps[j,k].Visible=lamp==k;
        }
    }
}
