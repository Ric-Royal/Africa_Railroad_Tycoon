using Godot;
using System;
using static RollingStock;
using static System.MathF;
using V=Godot.Vector3;

internal sealed partial class RouteScenery
{
    // One local journey takes the viewer from a station/depot to fields and
    // settlements, across a watercourse and back through the urban approach.
    void District(ScenicMesh m,float edge,int i)
    {
        if(i==2||i==4||(!urban&&i==1&&!pipe)){
            if(desert)Rocks(m,edge);
            else{
                Farmland(m,edge);
                Homestead(m,edge-49);
            }
            if(i==2&&!pipe&&(coast||Track!=0))Wildlife(m,edge-56);
            if(highland||desert||tropics)Hills(m,edge-73);
            return;
        }
        if(i==3||i==5&&!urban){
            float z=edge-(pipe?39:11);
            Settlement(m,z);
            if(highland||tropics)Hills(m,z-55);
            else if(!pipe)Homestead(m,z-45);
            return;
        }
        if(i==0&&!urban) {
            Settlement(m,edge-28);
            return;
        }
        if(urban){
            float z=edge-(i==0&&Track==0&&Road<0&&!pipe||i==5?2:28);
            Street(m,z);
            for(int j=-3;j<=3;j++)
            {
                float x=j*15.3f;
                Townhouse(m,x,z-12);
                if(i==0||i==1)Tower(m,x+1.3f,z-R(29,37),0,R(8.2f,i==1?24:15));
                else Home(m,x,z-29);
            }
            m.Box(0,.014f,z-21,112,.09f,6.2f,0x766c5a);
            if(i==5) for(int j=-2;j<=2;j++)Tree(m,j*21.8f,z-42,R(.9f,1.23f));
        }
    }
    void Street(ScenicMesh m,float z,float y=0)
    {
        m.Box(0,y+.028f,z-1.6f,112,.13f,5.5f,0xae9c85);
        for(int i=-2;i<=2;i++){
            float x=i*22;
            m.Box(x,y+3.52f,z,.115f,7.05f,.115f,Steel);
            m.Beam(new(x,y+6.99f,z),new(x,y+7.5f,z+1.89f),.105f,Steel);
            m.Box(x,y+7.5f,z+2.1f,.51f,.22f,1.21f,Ink);
            m.Box(x,y+7.37f,z+2.1f,.47f,.08f,1.12f,Ivory);
            for(int j=0;j<2;j++){
                int tint=Livery[dice.Next(6)];
                float X=x+4+j*5;
                m.Box(X,y+.63f,z-2,4.07f,.71f,1.79f,tint);
                m.Taper(y+.88f,y+1.6f,X-.21f,z-2,2.69f,1.75f,1.9f,1.53f,Glass);
                m.Box(X-.21f,y+1.56f,z-2,1.92f,.12f,1.55f,tint);
                foreach(int d in new[]{-1,1})m.Cyl(new(X+d*1.29f,y+.37f,z-2.95f),new(X+d*1.29f,y+.37f,z-1.05f),.315f,Ink,7);
            }
        }
    }
    void Home(ScenicMesh m,float x,float z)
    {
        int paint=Shade(north?0xffefcb:sahel?0xd4945c:dice.Next(5) switch {
            1=>0xb55e45,2=>0xf2bc70,3=>0x8ba6a2,4=>0xddd9c6,_=>0xcea270});
        int roof=Shade(dice.Next(4) switch {1=>0x9a3f2e,2=>0x466972,3=>0x9b8b75,_=>0xb5b7ab});
        float w=R(6.9f,9.8f),h=R(2.79f,3.48f), d=R(5,7);
        bool flat=north||sahel||desert;
        m.Box(x,h*.5f,z,w,h,d,paint);
        m.Box(x,.31f,z,w+.1f,.62f,d+.14f,Shade(0x88614a));
        if(flat){
            m.Box(x,h,z,w+.27f,.24f,d+.27f,Shade(paint,.18f));
            m.Box(x,h+.28f,z+d*.5f,w,.54f,.16f,paint);
            m.Box(x+w*.5f,h+.28f,z,.16f,.54f,d,paint);
            if(dice.Next(2)==0)m.Cyl(new(x-1.77f,h,z-.44f),new(x-1.77f,h+1.51f,z-.44f),.82f,0x787d68,12);
        }else{
            m.Taper(h,h+1.34f,x,z,w+.76f,d+.76f,w+.75f,.17f,roof);
            m.Box(x,h+1.34f,z,w+.85f,.16f,.25f,ScenicMesh.Shade(roof,1.2f));
            for(float off=-w*.5f;off<w*.5f;off+=.76f)
                m.Beam(new(x+off,h+.01f,z+d*.5f+.39f),new(x+off,h+1.35f,z+.082f),.047f,ScenicMesh.Shade(roof,1.15f));
        }
        float front=z+d*.5f;
        m.Box(x,.99f,front,1.18f,2.1f,.19f,Ink);
        m.Box(x,.136f,front+.44f,1.66f,.27f,1.14f,0xa7967c);
        foreach(int side in new[]{-1,1}){
            float X=x+side*w*.29f;
            m.Box(X,1.52f,front,1.67f,1.23f,.19f,Ivory);
            m.Box(X,1.52f,front+.051f,1.47f,1.08f,.18f,Glass);
            m.Box(X,1.52f,front+.13f,.073f,1.11f,.075f,Steel);
            m.Box(x+side*(w*.5f),1.49f,z, .13f,1.17f,1.41f,Glass);
        }
        if(dice.Next(3)!=0){
            m.Beam(new(x,2.46f,front),new(x,2.18f,front+1.51f),.09f,roof,3.64f);
            foreach(int d1 in new[]{-1,1}) m.Box(x+d1*1.68f,1.1f,front+1.34f,.095f,2.21f,.092f,0x604632);
        }
    }
    void Settlement(ScenicMesh m,float z)
    {
        m.Box(0,.008f,z-9,112,.07f,37,Shade(soil));
        m.Box(0,.045f,z-8,112,.042f,5,arid?0xefcb92:0xb7875a);
        for(int i=-4;i<=4;i++){
            float x=i*12;
            for(int j=0;j<2;j++){
                Home(m,x+R(-.54f,.54f),z-j*17+R(-1.5f,1.5f));
                if(dice.Next(3)==1)Tree(m,x+5.69f,z-j*17+R(-2.4f,1),R(.72f,.96f));
            }
            if(i%3==0){
                m.Box(x+5.5f,.61f,z-15,.26f,1.26f,14,0xb5a584);
                m.Cyl(new(x+4,.1f,z-12),new(x+4,2.09f,z-12),1.05f,0x354442,9);
            }
            if(i%2==0)for(int side=-1;side<=1;side+=2)m.Box(x+side*3.52f,.49f,z+6,4.92f,.93f,.27f,0x9a7761);
            if(i%3==1){ // Bright laundry strung between yard posts.
                foreach(int d in new[]{-1,1})m.Box(x+d*3.7f,.96f,z+5.76f,.083f,2.01f,.083f,Ink);
                m.Box(x,1.87f,z+5.76f,7.41f,.038f,.038f,Ink);
                for(int j=-3;j<=3;j++)m.Box(x+j*.92f,1.53f,z+5.76f,.71f,R(.51f,.85f),.045f,Livery[dice.Next(6)]);
            }
        }
    }
    void Market(ScenicMesh m,float z)
    {
        for(int i=-4;i<=4;i++){
            float x=i*11.7f;
            Home(m,x,z-2);
            int c=Livery[(i+6)%6];
            if(i%3!=0){
                for(int side=-1;side<=1;side+=2)m.Box(x+side*1.68f,1.22f,z+4.3f,.08f,2.44f,.08f,0x3c3027);
                for(int j=-3;j<=3;j++){
                    var tone=j%2==0?Ivory:c;
                    m.Beam(new(x+.54f*j,2.45f,z+4.31f),new(x+.54f*j,2.21f,z+5.57f),.074f,tone,.544f);
                    m.Beam(new(x+.54f*j,2.45f,z+4.31f),new(x+.54f*j,2.21f,z+3.05f),.074f,tone,.544f);
                    m.Box(x+.54f*j,2.13f,z+5.57f,.545f,.22f,.071f,tone);
                }
                m.Box(x,.79f,z+4.51f,3.34f,.27f,1.37f,0x925630);
                for(int j=-1;j<=1;j++){
                    m.Box(x+j*1.13f,.39f,z+4.59f,.87f,.81f,.83f,0x855134);
                    m.Box(x+j*1.13f,1,z+4.59f,1,.19f,.99f,0xbe8955);
                    for(int k=-1;k<=1;k++)m.Ellipsoid(x+j*1.13f+k*.27f,1.16f,z+4.59f,.197f,.18f,.34f,j==0?Gold:j<0?leaf:Orange,5);
                }
            }else Tree(m,x-3.7f,z+3.5f,.77f);
        }
    }
    void Concourse(ScenicMesh m,float z)
    {
        m.Box(0,.84f,z+.96f,99,.11f,.16f,0xe4d5b3);
        for(int i=-24;i<=24;i++) m.Box(i*2,.887f,z+.22f,.96f,.018f,.107f,Ivory);
        for(int x=-42;x<=42;x+=6){
            m.Box(x,1.31f,z-.94f,.38f,.84f,.36f,0x736352);
            foreach(int d in new[]{-1,1})m.Beam(new(x,3.49f,z-.94f),new(x,4.85f,z-.94f+d*1.76f),.114f,Steel);
            m.Box(x+1,4.77f,z-1.26f,1.68f,.13f,.33f,Ivory);
            if(x<-18||x>12){
                m.Box(x,1.33f,z-2.83f,2.76f,.11f,.65f,0xaa6840);
                m.Box(x,1.64f,z-3.1f,2.76f,.54f,.08f,0x8c512d);
                foreach(int d in new[]{-1,1})m.Box(x+d,1.1f,z-2.84f,.16f,.48f,.46f,Ink);
            }
        }
        for(int x=-25;x<=10;x+=5){
            m.Box(x,3.37f,z-3.65f,.099f,3.43f,.082f,0xbb9778);
            m.Box(x,4.29f,z-3.65f,2.25f,.09f,.088f,0xbb9778);
        }
        for(int j=-21;j<=21;j++)m.Box(j*2,5.126f,z-1.4f,.069f,.054f,4.77f,0x537477);
        m.Box(0,4.95f,z+.99f,86,.15f,.153f,Ivory);
        // Clock, cornice, vents and baggage trolleys.
        m.Box(-23,6.19f,z-3.93f,2.59f,2.58f,.31f,0x3e685e);
        m.Cyl(new(-23,6.19f,z-3.8f),new(-23,6.19f,z-3.56f),1.05f,Ivory,20);
        m.Beam(new(-23,6.19f,z-3.5f),new(-22.48f,6.72f,z-3.5f),.11f,Ink);
        m.Beam(new(-23,6.19f,z-3.5f),new(-23.57f,6.45f,z-3.5f),.106f,Ink);
        for(int i=0;i<3;i++){
            float x=18+i*11;
            m.Box(x,1.28f,z-5.85f,3.1f,.18f,1.31f,Ink);
            m.Box(x,1.74f,z-5.85f,2.64f,.86f,1.17f,0x926240);
            foreach(int d in new[]{-1,1})m.Cyl(new(x+d,1.08f,z-6.51f),new(x+d,1.08f,z-5.19f),.201f,Ink,8);
        }
    }
}
