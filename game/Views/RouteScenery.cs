using Godot;
using System;
using static RollingStock;
using static System.MathF;
using V=Godot.Vector3;

internal sealed partial class RouteScenery
{
    public const int Size=112;
    readonly Random dice;
    readonly bool arid, tropics, north, electric, coast, pipe, sea, air, urban;
    readonly string city;
    readonly bool highland,sahel,cape,desert,baobab,savanna;
    readonly int grass,leaf,soil;
    public readonly float Track,Road,StationPosition;
    public RouteScenery(int seed,string mode,double lat,double lon,bool port,long pop,bool electrified,string city)
    {
        dice=new Random(seed);
        this.city=city;
        highland=(lon>28&&lon<39&&lat>-10&&lat<2)||(lon>=36&&lon<40&&lat>6&&lat<=15)
            ||city is "Antananarivo" or "Bukavu" or "Maseru" or "Mbeya" or "Asmara" or "Jos" or "Yaoundé";
        cape=city is "Cape Town" or "Saldanha Bay" or "Port Elizabeth";
        desert=(lat>17&&lat<32&&lon<33)||(lon<18&&lat< -20&&lat> -32)||city is "Dubai" or "Doha" or "Walvis Bay" or "Toliara" or "Djibouti";
        sahel=lat>=10&&lat<18&&lon<35;
        arid=!highland&&(desert||sahel||(lat>0&&lon>=39&&lon<52)||(lon<24&&lat< -15&&lat> -32));
        north=lat>28;
        tropics=!arid&&!highland&&Math.Abs(lat)<10&&lon<33;
        baobab=lat< -8&&lat> -25&&lon>=27&&lon<50&&!highland;
        savanna=!tropics&&!desert&&!north&&!cape&&!sahel&&lat> -27&&lon<44;
        sea=mode=="Sea"; pipe=mode=="Pipe"; air=mode=="Air"; coast=sea||port;
        urban=pop>=700000;
        electric=electrified;
        (Track,Road)=mode switch { "Road"=>(-12,0),"Pipe"=>(-19,-7),"Sea"=>(-48,-60), "Air"=>(0,14), _=>(0,-16) };
        if(!coast&&mode=="Rail")Road=-31;
        StationPosition=mode=="Rail"?-9.21f:Math.Min(Road-5.8f,Track-4)-3;
        grass=desert?0xd3ac78:arid?0xb6904e:tropics?0x618637:highland?0x75913e:cape?0x979154:0x9d973e;
        leaf=desert?0x707f44:arid?0x76843b:tropics?0x2b693e:highland?0x488345:0x5e8839;
        soil=desert?0xc79262:tropics?0xb55735:highland?0xaa5a3b:0xc68c54;
    }
    float R(float a,float b)=>a+(b-a)*dice.NextSingle();
    int Shade(int color,float d=.09f)=>ScenicMesh.Shade(color,R(1-d,1+d));
    // Ports transition into a rail depot, adjacent town and nearby farms.
    public bool Harbour(int index) => sea || (coast && (index==0 || index==1 || index==5));
    public ScenicMesh Sector(int index)
    {
        var m=new ScenicMesh();
        bool siding= !sea && !pipe && Road<0 && Track==0;
        if(sea){
            m.Box(0,-1,-195,Size,4,324,0xb3aa91);
            m.Box(0,.50f,-34,Size,2.5f,2,0x716e60);
            for(int i=-5;i<=5;i++) m.Box(i*10,1,-32.9f,1.61f,2.32f,.7f,Ink);
            m.Box(0,1.59f,-34,Size,.19f,1.27f,Gold);
            for(int i=0;i<3;i++)Stack(m, -37+i*34,-39,1.04f);
            if(index%2==1) Crane(m,5,-38,1);
            for(int i=0;i<5;i++) Shed(m,-44+i*22,-79,1.02f);
            for(int i=-48;i<54;i+=16) Tower(m,i,-104+R(-6,6),1.02f,R(7,19));
            Street(m,-90,1.01f);
            return m;
        }
        if(index==4&&!pipe&&!coast)
        {
            Bridge(m);
            return m;
        }
        bool dock=Harbour(index);
        float landEdge=dock?Math.Min(Road-6.8f,Track-7.8f)-13.15f:-325;
        m.Box(0,-.60f,(325+landEdge)*.5f,Size,1.1f,325-landEdge,Shade(grass,.03f));
        // Triangulated edges catch the sun differently even in flat open bush.
        for(int side=-1;side<=1;side+=2){
            if(dock&&side<0)continue;
            float edge=side<0?Math.Min(Road-5.6f,Track-4f):Math.Max(Road+5.6f,Track+4.1f);
            for(int i=-56;i<56;i+=8)for(int j=0;j<60;j+=6) {
                float z=edge+side*j;
                V a=new(i,-.01f,z),b=new(i+8,-.01f,z),c=new(i+8,-.01f,z+6*side),d=new(i,-.01f,z+6*side);
                m.Tri(a,b,c,V.Up,Shade(grass,.055f));
                m.Tri(a,d,c,V.Up,Shade(grass,.07f));
            }
        }
        Rail(m,Track);
        if(siding)Siding(m,index);
        if(!coast && Track==0 && Road<0 && index!=0)
        {
            // Road approaches serving the local collection yards.
            m.Box(0,-.02f,-18,Size,.06f,12.8f,Shade(index==1?0xb5ad98:index==2?grass:soil));
            if(index==1){
                for(int i=0;i<4;i++){
                    Stack(m,-40+i*26,-14.1f,0);
                    Stack(m,-40+i*26,-17.05f,0);
                }
            }else if(index==2){
                Wildlife(m,-17);
            }else if(index==3){
                Market(m,-18);
            }else for(int x=-52;x<53;x+=8)Tree(m,x,R(-21,-13),R(.68f,1.25f));
        }
        Highway(m,Road);
        if(dock){
            float edge=Math.Min(Road-6.8f,Track-7.8f);
            m.Box(0,-.08f,edge-6,Size,.20f,15,0xb5ac93);
            for(int i=0;i<4;i++) Stack(m,-43+i*27,edge-4,0);
            if(index%2!=0) Crane(m,0,edge-7,-1);
        }
        if(pipe) Pipeline(m,index);
        if(!dock){
            float behind=Math.Min(Road-5.8f,Track-4f);
            if(index==0&&!pipe) Station(m,StationPosition);
            if((index==1&&urban)||(pipe&&index%2==1)){
                for(int i=0;i<4;i++)Shed(m,-42+i*28,behind-12,0);
                for(int i=0;i<8;i++)Stack(m,-49+i*14,behind-23,0);
            }
            District(m,behind,index);
            for(int i=0;i<14;i++){
                float z=behind-R(64,88);
                Tree(m,R(-55,55),z,R(.8f,1.75f));
            }
        }
        for(int i=0;i<11;i++){
            float x=R(-54,54), z=R(7,54);
            if(Road>0)z+=16;
            if(z>21 && !pipe)Tree(m,x,z,R(.56f,.97f));
            if(i<4&&!(index==0&&Road>=0))Tree(m,x,Math.Min(Road-7,Track-4),R(.71f,1.06f));
        }
        Verge(m,index);
        for(int i=0;i<92;i++){
            float x=R(-56,56),z=R(3.2f,15.7f);
            if(Math.Abs(z-Road)<5.6f||pipe&&z<4) continue;
            var rock=i%4==0;
            float sz=R(.12f,.49f);
            if(rock)m.Ellipsoid(x,.03f,z,sz,.58f*sz,.71f*sz,Shade(0x97795b,.15f),5,x);
            else for(int j=0;j<3;j++)
                m.Tri(new(x-.14f,-.02f,z),new(x+.14f,-.02f,z),new(x+R(-.32f,.32f),R(.21f,.55f),z+R(-.14f,.14f)),V.Back,Shade(leaf,.22f));
        }
        for(int i=0;i<15;i++){
            float x=R(-55,55),z=R(6.12f,13.8f);
            if(Road>0) z+=16;
            for(int j=0;j<6;j++){
                float dx=R(-1.16f,1.16f),w=R(.14f,.68f);
                m.Ellipsoid(x+dx,w*.46f,z+R(-.45f,.45f),w*1.2f,w,w,Shade(leaf,.28f),5,dx);
            }
        }
        for(int i=0;i<76;i++){
            float x=R(-55,55),z=Track+R(1.48f,2.28f);
            float size=R(.04f,.15f);
            m.Ellipsoid(x,.068f,z,size,.66f*size,size,Shade(0x8d8170,.32f),4,z);
        }
        return m;
    }
    void Antelope(ScenicMesh m,float x,float z,float s)
    {
        var p=new V(x,0,z);
        int brown=0xb86937;
        m.Ellipsoid(x,1.07f*s,z,.72f*s,.33f*s,.24f*s,brown,7);
        foreach(int d in new[]{-1,1}){
            for(int t=-1;t<=1;t+=2)
                m.Beam(p+new V(d*.45f,.9f,.158f*t)*s,p+new V(d*.5f,0,.17f*t)*s,.074f*s,0x503b26);
            m.Beam(p+new V(.77f,1.73f,.079f*d)*s,p+new V(.54f,2.29f,.19f*d)*s,.045f*s,Ink);
        }
        m.Cyl(p+new V(.46f,1.04f,0)*s,p+new V(.77f,1.66f,0)*s,.2f*s,brown,6,.11f*s);
        m.Ellipsoid(x+.86f*s,1.68f*s,z,.265f*s,.143f*s,.129f*s,0xde9f65,6);
    }
    void Bridge(ScenicMesh m)
    {
        // A stream valley under twin transport crossings.
        m.Box(0,-12.5f,0,Size,1,620,arid?0xb08250:0x267881);
        for(int i=0;i<240;i++){
            float x=R(-27,27),z=R(-125,65);
            m.Box(x,-11.99f,z,R(.085f,.34f),.05f,R(.65f,5.42f),arid?0xd5aa67:Shade(0x58a39d));
        }
        foreach(int side in new[]{-1,1}) {
            m.Taper(-12.06f,-.036f,side*41,0,30,631,16,631,Shade(soil),side*7f);
            m.Box(side*48,-.07f,0,16,.127f,630,grass);
            for(int i=0;i<29;i++)
            {
                float z=R(-168,47);
                if(Abs(z-Track)>5.8f&&Abs(z-Road)>7.4f)Tree(m,side*R(42,54),z,R(.73f,1.45f));
            }
            for(int i=0;i<24;i++)
                m.Ellipsoid(R(24,30)*side,-11.95f,R(-107,59),R(.6f,4),R(.8f,2.81f),R(.86f,3),Shade(0x975f43),6);
        }
        Rail(m,Track);
        Highway(m,Road);
        foreach(float z in new[]{Track,Road})
        {
            bool rail=z==Track;
            float w=rail?4.89f:11.3f;
            m.Box(0,-.64f,z,85,1.12f,w,0xb0a388);
            foreach(int d in new[]{1,-1}) {
                float edge=z+d*(w*.5f-.16f);
                m.Box(0,-1.63f,edge,84,1.43f,.48f,rail?0x8b432c:0x907860);
                for(int i=-41;i<=41;i+=2)m.Box(i,.51f,edge,.078f,1.11f,.078f,Steel);
                for(int i=1;i<3;i++)m.Box(0,i*.51f,edge,82,.063f,.085f,rail?Gold:Steel);
            }
            for(int x=-32;x<=32;x+=16)
            {
                m.Box(x,-1.87f,z,2.92f,1.36f,w+.17f,0x9a937e);
                m.Taper(-13,-2.23f,x,z,2.64f,w-1.2f,1.72f,w-1.8f,0xb8ad93);
            }
        }
    }

