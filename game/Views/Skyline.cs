using Godot;
using System;
using static RollingStock;
using static System.MathF;
using V=Godot.Vector3;

internal sealed partial class RouteScenery
{
    // Distant, compressed skyline silhouettes. The local scene depicts regional
    // architecture and terrain rather than surveyed parcels or landmark positions.
    public void Skyline(ScenicMesh m,bool flying=false)
    {
        const float horizon=-140;
        float x=sea?-102:-179,z=horizon;
        if(coast||urban||flying){
            m.Box(0,-6.15f,-181,flying?672:780,12.3f,110,coast?0x958873:grass);
            if(flying&&urban){
                for(int j=-20;j<=20;j++){
                    float X=j*16;
                    if(Abs(X-x)<70) continue;
                    Tower(m,X,-136,0,R(4,12));
                    Townhouse(m,X,-177);
                }
                Highway(m,-115,672);
            }
            if(coast&&!sea)
                for(int i=-28;i<=26;i++){
                    float h=R(5,urban?18:11),X=i*12;
                    if(Abs(X-x)<38)continue;
                    m.Box(X,h*.5f,-137,10.5f,h,9,i%2==0?0xf1d7b4:0xb5bab5);
                    for(int f=3;f<h-1;f+=4)m.Box(X,f,-137,9,1.85f,9.12f,0x48616b);
                }
        }
        if(urban){
            for(int i=flying?-8:-11;i<=(flying?30:13);i++){
                if(Abs(i)<2||city=="Cairo"&&Abs(i)<5)continue;
                float xx=x+i*17,zz=z-R(13,23),h=R(12,29);
                if(i%3==0)Tower(m,xx,zz,0,h);
                else{
                    int tint=Shade(dice.Next(2)==0?0xd2c6ae:0x527887);
                    m.Box(xx,h/2,zz,13,h,11,tint);
                    m.Box(xx+2,h+.69f,zz-1,6.5f,1.45f,6.5f,0xb9ac98);
                    for(float a=2;a<h-1;a+=2.41f){
                        m.Box(xx,a,zz,13.18f,1.14f,11.15f,0x325869);
                    }
                }
            }
        }
        switch(city)
        {
            case "Nairobi":
                // Fluted convention tower, flared upper deck and neighbouring obelisk.
                m.Cyl(new(x,0,z),new(x,29,z),5.1f,0x734239,24);
                for(int i=0;i<22;i++){
                    float X=x+5.11f*Cos(i*Tau/22),Z=z+5.11f*Sin(i*Tau/22);
                    m.Box(X,14.7f,Z,.52f,29.4f,.52f,0xcc8959);
                }
                m.Cyl(new(x,28,z),new(x,31,z),5.9f,0xe0ad78,24,8);
                m.Cyl(new(x,31,z),new(x,32.9f,z),7.77f,0x4e534e,24);
                m.Cyl(new(x,32.7f,z),new(x,33.55f,z),8.1f,0xecc597,24);
                m.Cyl(new(x,33.5f,z),new(x,34.2f,z),5.67f,0x966543,24);
                m.Taper(0,34,x+19,z-2,6,5,1.37f,1.37f,0x6a5143);
                m.Cyl(new(x+19,34,z-2),new(x+19,37,z-2),.37f,Steel);
                break;
            case "Cairo":
                for(int j=-1;j<=1;j++){
                    float h=j==0?34:j<0?29:22;
                    m.Taper(-2,h,x+j*50,z-18,1.73f*h,1.73f*h,.1f,.1f,Shade(0xe6ad61));
                }
                break;
            case "Arusha": case "Moshi": case "Voi":
                m.Ellipsoid(x,-6,z-16,81,35,61,0x728578,14);
                m.Cyl(new(x,18,z-16),new(x,31,z-16),35,0x8b8881,14,14);
                m.Cyl(new(x,31,z-16),new(x,36,z-16),14.1f,0xfef7ec,14,9);
                break;
            case "Cape Town":
                m.Taper(-5,31,x,z-32,190,53,112,23,0x68594e);
                for(int i=-8;i<=8;i++){
                    float top=R(30.4f,32);
                    m.Taper(-2,top,x+i*7,z-19,13,16,6.3f,4,Shade(0x937969));
                    m.Box(x+i*7,top,z-23,7,.81f,16,0x76805d);
                }
                m.Ellipsoid(x-90,1,z-11,36,35,27,0x7a7861,9);
                break;
            case "Johannesburg": case "Pretoria":
                Mast(m,x+16,z);
                m.Cyl(new(x-11,0,z),new(x-11,27,z),7.2f,0xd6c4a7,22);
                for(float h=1;h<26;h+=1.88f)m.Cyl(new(x-11,h,z),new(x-11,h+.94f,z),7.27f,0x343943,22);
                m.Cyl(new(x-11,27,z),new(x-11,29,z),7.32f,0xc23e2d,22);
                break;
            case "Lagos": case "Abidjan": case "Dar es Salaam":
                // Cable-stayed waterfront crossing.
                m.Box(x,8,z,126,1.62f,6,0x8a8580);
                for(int i=-3;i<=3;i++)m.Box(x+i*19,4,z,2.21f,8,5.6f,0xbfb7ac);
                m.Taper(7,35,x,z,3.19f,4,1.09f,1.93f,0xffe2b1);
                foreach(int d in new[]{-1,1})
                    for(int j=1;j<=10;j++)m.Beam(new(x,22+j*1.14f,z),new(x+d*(6+j*4.85f),8.71f,z),.236f,Ivory);
                break;
            case "Mombasa":
                // Paired curved white gateway arches near the coast.
                for(int i=-1;i<=1;i+=2)for(int d=-1;d<=1;d+=2){
                    V prev=new(x+11*d,0,z+i*3);
                    for(int j=1;j<=7;j++){
                        float t=j/7f;
                        V point=new(x+d*(11-14*t*t),31*t,z+i*3+1.5f*t*d);
                        m.Cyl(prev,point,2.6f-(j-1)*.34f,Ivory,10,2.6f-j*.34f);
                        prev=point;
                    }
                }
                break;
            case "Kigali": case "Abuja": case "Yamoussoukro":
                m.Ellipsoid(x,7,z,18,19,18,city=="Kigali"?0x60989c:0xe3b662,20);
                for(int j=0;j<7;j++){
                    float y=j*2.3f;
                    m.Cyl(new(x,y+7,z),new(x,y+7.41f,z),18.4f*Sqrt(1-y*y/(19*19)),0xffe9ce,22);
                }
                m.Cyl(new(x,0,z),new(x,12,z),21,0xffe5cd,18);
                if(city!="Kigali")Minaret(m,x-22,z+5);
                break;
            case "Addis Ababa": case "Luanda": case "Accra": case "Dubai": case "New York":
                for(int i=-1;i<=1;i++){
                    float X=x+i*14,h=i==0?35:25;
                    m.Taper(0,h,X,z,14,11,7,8,0x376578,4);
                    for(float y=2;y<h;y+=2.4f)m.Box(X+y*4/h,y,z,14.19f-y*7/h,.48f,11.3f-y*3/h,Ivory);
                    m.Box(X+4,h+2,z,.23f,4,.23f,Steel);
                }
                break;
            case "Dakar": case "Casablanca": case "Rabat": case "Marrakesh": case "Tunis":
            case "Algiers": case "Tripoli": case "Djibouti": case "Mogadishu": case "Alexandria":
            case "Kano": case "Khartoum": case "Zanzibar":
                Minaret(m,x-13,z);
                m.Box(x+6,6,z,25,12,18,0xeddbbb);
                m.Ellipsoid(x+6,12,z,8.7f,10,8.7f,0x659682,16);
                m.Cyl(new(x+6,21,z),new(x+6,24,z),.48f,Gold,8,.063f);
                break;
            default:
                if(urban)Mast(m,x,z);
                break;
        }
    }
    static void Mast(ScenicMesh m,float x,float z){
        m.Cyl(new(x,0,z),new(x,34,z),2.1f,0xc6c1b8,12,.88f);
        m.Cyl(new(x,24,z),new(x,28,z),3.84f,0xc6c1b8,16);
        for(int i=0;i<3;i++)m.Cyl(new(x,24.7f+i,z),new(x,25.16f+i,z),3.91f,Glass,16);
        for(int i=0;i<4;i++)m.Cyl(new(x,34+i*1.13f,z),new(x,35.13f+i*1.13f,z),.42f,i%2==0?Ivory:Orange,6);
    }
    static void Minaret(ScenicMesh m,float x,float z){
        m.Taper(0,28,x,z,6.3f,6.3f,5,5,0xf7d5a6);
        m.Box(x,27,z,5.89f,1.3f,5.89f,0x618b7c);
        for(int i=-1;i<=1;i++){
            m.Box(x+i*1.52f,23,z+2.66f,.65f,4,.27f,0x8e6548);
            m.Box(x+2.66f,23,z+i*1.52f,.27f,4,.65f,0x8e6548);
        }
        m.Box(x,30,z,3.59f,4,3.59f,0xfde2b3);
        m.Taper(32,34,x,z,4,4,1,1,0x357a64);
        m.Cyl(new(x,34,z),new(x,36,z),.28f,Gold,6,.105f);
    }
}
