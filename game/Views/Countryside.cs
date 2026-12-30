using Godot;
using System;
using static RollingStock;
using static System.MathF;
using V=Godot.Vector3;

internal sealed partial class RouteScenery
{
    // Track shoulders, utility markers and fence all share the track's local frame.
    void Verge(ScenicMesh m,int area)
    {
        if(Track==0)
        {
            bool developed=area is 0 or 1 or 3||Harbour(area);
            float z=developed?5.1f:8.1f;
            m.Box(0,.007f,3,Size,.018f,1.77f,developed?0x9f9480:Shade(soil));
            if(developed){
                m.Box(0,.016f,5.9f,Size,.047f,3.82f,Harbour(area)?0xafaa98:0xa78260);
                m.Box(0,.043f,3.91f,Size,.09f,.32f,0xcfc0a0);
            }
            for(int j=-7;j<=6;j++){
                float x=j*8;
                int tint=developed?Steel:0x745033;
                m.Box(x,.49f,z,.106f,1.1f,.125f,tint);
                m.Box(x,.95f,z,.109f,.15f,.134f,developed?Ivory:0x3e3927);
                m.Box(x+4,.64f,z,.1f,1.31f,.12f,tint);
                m.Box(x+4,1.17f,z,.106f,.19f,.126f,developed?Ivory:0x473523);
            }
            for(int y=1;y<=3;y++)m.Box(0,.296f*y,z,112,.025f,developed?.038f:.019f,developed?Steel:Ink);
            if(developed)
            {
                m.Box(-18,.52f,3.52f,1.28f,1.1f,.63f,Steel);
                m.Box(-18,1.09f,3.52f,1.4f,.11f,.74f,0x939992);
                m.Box(-18,.81f,3.85f,.26f,.22f,.035f,Gold);
                for(int i=-2;i<3;i++)m.Box(-18+i*.17f,.51f,3.854f,.058f,.14f,.041f,Ink);
            }
            for(int i=-4;i<5;i++){
                float x=i*12.5f;
                m.Box(x,.32f,2.41f,.164f,.61f,.153f,0xebd7ae);
                m.Box(x,.59f,2.41f,.178f,.14f,.164f,i%3==0?Orange:Ink);
            }
        }
        if(Road<=0&&area==2){
            if(!desert&&!pipe)Farmland(m,69);
            else Hills(m,113);
        }
        if(area==3&&Road<=0&&!pipe)Settlement(m,85);
        if(!coast&&area==5&&!pipe)Hills(m,113);
        for(int i=0;i<(desert?14:46);i++){
            float x=R(-55,55),z=R(6,18)+(Road>0?16:0);
            if(Track==0&&z<8)continue;
            int grassTip=Shade(highland||tropics?0xabbb50:0xd5b858,.18f);
            for(int k=0;k<5;k++)
            {
                float dx=R(-.66f,.66f),dz=R(-.37f,.37f);
                var a=new V(x+dx,0,z+dz);
                var tip=a+new V(R(-.22f,.22f),R(.26f,.8f),R(-.16f,.16f));
                m.Tri(a-V.Right*.068f,a+V.Right*.065f,tip,V.Back,grassTip);
                m.Tri(a-V.Back*.065f,a+V.Back*.065f,tip,V.Right,grassTip);
            }
        }
    }
    void Homestead(ScenicMesh m,float z)
    {
        m.Box(0,.02f,z,112,.075f,18,Shade(soil));
        Home(m,19,z);
        Shed(m,38,z,0);
        if(tropics||highland||baobab||sahel){
            for(int j=-3;j<=3;j++)
            {
                float x=j*7.6f-16;
                if(baobab&&j%2==0)Baobab(m,x,z,1.2f);
                else if(sahel){
                    m.Cyl(new(x,0,z),new(x,2.58f,z),2.56f,Shade(0xb77443),9);
                    m.Cyl(new(x,2.54f,z),new(x,4.56f,z),2.96f,Shade(0xac8b50),10,.26f);
                    m.Box(x,1.04f,z+2.46f,.98f,2.16f,.22f,Ink);
                }else Tree(m,x,z,R(.81f,1.34f));
            }
        }else{
            for(int i=-2;i<=0;i++){
                int x=i*9-9;
                m.Cyl(new(x,.04f,z),new(x,10.7f,z),3.74f,Shade(0xc7baa0),14);
                m.Cyl(new(x,10.66f,z),new(x,13,z),4.01f,0x878378,14,.39f);
                for(int j=1;j<=5;j++)m.Cyl(new(x,j*2,z),new(x,j*2+.12f,z),3.79f,Steel,14);
            }
        }
        foreach(int d in new[]{-1,1}){
            foreach(int side in new[]{1,-1})m.Box(6+1.54f*d,4,z+1.54f*side,.19f,8,.19f,0x6f5337);
            m.Beam(new(6+d*1.54f,1,z+1.54f),new(6-d*1.54f,7,z+1.54f),.104f,Steel);
        }
        m.Box(6,8,z,4.38f,.36f,4.38f,0xa9a293);
        m.Cyl(new(6,8.1f,z),new(6,11.36f,z),1.89f,0x35484d,12);
        m.Cyl(new(6,11.36f,z),new(6,11.78f,z),1.97f,Steel,12,.83f);
        m.Box(0,.47f,z+8.9f,112,.11f,.085f,0x6c4d2e);
        m.Box(0,.95f,z+8.9f,112,.11f,.085f,0x6c4d2e);
        for(int i=-55;i<56;i+=4)m.Box(i,.63f,z+8.9f,.18f,1.27f,.17f,0x5b402b);
    }
    void Hills(ScenicMesh m,float z)
    {
        for(int i=-2;i<=2;i++){
            float x=i*22;
            float h=R(7,highland?29:16);
            float depth=z+R(-5,5);
            int col=Shade(desert?0xca8355:highland?0x5a8439:0x677d3b);
            m.Ellipsoid(x,-1,depth,25,h,20,col,10,R(0,.31f));
            if(highland) for(int j=1;j<=3;j++){
                float y=(j/4f)*h;
                float dz=depth+(z>0?-1:1)*(19-3.8f*j);
                m.Taper(-.2f,y,x,dz,23,12,18-j,7,Shade(leaf));
                m.Box(x,y,dz,18-j,.36f,7,Shade(0xb1ac49));
            }
        }
    }
    void Baobab(ScenicMesh m,float x,float z,float s)
    {
        m.Cyl(new(x,0,z),new(x,7.42f*s,z),1.38f*s,0x876447,9,.83f*s);
        for(int i=0;i<6;i++){
            V dir=new(Cos(i*Tau/6),0,Sin(i*Tau/6));
            V top=new(x,s*7,z);
            var elbow=top+dir*1.82f*s+V.Up*1.66f*s;
            var end=elbow+dir*.54f*s+V.Up*R(1.2f,2.42f)*s;
            m.Cyl(top,elbow,.41f*s,0x70523f,6,.29f*s);
            m.Cyl(elbow,end,.31f*s,0x70523f,6,.12f*s);
            m.Ellipsoid(end.X,end.Y,end.Z,s*1.58f,s*.79f,s*1.48f,Shade(leaf),7);
        }
    }
    void Wildlife(ScenicMesh m,float z)
    {
        for(int i=0;i<11;i++)Tree(m,R(-53,53),z+R(-5,4),R(.4f,1.13f));
        for(int i=0;i<18;i++)
        {
            float x=R(-52,52),w=R(.35f,1.27f);
            m.Ellipsoid(x,w*.31f,z+R(-4,4),w,w*.81f,w*.82f,Shade(arid?0xaf784c:0x78745d),7,x);
        }
        if(!savanna)return;
        for(int i=0;i<7;i++)Antelope(m,R(-41,-9),z+R(-4,4),R(.61f,1.01f));
        foreach(float x in new[]{-6,3,9}){
            float s=x==3?.61f:1;
            var p=new V(x,0,z+R(-3,3));
            int ochre=0xb67632;
            m.Ellipsoid(x,2.22f*s,p.Z,1.05f*s,.56f*s,.49f*s,ochre,8);
            for(int d=-1;d<=1;d+=2)for(int k=-1;k<=1;k+=2){
                var foot=p+new V(d*.8f,0,k*.29f)*s;
                var joint=p+new V(d*.69f,1.28f,k*.26f)*s;
                m.Cyl(foot,joint,.071f*s,0xd29d5b,6,.12f*s);
                m.Cyl(joint,p+new V(d*.58f,2.34f,k*.27f)*s,.11f*s,ochre,6,.226f*s);
            }
            m.Cyl(p+new V(.56f,2.44f,0)*s,p+new V(1.25f,4.46f,0)*s,.35f*s,0xe2a545,8,.14f*s);
            m.Ellipsoid(x+1.41f*s,4.54f*s,p.Z,.39f*s,.23f*s,.18f*s,ochre,7);
            for(int d=-1;d<=1;d+=2)m.Beam(p+new V(1.25f,4.62f,.095f*d)*s,p+new V(1.18f,4.89f,.145f*d)*s,.065f*s,Ink);
            for(int j=0;j<5;j++)m.Ellipsoid(x+(.68f+j*.13f)*s,(2.73f+j*.34f)*s,p.Z+(.29f-.034f*j)*s,.104f*s,.125f*s,.053f*s,0x77442a,5);
        }
        for(int k=0;k<3;k++){
            float x=23+k*6,sz=k==1?.58f:1;
            var p=new V(x,0,z+R(-4,4));
            int hide=Shade(0x8a7f73);
            m.Ellipsoid(x,1.91f*sz,p.Z,1.93f*sz,1.31f*sz,1.07f*sz,hide,9);
            for(int d=-1;d<=1;d+=2){
                for(int j=-1;j<=1;j+=2)m.Cyl(p+new V(1.01f*d,0,j*.57f)*sz,p+new V(.95f*d,1.93f,j*.54f)*sz,.285f*sz,hide,7,.411f*sz);
                m.Ellipsoid(x+1.48f*sz,2.22f*sz,p.Z+d*.84f*sz,.73f*sz,.98f*sz,.251f*sz,ScenicMesh.Shade(hide,.86f),8);
                m.Cyl(p+new V(2.16f,1.81f,d*.27f)*sz,p+new V(3.19f,1.46f,d*.37f)*sz,.117f*sz,Ivory,7,.017f*sz);
            }
            m.Ellipsoid(x+1.88f*sz,2.26f*sz,p.Z,.78f*sz,.86f*sz,.76f*sz,hide,8);
            m.Cyl(p+new V(2.41f,2.26f,0)*sz,p+new V(2.8f,.78f,0)*sz,.293f*sz,hide,8,.143f*sz);
            m.Cyl(p+new V(2.8f,.78f,0)*sz,p+new V(3.21f,.41f,0)*sz,.15f*sz,hide,8,.094f*sz);
        }
    }
}
