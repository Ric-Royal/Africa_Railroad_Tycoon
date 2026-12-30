using AfricaSim;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    sealed record Alignment(string Name, List<double[]> Points, string Note, bool Reuse, Quote Price,Survey Costs);
    readonly List<Alignment> comparisons=new();
    int chosen;
    Alignment currentPlan;
    List<double[]> originalDraft;
    void ResetAlignment(){
        EndShape(false);
        if(currentPlan!=null){
            via.Clear();if(originalDraft!=null)via.AddRange(originalDraft);
        }
        currentPlan=null;originalDraft=null;comparisons.Clear();
        ForgetShape();
    }
    void CompareCorridors(){
        comparisons.Clear();chosen=0;
        originalDraft??=via.ToList();
        void Option(string title,List<double[]> points,string note,bool reuse){
            Quote cost=null;Survey terrain=null;
            if(points!=null){
                cost=sim.Build(buildA.Name,buildB.Name,buildMode,points,false,reuse);
                terrain=Survey.For(buildA,buildB,points,buildMode);
            }
            if(currentPlan?.Name==title)chosen=comparisons.Count;
            comparisons.Add(new Alignment(title,points,note,reuse,cost,terrain));
        }
        Option(originalDraft.Count==0?"Direct line":savedBends!=null?"Your alignment":"Your waypoints",originalDraft,"New construction with land acquisition, earthworks and crossings.",false);
        if(buildMode!="Pipe"){
            var archived=RoutePlanner.Trace(regional,roadTiles,buildA,buildB,buildMode);
            Option("Reuse 2020 corridor",archived.Via,archived.Message,true);
        }
        var detour=TerrainPlanner.Plan(buildA,buildB,buildMode);
        Option("Terrain detour",detour.Via,detour.Message,false);
        Open("compare");
    }
    void ComparePage(){
        Cap(258,224,buildMode+"   /   "+buildA.Name+"  →  "+buildB.Name,Gold);
        for(int i=0;i<comparisons.Count;i++){
            var plan=comparisons[i];int x=i,y=243+i*94;
            var price=plan.Price;
            bool available=price!=null&&price.Km>0;
            bool over=available&&Hit(254,y,1092,84,()=>chosen=x);
            Box(254,y,1092,84,chosen==i?Slate:over?Rise:Ink,8,chosen==i?Gold:Edge);
            T(275,y+32,plan.Name,20,available?White:Dust,bold);
            T(275,y+63,plan.Note,17,available?Pale:Dust,null,0,1026);
            if(!available)continue;
            T(794,y+32,N(price.Km)+" km",19,White,bold,2);
            T(997,y+32,price.Days+" days",19,Pale,bold,2);
            T(1320,y+32,Money(price.Cost),21,price.Ok?Mint:Red,bold,2);
        }
        var a=comparisons[chosen];
        int top=538;
        if(a.Costs!=null){
            var s=a.Costs;
            Cap(255,top,"Terrain profile   /   "+a.Name);
            float max=Math.Max(40,s.Profile.Max());
            Box(254,top+18,530,124,Ink,6);
            for(int k=0;k<260;k++){
                float v=Math.Clamp(s.Profile[k*(s.Profile.Count-1)/259]/max,0,1)*110;
                Fill(259+k*2,top+137-v,2,Math.Max(1,v),v>84?Gold:Mint);
            }
            T(253,top+170,$"Peak {s.High:N0} m   /   {s.SteepKm:N0} km steep   /   {s.Crossings} crossings",17,Pale);
            int rowNo=0;
            void Item(string title,string amount){
                int y=top+rowNo++*30;
                T(830,y,title,17,Pale);T(1342,y,amount,17,White,bold,2);
            }
            Item("Grade and earthworks","+"+Percent(s.SlopeCost));
            Item("Rivers and water","+"+Percent(s.BridgeCost));
            Item("Land cover and access","+"+Percent(s.LandCost));
            Item("Wetlands / forest / built-up",$"{s.WetKm:N0} / {s.ForestKm:N0} / {s.CityKm:N0} km");
            Item("Linear works discount",a.Reuse?(buildMode=="Rail"?"36%":"48%"):"None");
            Item("Change from your draft",Money(a.Price.Cost-comparisons[0].Price.Cost));
        }
        T(254,744,"Planning estimates in game dollars. A mapped alignment may need rights, repairs and terminal connections.",16,Dust);
        Btn(254,763,200,46,"Cancel",Close,3);
        Btn(965,763,381,46,"Use this alignment",a.Points==null?null:()=>{
            via.Clear();via.AddRange(a.Points);
            currentPlan=chosen==0?null:a;
            if(currentPlan==null)originalDraft=null;
            Close();
            var bounds=new Rect2(L(buildA),Vector2.Zero).Expand(L(buildB));
            foreach(var p in via)bounds=bounds.Expand(new((float)p[0],(float)-p[1]));
            zoom=Math.Clamp(Math.Min(732/(.002f+bounds.Size.X),475/(.002f+bounds.Size.Y)),4.3f,10000);
            pan=new Vector2(645,450)-bounds.GetCenter()*zoom;ClampPan();
            Toast(a.Name+" selected. Review the route before commissioning.");
        },1);
    }
}
