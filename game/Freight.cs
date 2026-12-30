using Godot;
using System;
using System.Linq;
using AfricaSim;

public partial class Main
{
    Shipment tracked;
    void Track(Shipment s){tracked=s;Open("cargo");}
    void Tracker()
    {
        var list=sim.Traffic.Where(s=>s.Booking==tracked.Booking).OrderBy(s=>s.Start).ToList();
        T(255,236,tracked.Origin+"  →  "+tracked.Destination,23,White,bold,0,660);
        T(1344,236,N(tracked.Tonnes)+" t of "+tracked.Good,21,Gold,bold,2);
        Headers(296,(270,"Service"),(426,"From"),(654,"To"),(876,"Arrival"),(1078,"Progress"),(1247,"Fees"));
        int n=6,offset=StartOf(list.Count,modalRow,n);
        for(int i=0;i<n&&offset+i<list.Count;i++){
            var s=list[offset+i];var l=sim.Links[s.LinkId];int y=312+i*58;
            DataRow(i,y,()=>{Leave3D();ShowLink(l);},54);
            T(269,y+33,l.Mode+"  "+(l.Id+1),18,Tone(l.Mode),bold);
            T(426,y+33,s.From,17,White,null,0,209);T(654,y+33,s.To,17,White,null,0,211);
            T(876,y+33,new DateTime(2020,1,1).AddDays(s.Start+s.Duration).ToString("dd MMM yyyy"),17);
            double d=Math.Clamp((sim.DayIndex+frac-s.Start)/s.Days,0,1);
            Meter(1078,y+23,132,d,s.Late?Red:Mint,9);
            T(1247,y+33,Money(s.Revenue),16,Pale,mono,0,95);
        }
        if(list.Count==0)T(270,377,"Delivered to the final buyer.",19,Mint);
        Para(255,710,1090,"Select a leg to inspect the operator. The tracker lists the current booking and remaining connections. Settled legs clear at the monthly rollover.",17,Pale,2);
        Pager(253,764,1092,list.Count,n);
    }
    void Contracts()
    {
        Cap(254,230,$"90-day jobs    /    {sim.ContractsWon} fulfilled    /    {sim.ContractsLost} missed",Mint);
        if(sim.ActiveContract is Contract job){
            Box(254,267,1090,360,Ink,9);
            T(287,319,job.Good+" for "+job.Customer,28,White,serif);
            T(1303,319,job.Deadline.ToString("dd MMM yyyy"),22,Gold,bold,2);
            T(287,371,"Required leg    /    "+job.From+" → "+job.To,20,Pale);
            T(287,424,job.Delivered.ToString("N1")+" t delivered   /   "+job.Tonnes.ToString("N0")+" t required",22,White,bold);
            T(1305,424,Percent(job.Progress),22,Mint,bold,2);
            Meter(287,452,1018,job.Progress,Mint,13);
            T(287,521,"Bonus  "+Money(job.Reward)+"      •      Deposit held  "+Money(job.Deposit)+"      •      Late penalty  "+Money(job.Fine),20,Gold);
            T(287,572,"Only shipments received by the final buyer count toward this contract.",18,Pale);
            Btn(254,669,346,53,"Manage service",()=>{Leave3D();ShowLink(sim.Links[job.LinkId]);},1);
            Btn(615,669,340,53,"Buyer’s market",()=>{Leave3D();ShowCity(cities[job.Customer]);});
            Btn(968,669,376,53,"View freight manifest",()=>{Leave3D();ShowLink(sim.Links[job.LinkId]);Open("manifest");});
            return;
        }
        Headers(274,(269,"Cargo"),(407,"Customer"),(615,"Required service"),(934,"Target"),(1050,"Bonus"));
        var offers=sim.Offers;
        for(int i=0;i<offers.Count;i++){
            var offer=offers[i];int y=292+i*54;
            DataRow(i,y,()=>{Leave3D();ShowLink(sim.Links[offer.LinkId]);},51);
            T(270,y+32,offer.Good,17,White,bold,0,130);T(407,y+32,offer.Customer,17,Pale,null,0,187);
            T(615,y+32,offer.From+" → "+offer.To,17,White,null,0,309);
            T(934,y+32,N(offer.Tonnes)+" t",17);T(1050,y+32,Money(offer.Reward),17,Gold,mono);
            Btn(1175,y+5,156,41,"Review",()=>Order("Sign • "+offer.Good+" to "+offer.Customer,b=>sim.AcceptContract(offer.Id,b),q=>Open("contracts")),2);
        }
        if(offers.Count==0)Para(270,345,930,"No eligible contracts today. Offers depend on active services and upcoming deliveries. Check again after the next booking round. Signing requires 90 campaign days remaining.",19,Pale,4);
        Para(255,758,1080,"Keep the route competitive to win recurring business. Meet the volume target to collect the bonus and recover your deposit. Failure costs the deposit plus a penalty. Only one contract can be active.",17,Pale,3);
    }
}
