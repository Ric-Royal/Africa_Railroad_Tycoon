using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using AfricaSim;

public partial class Main
{
    int selectedBlock, trackedTrain=-1;
    bool dispatchClock;
    bool SlowRail=>dispatchClock && (panel=="Dispatch"||journey!=null&&link?.Mode=="Rail")&&rate==1;
    static Color Lamp(string aspect)=>aspect=="Red"?Red:aspect=="Yellow"?Gold:Mint;
    string TimeOfDay=>$"{(int)(frac*24):00}:{(int)(frac*1440)%60:00}";
    void InspectDispatch(Link l)
    {
        if(l==null||l.Mode!="Rail")return;
        Leave3D();
        ShowLink(l);
        Panel("Dispatch");
        selectedBlock=0;trackedTrain=-1;dispatchClock=true;
        if(rate>0)SetSpeed(1);
    }
    Shipment CurrentTrain(Link l){
        var trains=sim.Trains(l.Id);
        return trains.FirstOrDefault(t=>t.Id==trackedTrain&&sim.TrainState(t.Id,frac)?.Progress<1)
            ??trains.FirstOrDefault(t=>sim.TrainState(t.Id,frac)?.SpeedKph>0)
            ??trains.FirstOrDefault(t=>sim.TrainState(t.Id,frac)?.Progress<1)
            ??trains.FirstOrDefault();
    }
    void AdvanceTrain(Link l){
        var all=sim.Trains(l.Id);
        if(all.Count==0)return;
        int i=all.FindIndex(t=>t.Id==CurrentTrain(l)?.Id);
        trackedTrain=all[(i+1)%all.Count].Id;
        selectedBlock=sim.TrainState(trackedTrain,frac)?.Block??0;
    }
    void SignalPost(float x,float y,string aspect, bool east){
        Box(x-9,y-10,18,20,Dark,5,Edge);
        DrawCircle(new(x,y),5,Lamp(aspect));
        T(x+(east?13:-13),y+5,east?"›":"‹",18,White,bold,1);
    }
    void DispatchPane(){
        var l=link;
        StartPane("Signal control   /   "+TimeOfDay,Names(l));
        var blocks=sim.Signals(l.Id,frac);
        if(blocks.Count==0)return;
        selectedBlock=Math.Clamp(selectedBlock,0,blocks.Count-1);
        var b=blocks[selectedBlock];
        T(A,213,l.BlockCount+" blocks  •  "+N(l.Km)+" km  •  Level "+l.SignalLevel,18,Mint,bold);
        Btn(A,230,189,40,"‹  Manage line",()=>Panel("Service"));
        Btn(1374,230,200,40,dispatchClock?"Slow clock  •  On":"Slow clock  •  Off",()=>{
            dispatchClock=!dispatchClock;if(dispatchClock&&!sim.Ended)SetSpeed(1);
        },dispatchClock?2:0,"At speed 1, run six simulation minutes per second. Space pauses.");
        int start=Math.Clamp(selectedBlock-2,0,Math.Max(0,blocks.Count-5));
        Cap(A,299,"Block");Cap(1275,299,"A → B");Cap(1362,299,"B → A");Cap(1462,299,"Track");
        for(int j=0;j<5&&start+j<blocks.Count;j++){
            var s=blocks[start+j];int y=310+43*j;
            bool hover=Hit(A,y,398,39,()=>selectedBlock=s.Index,$"km {l.Km*s.Start:0.#} – {l.Km*s.End:0.#}   /   {s.From} → {s.To}");
            Box(A,y,398,39,hover?Rise:b==s?Slate:Dark,5,b==s?Gold:null);
            T(A+10,y+26,$"{s.Index+1:00}"+(s.Held?"  H":""),17,s.Held?Red:White,mono);
            SignalPost(1294,y+20,s.AspectA,true);SignalPost(1385,y+20,s.AspectB,false);
            T(1462,y+26,s.Status,16,s.Held?Red:s.Occupied?Gold:Pale,bold);
        }
        Btn(A,531,56,43,"‹",selectedBlock>0?()=>selectedBlock--:null);
        Btn(1240,531,56,43,"›",selectedBlock<blocks.Count-1?()=>selectedBlock++:null);
        Btn(1306,531,268,43,(b.Held?"Release":"Hold")+" block "+(b.Index+1),l.Owned&&!sim.Ended?()=>{
            var q=sim.HoldBlock(l.Id,b.Index,!b.Held,true,frac);Toast(q.Message);
        }:null,b.Held?2:4,"Admitted trains clear the block before it closes. New bookings wait until release.");
        var t=CurrentTrain(l);var r=t==null?null:sim.TrainState(t.Id,frac);
        if(r!=null){
            T(A,604,"#"+t.Id+"   "+t.From+" → "+t.To+"    "+t.Good,17,White,bold,0,395);
            T(A,632,r.Status+"  •  "+r.SpeedKph.ToString("0")+" km/h  •  "+Percent(r.Progress),17,Lamp(r.Aspect));
            T(A,659,"Next signal  "+r.Aspect+"   /   Wait  "+r.WaitHours.ToString("0.0")+" h",17,Pale);
        }else{
            T(A,610,"No train currently assigned",18,White,bold);
            T(A,637,"Total delays this month   "+N(l.WaitHours)+" train hours",17,Pale);
        }
        Btn(A,675,190,43,"Next train  ›",sim.Trains(l.Id).Count>1?()=>AdvanceTrain(l):null);
        Btn(1376,675,198,43,"Follow in 3D",()=>{trackedTrain=t?.Id??-1;Follow(l);},2);
        Btn(A,730,398,43,l.SignalLevel>=4?"Maximum signal level":l.Owned?"Upgrade signalling   •   "+Money(sim.UpgradeSignals(l.Id).Cost):"Concession required",l.Owned&&l.SignalLevel<4?()=>Order("Upgrade signalling",v=>sim.UpgradeSignals(l.Id,v)):null,1);
        T(A,803,"Stop  /  Caution  /  Clear     •     H marks a hold",16,Dust);
    }
    void SignalMap(){
        if(link?.Mode!="Rail"||panel!="Dispatch")return;
        var r=paths[link.Id];var blocks=sim.Signals(link.Id,frac);
        foreach(var b in blocks){
            var u=P(r.At((b.Start+b.End)*.5,out float angle));
            if(!IsMap(u))continue;
            bool sel=b.Index==selectedBlock;
            Box(u.X-29,u.Y-16,58,31,Dark,7,sel?Gold:Edge);
            DrawCircle(u+new Vector2(-20,0),5,Lamp(b.AspectB));
            DrawCircle(u+new Vector2(20,0),5,Lamp(b.AspectA));
            T(u.X,u.Y+5,(b.Index+1).ToString(),15,sel?Gold:White,bold,1);
            Hit(u.X-29,u.Y-16,58,31,()=>selectedBlock=b.Index,b.Status+"  /  "+b.AspectA+" outbound, "+b.AspectB+" return");
        }
    }
    void SignalHUD(Shipment s,TrainReading r){
        var aspect=r?.Aspect??(link.HeldBlocks.Count>0?"Red":"Green");
        Box(28,172,344,110,Shade(Dark,.94f),9,Edge);
        for(int i=0;i<3;i++){
            string a=i==0?"Red":i==1?"Yellow":"Green";
            DrawCircle(new(54,196+30*i),10,a==aspect?Lamp(a):Slate);
        }
        T(81,202,TimeOfDay+"   •   "+(r?.Status??"Line inspection"),18,Lamp(aspect),bold,0,277);
        T(81,234,r==null?"No booked train in motion":$"Block {r.Block+1}   /   {journey.LocalSpeedKph:0} km/h   /   {r.DistanceKm:0.0} km",16,White);
        T(81,261,aspect=="Red"?"Stop at protected section":aspect=="Yellow"?"Caution, next block protected":"Clear to proceed",16,Pale);
        Btn(220,105,152,52,"Signals   S",()=>InspectDispatch(link),3);
    }
}