    static void Rail(ScenicMesh m,float z,float x=0,float length=Size,bool ballast=true)
    {
        if(ballast)m.Taper(-.04f,.11f,x,z,length,4.6f,length,3.26f,0x817c70);
        for(float j=-length/2+.35f;j<length/2;j+=.70f)
            m.Box(x+j,.16f,z,.234f,.122f,2.74f,0xa9a397);
        for(int d=-1;d<=1;d+=2){
            m.Box(x,.253f,z+.72f*d,length,.081f,.107f,0x634f3e);
            m.Box(x,.312f,z+.72f*d,length,.06f,.108f,0xb9c1bf);
        }
    }
    void Siding(ScenicMesh m,int index)
    {
        if(index==0)Rail(m,-5.6f);
        if(index==0||index==1||index==5){
            int side=index==1?1:-1;
            m.Box(0,.016f,-3.4f,Size,.109f,5.7f,0x817c70);
            if(index!=0) {
                Rail(m,-5.6f,-side*39,34);
                for(int i=0;i<62;i++) {
                    float x=-21.7f+.70f*i;
                    float t=(x+22)/44;
                    if(t>.755f)continue;
                    m.Box(side*x,.16f,(t-1)*5.6f,.234f,.12f,2.66f,0xa9a397);
                }
                foreach(int d in new[]{-1,1}){
                    m.Beam(new(-22*side,.289f,-5.6f+d*.72f),new(22*side,.289f,d*.72f),.102f,0xc7c4b9);
                }
            }
        }
    }
    static void Highway(ScenicMesh m,float z,int width=Size)
    {
        m.Box(0,-.10f,z,width,.2f,10.51f,0x62635d);
        foreach(int side in new[]{-1,1})m.Box(0,.012f,z+side*4.32f,width,.02f,.14f,0xffedb7);
        for(int x=2-width/2;x<width/2;x+=7)m.Box(x,.018f,z,3.23f,.032f,.14f,Ivory);
    }
    public ScenicMesh Lineside()
    {
        var m=new ScenicMesh();
        if(sea)return m;
        for(int i=-1;i<=1;i+=2){
            var x=i*28;
            if(electric) {
                m.Box(x,3.85f,Track-3.12f,.16f,7.7f,.16f,Steel);
                m.Box(x,6.31f,Track-1.06f,.12f,.128f,4.03f,Steel);
                m.Beam(new(x,7.55f,Track-3.12f),new(x,6.31f,Track+.82f),.088f,Steel);
                m.Box(x,6.248f,Track,56,.051f,.045f,Ink);
            }else{
                m.Box(x,3.64f,Road-5.69f,.179f,7.52f,.179f,0x795037);
                m.Box(x,7,Road-5.69f,.17f,.16f,3.45f,Ink);
                foreach(int side in new[]{-1,1}){
                    m.Box(x,7.25f,Road-5.69f+side*1.53f,.12f,.31f,.12f,Ivory);
                    m.Beam(new(x,7.25f,Road-5.69f+side*1.53f),new(x+28,6.71f,Road-5.69f+side*1.53f),.042f,Ink);
                    m.Beam(new(x,7.25f,Road-5.69f+side*1.53f),new(x-28,6.71f,Road-5.69f+side*1.53f),.042f,Ink);
                }
            }
        }
        return m;
    }

