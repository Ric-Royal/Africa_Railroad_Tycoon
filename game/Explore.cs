using Godot;
using System;
using System.Linq;
using AfricaSim;

public partial class Main
{
    District district;
    Vector2 districtCenter;
    void OpenDistrict(Vector2 p){
        if(p.X< -30||p.X>=64.97f||Math.Abs(p.Y)>39.96f){Toast("Explore a district inside the African survey area.");return;}
        if(districtData.Land(p)==10){
            var nearest=sim.Cities.Where(c=>!c.Overseas).MinBy(c=>L(c).DistanceSquaredTo(p));
            if(L(nearest).DistanceTo(p)>.07f){Toast("Choose a district on land or beside a coastal market.");return;}
        }
        Close();
        Leave3D();
        try{
            var closest=sim.Cities.Where(c=>!c.Overseas).MinBy(c=>L(c).DistanceSquaredTo(p));
            var near=districtData.Places(new Rect2(p-Vector2.One*.15f,Vector2.One*.3f)).OrderBy(a=>a.Point.DistanceSquaredTo(p)).FirstOrDefault();
            string name=L(closest).DistanceTo(p)<.018f?closest.Name:
                near.Name!=null?near.Name:$"{-p.Y:0.000}°  {p.X:0.000}°";
            districtCenter=p;
            view=new SubViewport{Size=new Vector2I(1600,900),OwnWorld3D=true,Msaa3D=Viewport.Msaa.Msaa2X,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
            AddChild(view);district=new District();view.AddChild(district);
            district.Configure(p,name,roadTiles,districtData,sim.Links,cities,archiveOn);
            if(auditing)GD.Print($"DISTRICT {name}, mapped buildings {district.Footprints}, street and rail segments {district.Streets} / {district.Tracks}");
        }catch(Exception ex){Leave3D();Problem(ex);}
    }
    void DrawDistrict(){
        DrawTextureRect(view.GetTexture(),new(0,0,W,H),false);
        Btn(28,105,179,52,"‹   Back to map",Leave3D,3);
        Btn(1309,105,264,52,district.Overhead?"Oblique view   V":"Bird’s-eye view   V",()=>district.Overhead=!district.Overhead,district.Overhead?2:3);
        Box(28,626,534,181,Shade(Dark,.94f),9,Edge);
        Cap(50,657,"District   /   "+district.LandName+"    •    "+district.Altitude.ToString("0")+" m camera");
        T(50,697,district.NameHere,28,White,serif,0,487);
        T(50,730,$"{district.Footprints:N0} mapped buildings    •    {district.Supplement:N0} inferred",17,Mint,bold);
        T(50,764,district.Projects+district.NewHomes>0?$"{sim.Date.Year}   •   {district.Projects} new facilities   •   {district.NewHomes} growth lots":"2020 streets & footprints   /   Estimated roofs and heights",16,Pale);
        T(50,790,"© OpenStreetMap contributors    •    Copernicus land cover",14,Dust);
        Box(890,753,686,52,Shade(Dark,.9f),6);
        T(1233,786,"Drag to orbit   •   Scroll to zoom   •   Arrows to pan   •   Middle click to reset",17,White,bold,1);
    }
}
