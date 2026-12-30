using Godot;
using static RollingStock;
using static System.MathF;
using V=Godot.Vector3;

internal static class Passage
{
    public static ScenicMesh Ship(bool underway,bool tanker=false)
    {
        var m=new ScenicMesh();
        Hull(m,-1,1.1f,10.4f,11.9f,30,34,Orange);
        Hull(m,1.1f,5.95f,11.9f,12.87f,34,40,0x243a49);
        Hull(m,5.95f,6.15f,12.88f,12.98f,40,40.12f,Ivory);
        for(int i=-1;i<=1;i+=2){
            for(int j=0;j<32;j++)m.Box(j*2f-35,6.63f,i*6.23f,.082f,.99f,.082f,Ink);
            m.Box(-4,7.08f,i*6.23f,62,.082f,.082f,Steel);
            m.Box(-28,9.95f,i*5.39f,6,1.7f,1.34f,Orange);
            m.Box(-28,9.3f,i*5f,6.22f,.26f,1.92f,Steel);
            m.Box(32.32f,3.9f,i*4.87f,.85f,1.25f,.94f,Ink);
            m.Box(32.32f,4.46f,i*4.94f,1.34f,.36f,1,Ink);
        }
        m.Box(-28,11.61f,0,7.7f,11.1f,9.32f,Ivory);
        for(int a=0;a<4;a++) {
            var y=8.07f+a*2.44f;
            m.Box(-28,y-.74f,0,8.43f,.24f,10.7f,0xc2cecf);
            for(int i=0;i<5;i++)m.Box(-28,y,i*1.72f-3.44f,7.92f,.72f,.82f,Glass);
            for(int i=0;i<4;i++)m.Box(-30.42f+i*1.62f,y,0,.83f,.72f,9.41f,Glass);
        }
        m.Box(-26.1f,16.96f,0,6.91f,1.29f,13.35f,Ivory);
        m.Taper(17.58f,19.24f,-26.1f,0,6.85f,12.51f,7.45f,13.64f,Glass);
        m.Box(-26.1f,19.36f,0,8.06f,.35f,14.3f,Ivory);
        for(int i=0;i<9;i++)m.Beam(new(-22.73f,17.49f,i*1.54f-6.16f),new(-22.24f,19.34f,i*1.67f-6.68f),.13f,Ivory);
        m.Box(-33.52f,12.8f,0,3.48f,13.29f,3.18f,0x1d333b);
        m.Box(-33.52f,16.5f,0,3.58f,2.7f,3.27f,Orange);
        m.Cyl(new(-27,19,0),new(-27,25,0),.19f,Ivory,8);
        m.Box(-27,23,0,.21f,.31f,5.21f,Ivory);
        m.Box(-27,25,0,.28f,.31f,3.48f,Steel);
        m.Cyl(new(34,6,0),new(34,12,0),.11f,Ivory,8);
        for(int d=-1;d<=1;d+=2)m.Beam(new(31,6,2*d),new(34,11,0),.14f,Ivory);
        if(tanker){
            m.Box(3.4f,6.5f,0,53,1,11.7f,0xb05332);
            for(int d=-1;d<=1;d++){
                m.Cyl(new(-22,7.7f,d*1.7f),new(28,7.7f,d*1.7f),.48f,0xf0bf58);
                for(int j=0;j<6;j++){
                    float x=-21+j*9;
                    m.Box(x,7.28f,0,.74f,.62f,7.38f,Steel);
                    m.Cyl(new(x,7,d*3.68f),new(x,8.2f,d*3.68f),.56f,Ink,10);
                }
            }
        }else{
            for(int x=0;x<4;x++)for(int z=-2;z<=2;z++)for(int h=0;h<(x==3?2:(z==0||x==0?3:2));h++)
                Container(m,-16.43f+x*12.41f,6.2f+h*2.64f,z*2.49f,Livery[(x*5+z*7+14+h*3)%6],false);
        }
        if(underway) {
            for(int s=-1;s<=1;s+=2){
                m.Quad(new(36,.08f,s*1.99f),new(13,.08f,s*8),new(-58,.08f,s*11.9f),new(-29,.08f,s*4.1f),V.Up,0x9bddd4);
                for(int j=0;j<4;j++)
                    m.Tri(new(33-j*3,.16f,s*(2+j*.75f)),new(22-j*3,.16f,s*(7+j*.46f)),new(-9-j*4,.16f,s*(10+j*.3f)),V.Up,0xd8f6e9);
            }
        }
        return m;
    }
    static void Hull(ScenicMesh m,float y,float y2,float w,float w2,float l,float l2,int color)
    {
        for(int s=-1;s<=1;s+=2){
            var a=new V(-36,y,s*w/2);var b=new V(26,y,s*w/2);var c=new V(l,y,0);
            var d=new V(-36,y2,s*w2/2);var e=new V(26,y2,s*w2/2);var f=new V(l2,y2,0);
            m.Quad(a,b,e,d,V.Back*s,color);
            m.Quad(b,c,f,e,V.Back*s,color);
            m.Tri(e,f,new(26,y2,0),V.Up,color);
        }
        m.Quad(new(-36,y,-w/2),new(-36,y,+w/2),new(-36,y2,w2/2),new(-36,y2,-w2/2),V.Left,color);
        m.Box(-5,y2-.03f,0,62,.06f,w2,color);
    }
    public static ScenicMesh Plane()
    {
        var m=new ScenicMesh();
        void Ring(float a,float b,float r,float r2,int color) => m.Cyl(new(a,0,0),new(b,0,0),r,color,18,r2);
        Ring(-21,-13,.71f,2.45f,Ivory); Ring(-13,-10,2.45f,2.45f,Orange);
        Ring(-10,14,2.45f,2.45f,Ivory); Ring(14,17.1f,2.45f,2.16f,Ivory);
        Ring(17.1f,19.55f,2.16f,1.03f,Ivory); Ring(19.55f,20.12f,1.03f,.28f,Ivory);
        // Swept wings, leading edges, pod-mounted engines and stabilizers.
        for(int s=-1;s<=1;s+=2){
            void Wing(float x,float h,float width,float tipX,float tipY,float reach,float chord,float thick,int paint){
                var a=new V(x,h,s*1.15f);var b=new V(x-width,h,s*1.15f);
                var c=new V(tipX-chord,tipY,s*reach);var d=new V(tipX,tipY,s*reach);
                var k=V.Up*thick;
                m.Quad(a,b,c,d,V.Up,paint); m.Quad(a-k,b-k,c-k*.46f,d-k*.46f,V.Down,paint);
                m.Quad(a,b,b-k,a-k,V.Forward*s,paint);
                m.Quad(c,d,d-k*.46f,c-k*.46f,V.Back*s,paint);
                m.Quad(a,d,d-k*.46f,a-k,V.Right,0xa5b4b5);
                m.Quad(b,c,c-k*.46f,b-k,V.Left,Steel);
            }
            Wing(6,-.3f,9.7f,-4.82f,.69f,22,1.69f,.68f,0xd2d8d1);
            Wing(-15,.46f,5.8f,-20,1.44f,8.8f,1.8f,.4f,0xe2dfd0);
            m.Taper(.53f,2.19f,-5.6f,22*s,1.84f,.19f,1.17f,.13f,Orange,-.75f);
            m.Box(2.38f,-1.1f,s*8,4.47f,1.07f,.53f,Steel);
            m.Cyl(new(-.54f,-2.35f,s*8),new(2,-2.35f,s*8),.84f,Ink,14,1.15f);
            m.Cyl(new(1,-2.35f,s*8),new(5.77f,-2.35f,s*8),1.24f,Orange,16,1.5f);
            m.Cyl(new(5.67f,-2.35f,s*8),new(5.95f,-2.35f,s*8),1.5f,Steel,16);
            m.Cyl(new(5.95f,-2.35f,s*8),new(6.01f,-2.35f,s*8),1.31f,Ink,16);
            m.Cyl(new(6.01f,-2.35f,s*8),new(6.52f,-2.35f,s*8),.46f,Steel,10,.1f);
            m.Box(13.42f,.28f,s*2.44f,1.01f,1.96f,.075f,Steel);
            m.Box(13.42f,.31f,s*2.50f,.96f,1.89f,.052f,Ivory);
            m.Box(13.42f,.76f,s*2.54f,.38f,.44f,.061f,Glass);
            m.Box(-.46f,.13f,s*2.46f,20,.26f,.06f,0x087975);
            m.Box(-.46f,-.28f,s*2.46f,20,.31f,.06f,Orange);
            for(int a=0;a<5;a++) m.Box(3+a*1.34f,.78f,s*2.34f,.57f,.62f,.13f,Glass);
            // Wrap the cockpit glass around the changing fuselage radius.
            V GlassPoint(int u,int v)
            {
                float x=15.24f+u*.245f-v*.225f;
                float y=.41f+.19f*v;
                float r=x<17.1f?2.45f-.29f*(x-14)/3.1f:2.16f-1.13f*(x-17.1f)/2.45f;
                return new V(x,y,s*(Sqrt(Max(.01f,r*r-y*y))+.037f));
            }
            for(int j=0;j<4;j++){
                for(int u=0;u<17;u++)
                    m.Quad(GlassPoint(u,j),GlassPoint(u+1,j),GlassPoint(u+1,j+1),GlassPoint(u,j+1),V.Back*s,Glass);
                V a=GlassPoint(17,j), b=GlassPoint(17,j+1);
                m.Quad(a,new(20.19f-.215f*j,a.Y,0),new(20.19f-.215f*(j+1),b.Y,0),b,V.Right,Glass);
                foreach(int u in new[]{9,15})
                    m.Beam(GlassPoint(u,j),GlassPoint(u,j+1),.092f,Ivory);
            }
        }
        m.Beam(new(20.2f,.41f,0),new(19.34f,1.17f,0),.093f,Ivory);
        m.Taper(.1f,8.43f,-15.48f,0,9.61f,1.02f,3.85f,.31f,Orange,-5.91f);
        m.Taper(8.43f,9.22f,-21.39f,0,3.85f,.31f,3.34f,.19f,Ink,-.31f);
        return m;
    }
}
