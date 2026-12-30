using Godot;
using static System.MathF;
using V = Godot.Vector3;

internal static class RollingStock
{
    public const int Ink=0x233038, Steel=0x6b7779, Ivory=0xfff2ca, Glass=0x214254, Gold=0xffbe30, Orange=0xe54c25;
    public static readonly int[] Livery={0x158984,0xcf5336,0xe7b842,0x45739a,0xf1dcc3,0x61745f};
    public static void Container(ScenicMesh m, float x,float y,float z,int paint,bool ribbed=true,float length=12.1f)
    {
        const float W=2.45f,H=2.6f;
        int dark=ScenicMesh.Shade(paint,.74f);
        m.Box(x,y+H/2,z,length,H,W,paint);
        foreach(int s in new[]{1,-1})
        {
            float Z=z+s*(W/2+.02f);
            m.Box(x,y+H-.07f,Z,length,.11f,.06f,dark);
            m.Box(x,y+.06f,Z,length,.12f,.06f,dark);
            if (ribbed)
            {
                for(float xx=.21f-length/2;xx<length/2-.11f;xx+=.28f)
                    m.Box(x+xx,y+1.29f,Z,.12f,2.35f,.06f,ScenicMesh.Shade(paint,.94f));
                m.Box(x+length/2-.87f,y+2.01f,Z+.05f*s,1.08f,.56f,.038f,Ivory);
                for(int i=0;i<3;i++) m.Box(x+length/2-1.17f+i*.29f,y+2.01f,Z+.075f*s,.16f,.40f,.024f,dark,.05f);
                for (int d=-1;d<=1;d+=2) {
                    m.Box(x+s*(length/2+.035f),y+1.29f,z+d*.60f,.05f,2.4f,1.15f,dark);
                    for(int a=-1;a<=1;a+=2)
                        m.Box(x+s*(length/2+.08f),y+1.29f,z+d*.60f+a*.33f,.04f,2.32f,.045f,0xc4c4b2);
                }
            }
        }
        if (ribbed) for(float dx=.25f-length/2; dx<length/2-.09f; dx+=.45f)
            m.Box(x+dx,y+H+.016f,z,.09f,.036f,W-.24f,ScenicMesh.Shade(paint,.89f));
    }
    static void Bogie(ScenicMesh m,float center,bool loco)
    {
        int n=loco?3:2;
        float len=loco?4.8f:2.75f;
        m.Box(center,1.16f,0,len,.4f,1.88f,Ink);
        for (int i=0;i<n;i++)
        {
            float x=center+(i-(n-1)*.5f)*(loco?1.72f:1.67f);
            m.Cyl(new(x,.83f,-1.04f),new(x,.83f,1.04f),.13f,Steel,8);
            for(int d=-1;d<=1;d+=2)
            {
                m.Cyl(new(x,.83f,d*.59f),new(x,.83f,d*.81f),.5f,0x18272c,14);
                m.Cyl(new(x,.83f,d*.81f),new(x,.83f,d*.87f),.36f,Steel,12);
                m.Box(x,.89f,d*.99f,.55f,.33f,.25f,Ink);
                m.Cyl(new(x,.83f,d*1.08f),new(x,.83f,d*1.17f),.126f,Steel,8);
            }
        }
        for(int d=-1;d<=1;d+=2){
            m.Box(center,1.12f,d*1.04f,len,.17f,.17f,0x3f4846);
            for (int i=0;i<n-1;i++)
                for(int a=-1;a<=1;a+=2)
                    m.Box(center+(i-(n-2)*.5f)*1.72f+a*.15f,.93f,1.05f*d,.21f,.45f,.2f,0x495559);
        }
    }
    public static ScenicMesh Engine(bool electric,bool alternate=false)
    {
        var m=new ScenicMesh();
        int paint=alternate?0x0a837e:Orange, accent=alternate?0xf3bc34:Ivory;
        Bogie(m,-5.73f,true); Bogie(m,5.73f,true);
        m.Box(0,1.52f,0,17.95f,.44f,2.98f,Ink);
        m.Box(0,1.78f,0,17.93f,.16f,3.09f,Steel);
        m.Box(0,.96f,0,5.8f,.84f,2.33f,0x405055);
        m.Box(0,1.14f,0,19.0f,.25f,.26f,Ink);
        m.Box(-1.43f,3,0,14.3f,2.42f,2.56f,paint);
        m.Taper(4.2f,4.47f,-1.43f,0,14.4f,2.72f,14.32f,2.06f,0x424746);
        m.Box(-1.42f,2.61f,0,14.36f,.53f,2.593f,accent);
        m.Box(-1.42f,2.22f,0,14.36f,.11f,2.60f,Gold);
        // Raised cab, raked windscreen and sun visor.
        m.Box(6.70f,2.53f,0,4.48f,1.48f,2.94f,paint);
        m.Box(6.7f,2.61f,0,4.52f,.53f,2.99f,accent);
        m.Box(6.7f,2.22f,0,4.54f,.105f,2.99f,Gold);
        m.Taper(3.26f,4.59f,6.67f,0,4.58f,2.92f,4.06f,2.74f,paint,-.26f);
        m.Taper(4.55f,4.78f,6.53f,0,4.52f,3.08f,4.31f,2.12f,Ink);
        m.Taper(3.35f,4.40f,8.95f,0,.165f,2.75f,.165f,2.55f,Glass,-.41f);
        m.Beam(new(9.04f,3.32f,0),new(8.61f,4.47f,0),.08f,Ink);
        m.Box(8.65f,4.48f,0,.49f,.11f,2.98f,Ink);
        // Pilot, coupler, headlamps and warning chevrons.
        m.Taper(.52f,1.35f,8.95f,0,.34f,2.94f,.33f,2.9f,Ink,-.2f);
        m.Box(9.26f,1.23f,0,.58f,.39f,.46f,Ink);
        m.Box(9.005f,3.09f,0,.18f,.29f,1.04f,Ink);
        m.Box(9.10f,3.09f,0,.04f,.18f,.84f,0xfff4b8);
        for(int d=-1;d<=1;d+=2)
        {
            for(int i=0;i<3;i++)
                m.Beam(new(9.13f,.54f,(.05f+i*.45f)*d),new(8.948f,1.28f,(.50f+i*.45f)*d),.14f,Gold,.06f);
            m.Box(9.02f,2.32f,d*1.03f,.16f,.34f,.54f,Ink);
            m.Cyl(new(9.104f,2.32f,d*1.03f),new(9.13f,2.32f,d*1.03f),.126f,0xfff7c4);
            m.Taper(3.36f,4.41f,7.51f,1.405f*d,2.02f,.156f,1.74f,.135f,Glass,-.12f);
            m.Box(6.59f,3.81f,1.478f*d,.105f,1.21f,.08f,Ink);
            m.Box(5.35f,3.19f,d*1.48f,1.07f,2.42f,.058f,0x963e29);
            m.Box(5.35f,3.19f,d*1.52f,.99f,2.33f,.04f,paint);
            m.Box(5.35f,3.87f,d*1.56f,.73f,.83f,.05f,Glass);
            m.Box(5.66f,2.89f,d*1.56f,.08f,.26f,.04f,Ivory);
            m.Box(8.24f,3.63f,1.71f*d,.21f,.4f,.08f,Ink);
            m.Beam(new(8.28f,3.63f,d*1.72f),new(8.5f,3.45f,d*1.41f),.06f,Ink);
            for(int i=0;i<4;i++) m.Box(5.37f,.75f+i*.34f,d*1.35f,.91f,.08f,.4f,Steel);
            foreach(float x in new[]{4.79f,5.95f}) m.Box(x,1.96f,d*1.61f,.055f,2.34f,.055f,Gold);
            m.Box(-2.04f,2.94f,d*1.53f,13.53f,.059f,.064f,Gold);
            for (int a=0;a<11;a++) m.Box(-8.77f+a*1.34f,2.4f,1.53f*d,.053f,1.12f,.053f,Gold);
            for(int a=0;a<4;a++){
                float x=a*2.99f-6.91f;
                m.Box(x,3.55f,1.299f*d,2.66f,1.04f,.032f,Ink);
                for(int j=0;j<6;j++) m.Box(x,3.151f+j*.15f,1.34f*d,2.6f,.055f,.066f,Steel);
                m.Box(x-1.47f,2.92f,d*1.31f,.045f,1.94f,.04f,0x7a5545);
            }
        }
        for(int i=0;i<3;i++) {
            float x=-6.99f+i*2.46f;
            m.Cyl(new(x,4.42f,0),new(x,4.64f,0),.88f,Ink,16);
            for(int q=-4;q<=4;q++)m.Box(x+q*.16f,4.66f,0,.043f,.035f,1.69f*Cos(q*.22f),Steel);
        }
        if(electric){
            for (int d=-1;d<=1;d+=2){
                m.Beam(new(2,4.51f,.62f*d),new(.6f,5.32f,.42f*d),.09f,Ink);
                m.Beam(new(.6f,5.32f,.42f*d),new(2,6.14f,.52f*d),.08f,Ink);
            }
            m.Box(2,6.15f,0,.1f,.11f,2.23f,Ink);
        }else{
            m.Box(.33f,4.56f,0,1.34f,.45f,.89f,Ink);
            m.Box(.33f,4.78f,0,.99f,.056f,.63f,0x191b1a);
        }
        m.Box(3.56f,4.6f,0,1.38f,.35f,1.64f,Steel);
        return m;
    }
    public static ScenicMesh Wagon(string cargo,int paint,bool detailed)
    {
        var m=new ScenicMesh();
        Bogie(m,-4.61f,false); Bogie(m,4.61f,false);
        m.Box(0,1.18f,0,14.37f,.22f,.3f,Ink);
        m.Box(0,1.39f,0,13.73f,.32f,2.69f,0x364144);
        foreach(int d in new[]{-1,1})m.Box(0,1.41f,1.353f*d,13.71f,.088f,.026f,Gold);
        if(cargo is "Gas" or "Oil" or "Fuel" or "Chemicals"){
            m.Cyl(new(-5.72f,2.87f,0),new(5.72f,2.87f,0),1.28f,Ivory,16);
            foreach(int d in new[]{1,-1}){
                m.Cyl(new(5.71f*d,2.87f,0),new(6.19f*d,2.87f,0),1.28f,Ivory,16,.71f);
                m.Cyl(new(4*d,2.87f,0),new(4.3f*d,2.87f,0),1.31f,Orange,16);
                m.Box(.3f*d,2.77f,1.37f,.049f,2.56f,.074f,Ink);
            }
            for(int j=0;j<10;j++)m.Box(0,1.66f+j*.26f,1.37f,.61f,.045f,.076f,Ink);
            m.Cyl(new(0,4.1f,0),new(0,4.36f,0),.45f,Ink);
        }else if(cargo is "Coal" or "Copper" or "Iron" or "Grain" or "Cement" or "Fertilizer"){
            m.Taper(1.55f,2.27f,0,0,9.5f,1.77f,12.63f,2.63f,paint);
            m.Box(0,2.95f,0,12.63f,1.4f,2.63f,paint);
            for(int i=-6;i<=6;i++)m.Box(i,2.95f,0,.105f,1.46f,2.78f,ScenicMesh.Shade(paint,.8f));
            if(cargo is "Grain" or "Cement" or "Fertilizer"){
                m.Taper(3.64f,4.21f,0,0,12.63f,2.7f,12f,1.32f,0xc4baa7);
                m.Box(0,4.23f,0,11.8f,.12f,.76f,Steel);
            }else{
                int c=cargo=="Coal"?0x2f3130:0x84492c;
                m.Box(0,3.59f,0,12.35f,.16f,2.5f,c);
                for(int i=0;i<6;i++)m.Ellipsoid(i*2-5,3.65f,0,1.18f,.29f+(i%3)*.08f,1.21f,c,7);
            }
        }else if(cargo=="Timber"){
            for(int k=-2;k<=2;k++)m.Box(k*3,2.6f,0,.12f,2.25f,2.46f,Ink);
            for(int i=0;i<4;i++)for(int j=0;j<4;j++){
                float y=1.85f+.51f*i,z=-.8f+j*.53f;
                m.Cyl(new(-6.42f,y,z),new(6.42f,y,z),.248f,0x855037,7);
                m.Cyl(new(6.41f,y,z),new(6.46f,y,z),.232f,0xe29950,7);
            }
        }else Container(m,0,1.55f,0,paint,detailed);
        return m;
    }
    public static ScenicMesh Truck(int paint,bool light=false,bool tanker=false,bool hero=false)
    {
        var m=new ScenicMesh();
        float offset=light?0:4.93f;
        m.Box(-.8f,.8f,0,light?5:16,.39f,2.09f,Ink);
        m.Box(offset+1,1.63f,0,light?2.51f:3.24f,1.55f,2.33f,paint);
        m.Taper(2.4f,light?3:3.48f,offset+.8f,0,light?2.91f:3.14f,2.26f,light?1.8f:2.52f,2.13f,Glass,-.19f);
        m.Box(offset+.63f,light?3.06f:3.57f,0,light?2.21f:2.75f,.24f,2.24f,paint);
        m.Box(offset+(light?2.29f:2.67f),1.51f,0,.13f,.73f,1.66f,Ink);
        for(int i=0;i<3;i++)m.Box(offset+(light?2.37f:2.74f),1.35f+i*.16f,0,.05f,.04f,1.62f,Steel);
        m.Box(offset+(light?2.35f:2.68f),.95f,0,.26f,.27f,2.31f,Steel);
        if(!light){
            if(tanker)m.Cyl(new(-8.78f,2.42f,0),new(3.29f,2.42f,0),1.24f,Ivory,14);
            else Container(m,-2.71f,1.21f,0,paint==Orange?0x137673:0xd99031,hero);
            m.Box(-2.54f,1.12f,0,12.73f,.16f,2.43f,Steel);
            m.Taper(3.61f,3.92f,offset+.5f,0,2.33f,2.21f,1.43f,2.04f,paint,-.29f);
            m.Box(offset+1.11f,2.34f,0,3.15f,.15f,2.38f,Ivory);
            m.Box(offset+1.13f,2.1f,0,3.14f,.17f,2.39f,Gold);
        }else m.Box(-1.94f,1.53f,0,2.46f,1.43f,2.27f,paint);
        for(int d=-1;d<=1;d+=2){
            if(!light){
                m.Box(offset+.37f,1.68f,d*1.21f,.31f,.084f,.061f,Steel);
                m.Box(offset+1.84f,2.66f,d*1.32f,.19f,.42f,.13f,Ink);
                m.Box(offset+1.84f,2.5f,d*1.21f,.095f,.1f,.34f,Ink);
                m.Box(offset-.01f,2.94f,d*1.11f,.11f,1.08f,.083f,paint);
                m.Box(-2.03f,.79f,d*1.13f,4.79f,.23f,.14f,Steel);
                m.Box(-2.03f,.51f,d*1.13f,4.79f,.19f,.14f,Steel);
                m.Box(-2.63f,1.14f,d*1.22f,12.42f,.081f,.05f,Gold);
                m.Box(4.57f,.96f,d*1.21f,1.41f,.12f,.25f,Steel);
            }
            m.Box(offset+(light?2.34f:2.7f),1.33f,d*.97f,.14f,.24f,.35f,0xffffcf);
            m.Box(offset+.03f,2.89f,d*1.1f,.16f,light?.42f:.98f,.09f,paint);
            foreach(float x in light?new[]{1.42f,-2.11f}:new[]{-7.52f,-6.27f,1.47f,2.69f,6.57f}){
                m.Cyl(new(x,.54f,d*.8f),new(x,.54f,d*1.22f),.54f,Ink,12);
                m.Cyl(new(x,.54f,d*1.22f),new(x,.54f,d*1.27f),.303f,Steel,10);
            }
        }
        return m;
    }
}