    static void Pipeline(ScenicMesh m,int index)
    {
        m.Cyl(new(-56,1.91f,0),new(56,1.91f,0),.82f,0x9ea8a8,16);
        for(int x=-56;x<56;x+=8){
            m.Box(x,.51f,0,.68f,1.11f,1.73f,0xb3a693);
            m.Cyl(new(x-.11f,1.91f,0),new(x+.11f,1.91f,0),.89f,0x4c6069,14);
        }
        m.Box(0,1.92f,0,1.12f,1.73f,1.73f,0xe69731);
        m.Cyl(new(0,2.62f,0),new(0,3.57f,0),.22f,Steel,10);
        m.Cyl(new(0,3.52f,0),new(0,3.72f,0),.69f,Orange,12);
        if(index%2==1)return;
        for(int i=0;i<4;i++){
            float x=i*26-39,z=-38;
            m.Cyl(new(x,0,z),new(x,13,z),9,Ivory,22);
            m.Cyl(new(x,9,z),new(x,10.35f,z),9.035f,0xa9482f,22);
            m.Cyl(new(x,13,z),new(x,13.8f,z),9,Steel,22,1.42f);
            for(int j=0;j<2;j++)m.Box(x+j*.73f,6.54f,z+9.12f,.09f,13.2f,.09f,Ink);
            for(float y=.5f;y<13;y+=.44f)m.Box(x+.35f,y,z+9.12f,.74f,.066f,.08f,Ink);
        }
    }

