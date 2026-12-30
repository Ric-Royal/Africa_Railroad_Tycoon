using Godot;
using AfricaSim;
using System;
using System.Linq;
using System.Collections.Generic;
using static ScenicMesh;
using V=Godot.Vector3;

internal partial class District
{
    public int Projects, NewHomes;
    bool Lot(Vector2 near,float radius,out Vector2 result,int limit=460){
        for(int i=0;i<64;i++){
            float theta=i*2.4f;
            var v=near+Vector2.Right.Rotated(theta)*(i*limit/64f);
            if(Math.Abs(v.X)>1500||Math.Abs(v.Y)>1500||Use(v.X,v.Y) is 10 or 7 or 3)continue;
            bool taken=false;
            for(int j=-1;j<=1;j++)for(int k=-1;k<=1;k++)
                if(occupied.Contains(Bin(v.X+j*radius,v.Y+k*radius)))taken=true;
            if(!taken){
                result=v;Claim(v.X,v.Y,radius);return true;
            }
        }
        result=default;return false;
    }
    void Project(ScenicMesh m,City c,Vector2 site,string type){
        var level=c.FacilityLevel(type);
        var radius=type=="Port"?40:type=="Station"?26:18;
        if(!Lot(site,radius,out var p)&&!Lot(site,13,out p,640))return;
        V t=At(p);
        int wall=0xebd3a3,roof=0x317175;
        m.Box(t.X,t.Y-.2f,t.Z,40,1,30,0xa49881);
        m.Box(t.X,t.Y+4,t.Z,28,8,16,wall);
        m.Box(t.X,t.Y+8.4f,t.Z,29,.9f,17,roof);
        for(int i=-1;i<2;i++){
            m.Box(t.X+i*9,t.Y+3,t.Z+8.1f,7,5,.4f,0x44575a);
            m.Box(t.X+i*9,t.Y+6.7f,t.Z+8.1f,6.5f,1.2f,.4f,0x304d59);
        }
        if(type=="Factory"){
            for(int n=0;n<2;n++){
                V basePoint=t+new V(11-n*6,8,-4);
                m.Cyl(basePoint,basePoint+V.Up*25,2,0xbb623f,10,1.35f);
                m.Cyl(basePoint+V.Up*21,basePoint+V.Up*23,1.55f,0xfbe8d8,10);
            }
        }else if(type=="Station"){
            if(c.Rail&&c.Created&&site.DistanceTo(p)>9)Street(m,site,p+Vector2.Down*14.6f,0,0,true);
            for(int n=0;n<level;n++){
                var z=t.Z+11+n*7.2f;
                m.Box(t.X,t.Y+5,z,37,.5f,5,0xc93d21);
                for(int i=-4;i<=4;i++)m.Box(t.X+i*4,t.Y+2.6f,z,.37f,5,.37f,0x294251);
                m.Box(t.X,t.Y+.16f,z+3.6f,42,.32f,3.1f,0x57514a);
                foreach(int side in new[]{-1,1})m.Box(t.X,t.Y+.38f,z+3.6f+.72f*side,42,.13f,.14f,0xc2cdce);
            }
        }else if(type=="Port"){
            // Container apron, freight stacks and gantries. Extra cranes
            // and storage bays appear as the local port grows.
            m.Box(t.X,t.Y-.1f,t.Z+5,78,.85f,52,0x838886);
            for(int col=0;col<6;col++)for(int n=0;n<Math.Min(5,level+2);n++)
                for(int layer=0;layer<(col+n)%Math.Min(4,1+level)+1;layer++)
                    RollingStock.Container(m,t.X-30+col*12,t.Y+.37f+layer*2.66f,t.Z+11+n*3.1f,RollingStock.Livery[(col+n+layer)%5],false,10);
            for(int i=0;i<level;i++){
                float x=t.X-30+i*15;
                foreach(int dx in new[]{-4,4})foreach(int dz in new[]{-4,4})
                    m.Box(x+dx,t.Y+11,t.Z+23+dz,1,22,1,0xefa130);
                m.Box(x,t.Y+22,t.Z+23,10,2,12,0xf2b228);
                m.Box(x,t.Y+25,t.Z+20,2,1,43,0xd4791b);
                m.Box(x,t.Y+24,t.Z+36,4,3,6,0x245566);
                m.Box(x,t.Y+18,t.Z+4,.26f,14,.26f,0x2c3538);
                m.Box(x,t.Y+11,t.Z+4,5,.6f,1.2f,0xf5c052);
            }
        }else{
            for(int i=-2;i<3;i++)RollingStock.Container(m,t.X-16,t.Y+.22f,t.Z+2.8f*i,RollingStock.Livery[2+i],false,6);
        }
        var mark=new Label3D{Text=c.Name+"   •   "+type+" L"+level,FontSize=36,PixelSize=.26f,Position=t+V.Up*(type is "Factory" or "Port"?43:24),
            Billboard=BaseMaterial3D.BillboardModeEnum.Enabled,Modulate=Tint(0xffdf82),OutlineSize=9,OutlineModulate=Tint(0x132d32)};
        AddChild(mark);Projects++;
    }
    // Look for a berth with water on both sides of the vessel. Some inland
    // port markets show only the depot because the water is outside the view.
    void Wharf(ScenicMesh m,Vector2 site,City c,bool service,Material paint){
        bool Wet(Vector2 pt)=>Math.Abs(pt.X)<extent-80&&Math.Abs(pt.Y)<extent-80&&Use(pt.X,pt.Y)==10;
        int level=c.FacilityLevel("Port");
        for(int radius=44;radius<=1280;radius+=22)for(int i=0;i<48;i++){
            Vector2 dir=Vector2.Right.Rotated(i*Mathf.Tau/48),side=dir.Orthogonal();
            var mid=site+dir*radius;
            var water=mid+dir*21;
            if(!Wet(mid)||!Wet(water)||!Wet(water+side*52)||!Wet(water-side*52)||!Wet(water+dir*25))continue;
            var landing=At(mid,2.2f);var cross=new V(side.X,0,side.Y);
            var reach=new V(dir.X,0,dir.Y);
            int steps=1+radius/18;
            var last=At(site,1.25f);
            for(int n=1;n<=steps;n++){
                var v=At(site.Lerp(mid,(float)n/steps),1.25f+.95f*n/steps);
                m.Beam(last,v,1.15f,0x8f968a,10);
                m.Beam(last+V.Up*.63f,v+V.Up*.63f,.12f,0x4a5354,8);
                m.Cyl(v-V.Up*4,v,1.2f,0x565d62);
                if(c.Rail)foreach(int s in new[]{-1,1}){
                    var offset=V.Up*.8f+cross*(s*.76f);
                    m.Beam(last+offset,v+offset,.23f,0xdbb567,.3f);
                }
                last=v;
            }
            float length=48+5*level;
            m.Beam(landing-cross*length,landing+cross*length,2.8f,0xaba995,24);
            for(int j=-4;j<=4;j++){
                var bollard=landing+cross*j*(length/4)+reach*10;
                m.Cyl(bollard,bollard+V.Up*2.6f,.85f,0xf4ae3d);
            }
            for(int j=0;j<level;j++){
                var basePt=landing+cross*(j-(level-1)*.5f)*18;
                var top=basePt+V.Up*21;
                m.Cyl(basePt,top,1.4f,0xfee039);
                m.Beam(top-reach*8,top+reach*27,1.75f,0xea7b26,2.4f);
                m.Beam(top+reach*21,top+reach*21-V.Up*6,.27f,0x162d3c);
            }
            if(service)Place(this,Passage.Ship(false).Build(paint),water.X,Alt(water.X,water.Y)+.5f,water.Y,-side.Angle());
            return;
        }
    }
    void AddProjects(ScenicMesh m,IReadOnlyDictionary<string,City> hubs,IEnumerable<Link> services,Material paint){
        foreach(var c in hubs.Values){
            if(c.Overseas)continue;
            var p=Ground(new Vector2((float)c.Lon,(float)-c.Lat));
            if(p.Length()>1900)continue;
            if(c.Port&&(!c.PortAtStart||c.PortUpgrades>0)){
                Project(m,c,p,"Port");
                if(p.Length()<1300)Wharf(m,p,c,services.Any(l=>l.Mode=="Sea"&&l.Active&&l.ReadyDays==0&&(l.A==c.Name||l.B==c.Name)),paint);
            }
            if(c.Station&&(c.Created||c.AddedStation||c.StationUpgrades>0))Project(m,c,p,"Station");
            if(c.Warehouse)Project(m,c,p,"Warehouse");
            if(c.Factory)Project(m,c,p,"Factory");
            if(c.AddedAirport||c.AirportUpgrades>0)Project(m,c,p,"Airport");
            double growth=(double)c.Population/Math.Max(1,c.PopulationStart)-1;
            int lots=(int)Math.Clamp(growth*280+(c.Created?22:0),0,430);
            for(int i=0;i<lots;i++){
                var preferred=p+new Vector2(R(-900,900),R(-900,900));
                if(!Lot(preferred,9,out var lot,115))continue;
                Building(m,lot,R(9,17),R(7,13),0,1+rng.Next(1+(int)Math.Clamp(growth*3,0,5)),1);
                NewHomes++;
            }
        }
    }
}