    void Tree(ScenicMesh m,float x,float z,float r)
    {
        if(baobab&&r>1.08f&&dice.Next(3)==0){
            Baobab(m,x,z,r);return;
        }
        if((north||coast||desert)&&(!highland||coast)){
            V tip=new(x+.62f*r,7.1f*r,z);
            m.Cyl(new(x,0,z),tip,.27f*r,0x83603d,6,.16f*r);
            for(int i=0;i<9;i++){
                V dir=new(Cos(i*Tau/9),0,Sin(i*Tau/9));
                V mid=tip+dir*1.93f*r+V.Up*R(.13f,1)*r;
                V right=dir.Cross(V.Up).Normalized()*.58f*r;
                V end=tip+dir*R(2.7f,3.8f)*r+V.Down*R(.15f,1.59f)*r;
                var col=Shade(leaf,.22f);
                m.Tri(tip,mid+right,mid-right,V.Up,col);
                m.Tri(mid+right,end,mid-right,V.Up,col);
            }
            return;
        }
        float tall=tropics?8.1f:highland?6.2f:5.1f;
        V joint=new(x+.28f*r,tall*r*.62f,z);
        m.Cyl(new(x,0,z),joint,.29f*r,0x5d422a,6,.17f*r);
        for(int d=-1;d<=1;d++){
            V top=new(x+d*2.48f*r,(tall-Abs(d)*.76f)*r,z+R(-1,1)*r);
            m.Cyl(joint,top,.16f*r,0x5c442f,5,.077f*r);
            float w=r*(arid?2.14f:tropics?2.68f:3.06f);
            m.Ellipsoid(top.X,top.Y,top.Z,w,(tropics?3.78f:highland?1.82f:.96f)*r,w*.86f,Shade(leaf,.17f),7,R(0,1));
        }
    }
    static void Crane(ScenicMesh m,float x,float z,int side)
    {
        const int crane=0xe8981c;
        for(int d=-1;d<=1;d+=2) {
            float X=x+5*d;
            for(int k=-1;k<=1;k+=2){
                m.Beam(new(X,0,z+k*3.4f),new(X,23,z+k*2f),1.12f,crane);
                m.Box(X,1.24f,z+k*3.4f,2.33f,1.31f,1.7f,Ink);
            }
            m.Box(X,23.5f,z+side*6,1.2f,1.45f,38,crane);
            m.Beam(new(X,23,z),new(X,34,z-6*side),1.19f,crane);
            m.Beam(new(X,33.8f,z-6*side),new(X,23,z+22*side),.19f,Ink);
            m.Beam(new(X,33.8f,z-6*side),new(X,23,z-12*side),.32f,Ink);
        }
        m.Box(x,34,z-6*side,11,1.52f,1.52f,crane);
        m.Box(x,14,z,11.32f,1.38f,6.22f,crane);
        m.Box(x,21.42f,z-9*side,13.32f,5,6.22f,Ivory);
        m.Box(x,19.33f,z-9*side,13.4f,1,6.4f,Glass);
    }
    void Stack(ScenicMesh m,float x,float z,float y)
    {
        int count=dice.Next(1,4);
        for(int i=0;i<count;i++)Container(m,x,y+i*2.63f,z,Livery[dice.Next(6)],false);
    }
    void Station(ScenicMesh m,float front)
    {
        m.Box(0,.41f,front-7.5f,99,.86f,17,0x948a78);
        m.Box(0,.88f,front+.7f,99,.09f,.21f,Gold);
        m.Box(-7,4.01f,front-8.5f,41,6.35f,9,north?0xffebc3:coast?0xf2e5c8:0xebb77e);
        if(!north)m.Taper(7.14f,9.25f,-7,front-8.5f,43,10,40,1,highland?0x963721:0x47626b);
        else m.Box(-7,7.25f,front-8.5f,41.4f,.33f,9.5f,Ivory);
        Concourse(m,front);
        for(int i=-5;i<=2;i++) {
            m.Box(i*5,3.16f,front-3.94f,2.72f,4.13f,.21f,Ivory);
            m.Box(i*5,3.16f,front-3.79f,2.23f,3.76f,.24f,Glass);
        }
        for(int x=-42;x<=42;x+=6)m.Box(x,2.8f,front-.94f,.17f,4.1f,.17f,Ink);
        m.Box(0,4.98f,front-1.41f,86,.28f,4.76f,0x376166);
        m.Box(-7,6.18f,front-3.83f,26,2.35f,.36f,0x143b41);
        for(int x=17;x<=44;x+=6) m.Box(x,1.54f,front-3.7f,2.21f,1.35f,1.61f,0xad7750);
        for(int i=0;i<(urban?27:12);i++){
            float x=R(-34,34), z=front-R(1.27f,3.22f);
            int skin=i%4==0?0xaf714e:0x70452d;
            float step=R(-.13f,.13f);
            m.Taper(1.56f,2.23f,x,z,.37f,.24f,.46f,.26f,Livery[i%6]);
            for(int d=-1;d<=1;d+=2){
                m.Beam(new(x+.09f*d,1.58f,z),new(x+.12f*d,.94f,z+step*d),.135f,Ink,.17f);
                m.Box(x+.12f*d,.91f,z+.05f+step*d,.148f,.115f,.25f,0x271b19);
                m.Beam(new(x+.22f*d,2.18f,z),new(x+.29f*d,1.86f,z),.13f,Livery[i%6]);
                m.Beam(new(x+.29f*d,1.86f,z),new(x+.27f*d,1.61f,z-step*d),.105f,skin);
            }
            m.Ellipsoid(x,2.389f,z,.143f,.19f,.14f,skin,6);
            m.Ellipsoid(x,2.50f,z-.018f,.151f,.101f,.15f,0x342219,6);
        }
    }
    void Shed(ScenicMesh m,float x,float z,float y)
    {
        m.Box(x,y+3.35f,z,19,6.7f,13,Shade(0xe1c89c));
        m.Taper(y+6.68f,y+8.68f,x,z,20,13.65f,1.2f,13.65f,Shade(0x648393,.18f));
        for(int side=-1;side<=1;side+=2) {
            m.Box(x+4.68f*side,y+2.55f,z+6.58f,7.1f,5.2f,.13f,Ink);
            m.Box(x+4.68f*side,y+4.65f,z+6.71f,6.99f,1.52f,.13f,Steel);
        }
    }
    void Tower(ScenicMesh m,float x,float z,float y,float h)
    {
        int tone=dice.Next(3)==0?0x4b777f:Shade(north?0xffefc9:0xd3c3a8);
        m.Box(x,y+h/2,z,11.68f,h,10.37f,tone);
        m.Box(x+2,y+h+.85f,z,5,1.7f,6,0xb8ad9b);
        for(float a=3;a<h-1;a+=3.03f) {
            m.Box(x,y+a,z,10.51f,1.55f,10.43f,0x39606b);
            m.Box(x,y+a,z,11.75f,1.55f,8.47f,0x345762);
        }
        for(int i=-1;i<=1;i++)m.Box(x+3.42f*i,y+h/2,z,.53f,h,10.73f,tone);
    }
    void Townhouse(ScenicMesh m,float x,float z)
    {
        var tint=Shade(0xe4c483);
        m.Box(x,3,z,12,6,11,tint);
        if(!north)m.Taper(6,8,x,z,13,12,11,1,dice.Next(2)==1?0x914338:0x608497);
        m.Box(x,2.82f,z+6.33f,12.32f,.23f,2.57f,Livery[dice.Next(6)]);
        for(int i=-1;i<=1;i++){
            m.Box(x+i*3.6f,4.64f,z+5.51f,2.11f,1.66f,.15f,Glass);
            m.Box(x+i*3.6f,1.3f,z+5.51f,2.73f,2.61f,.19f,Ink);
        }
    }
    void Farmland(ScenicMesh m,float edge)
    {
        for(int i=-56;i<54;i+=14){
            var crop=Shade(dice.Next(3)==0?0xd9a240:0x709c48,.17f);
            m.Box(i+7,.05f,edge-20,13.4f,.1f,38,Shade(soil));
            for(int j=0;j<9;j++)m.Box(i+.86f+j*1.52f,.43f,edge-20,1.16f,.84f,36,crop);
        }
    }
    void Rocks(ScenicMesh m,float edge)
    {
        for(int i=0;i<13;i++) {
            var x=R(-53,53);var w=R(6,15);
            m.Taper(-.5f,R(2,13),x,edge-R(17,39),w*1.5f,w*1.2f,w*R(.4f,.92f),w*.76f,Shade(0xb26839,.16f));
        }
    }
    public ScenicMesh Mountains()
    {
        var m=new ScenicMesh();
        if(!air)Skyline(m);
        for(int ring=0;ring<2;ring++)
        for(int i=0;i<52;i++){
            var a=i*Tau/52;
            var r=R(340,378)+ring*73;
            float x=r*Sin(a),z=r*Cos(a);
            if((sea&&z>0)||(coast&&!sea&&z<0))continue;
            float h=R(32,93)*(ring==0?.52f:.72f)*(highland?1.07f:desert?.51f:tropics?.67f:.74f);
            int tint=arid?0xac6745:0x527d67;
            m.Ellipsoid(x,-12,z,R(61,112),h,R(51,81),Shade(tint,.13f),7,a);
        }
        return m;
    }
}
