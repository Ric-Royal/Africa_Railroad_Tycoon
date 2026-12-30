using Godot;
using AfricaSim;
using System;
using System.Linq;

public partial class Main
{
    void Info(int x,int y,string label,string value,Color? col=null,int width=488){
        T(x,y,label,18,Pale);T(x+width,y,value,19,col??White,bold,2,width*.54f);
    }
    void Goals(){
        for(int i=0;i<sim.Goals.Count;i++){
            var g=sim.Goals[i];int y=211+i%5*117,x=i>=5?810:253;
            Box(x,y,536,104,Ink);
            T(x+18,y+30,g.Title,20,g.Done?Mint:White,bold);
            T(x+515,y+30,g.Done?"Awarded":Money(g.Reward),17,Gold,mono,2);
            T(x+18,y+63,g.Text,17,Pale,null,0,501);
            Meter(x+18,y+80,499,g.Progress,g.Done?Mint:Gold);
        }
    }
    void News(){
        int n=5,off=StartOf(sim.News.Count,modalRow,n);
        for(int i=0;i<n&&off+i<sim.News.Count;i++){
            var item=sim.News[i+off];int y=210+i*107;
            Box(253,y,1093,96,Ink);
            T(270,y+31,item.Title,20,Gold,bold,0,864);Cap(1326,y+31,item.Date.ToString("dd MMM yyyy"),Dust,16,2);
            Para(270,y+59,1048,item.Text,17,Pale,2,6);
        }
        Pager(253,764,1092,sim.News.Count,n);
    }
    void Finance(){
        bool end=modal=="result";
        if(end){
            T(255,237,sim.Ending,23,Gold,bold,0,1090);
            Info(255,301,"Company",sim.Company);
            Info(255,347,"Final company value",Money(sim.Equity),Sign(sim.Equity));
            Info(255,393,"Cash",Money(sim.Cash));
            Info(255,439,"Lifetime shipments",N(sim.LifetimeTonnes)+" t");
            Info(255,485,"Completed milestones",sim.Goals.Count(g=>g.Done)+" / "+sim.Goals.Count);
            Info(829,301,"Years completed",sim.History.Count.ToString());
            Info(829,347,"Total services",sim.OwnedCount.ToString());
            Info(829,393,"Railway operated",N(sim.RailKm)+" km");
            Info(829,439,"Electrified lines",sim.ElectricCount.ToString());
            Info(829,485,"Final debt",Money(sim.Debt));
            Cap(255,574,"Annual profit");
            Chart();
            Btn(255,755,314,50,"Inspect final map",Close,2);
            Btn(1026,755,315,50,"Main menu",MainMenu);return;
        }
        Tabs(new[]{"Overview","Bank","Annual ledger"});
        if(modalTab==2){
            Headers(303,(266,"Year"),(377,"Revenue"),(523,"Costs"),(673,"Profit"),(832,"Cash"),(995,"Tonnes"),(1157,"Emissions"));
            int n=9,off=StartOf(sim.History.Count,modalRow,n);
            for(int i=0;i<n&&off+i<sim.History.Count;i++){
                var a=sim.History[sim.History.Count-1-i-off];int y=319+i*47;
                DataRow(i,y);T(266,y+29,a.Year.ToString(),18,Mint,bold);
                T(377,y+29,Money(a.Revenue));T(523,y+29,Money(a.Costs));T(673,y+29,Money(a.Profit),18,Sign(a.Profit));
                T(832,y+29,Money(a.Cash));T(995,y+29,N(a.Tonnes));T(1157,y+29,N(a.Emissions)+" t");
            }
            if(sim.History.Count==0)T(270,369,"The first annual report appears after December 2020.",19,Dust);
            Pager(253,764,1092,sim.History.Count,n);return;
        }
        if(modalTab==1){
            Info(255,329,"Available cash",Money(sim.Cash),Sign(sim.Cash));Info(255,387,"Principal owed",Money(sim.Debt));
            Info(255,445,"Credit limit",Money(sim.CreditLimit));Info(255,503,"Annual interest",Percent(sim.InterestRate));
            Info(255,561,"Monthly interest",Money(sim.Interest));
            Meter(255,600,488,sim.Debt/sim.CreditLimit,Gold);
            int k=0;
            foreach(double amount in new[]{500000d,2000000,5000000,10000000}){
                int y=304+k++*78;
                Btn(829,y,243,55,"Borrow "+Money(amount),()=>Order("Borrow "+Money(amount),b=>sim.Loan(amount,b)),1);
                Btn(1085,y,258,55,"Repay "+Money(amount),()=>Order("Repay "+Money(amount),b=>sim.Loan(-amount,b)),0);
            }
            Btn(829,622,514,49,"Repay outstanding principal",sim.Debt>0?()=>Order("Pay off loan",b=>sim.Loan(-sim.Debt,b)):null);
            Para(255,739,1084,"Borrowing increases future interest charges. A negative balance for 90 days ends a campaign outside Sandbox mode.",18,Pale,2);return;
        }
        Cap(255,313,"Estimated this month");Cap(829,313,"Balance sheet");
        Info(255,356,"Freight revenue",Money(sim.Revenue));Info(255,396,"All costs",Money(sim.Costs));
        Info(255,436,"Expected margin",Money(sim.Profit),Sign(sim.Profit));
        Info(255,476,"Booked freight",N(sim.Tonnes)+" t");
        Info(255,516,"Carbon footprint",N(sim.Emissions)+" t CO₂");
        Info(829,356,"Cash",Money(sim.Cash),Sign(sim.Cash));Info(829,396,"Assets",Money(sim.Assets));Info(829,436,"Debt",Money(sim.Debt));
        Info(829,476,"Equity",Money(sim.Equity),Sign(sim.Equity));
        Info(829,516,"Settled result this year",Money(sim.Fiscal.Revenue-sim.Fiscal.Costs));
        Cap(255,569,"Annual profit   /   Last 40 years");Chart();
        T(255,784,"Cash changes on delivery. Current bookings may include freight that arrives in a later month.",17,Dust);
    }
    void Chart(){
        Box(255,590,1089,141,Ink);
        if(sim.History.Count==0){T(285,670,"Yearly results accumulate after your first operating year.",18,Pale);return;}
        var years=sim.History.TakeLast(40).ToArray();
        double max=Math.Max(1,years.Max(a=>Math.Abs(a.Profit)));
        float w=890f/years.Length;Line(387,660,1309,660,Edge);
        T(272,617,Money(max),15,Mint,mono);T(272,713,Money(-max),15,Red,mono);
        for(int i=0;i<years.Length;i++){
            var a=years[i];float h=(float)(a.Profit/max*47);
            Fill(400+w*i,660-Math.Max(0,h),Math.Min(w-3,76),Math.Max(2,Math.Abs(h)),Sign(a.Profit));
            if(w>=63||i%5==0)T(400+w*i,724,a.Year.ToString(),14,Pale,mono);
            if(new Rect2(400+w*i,590,w,138).HasPoint(pointer))hint=a.Year+"   /   "+Money(a.Profit);
        }
    }
    void Policy(){
        Tabs(new[]{"World trade","Risks","Freight accords"});
        if(modalTab==0){
            Cap(255,318,"Market conditions");
            Info(255,371,"AfCFTA",sim.AfCfta?"Phasing in":sim.HistoricalAfCfta?"Starts Jan 2021":"Disabled",Gold);
            Info(255,421,"Oil cost index",Percent(sim.OilIndex));Info(255,471,"African cross-border trade",N(sim.AfricanTrade)+" t");
            Info(255,521,"World trade",N(sim.WorldTrade)+" t");Info(255,571,"Freight accords",sim.Pacts.Count.ToString());
            Info(255,621,"Active disruptions",sim.Incidents.Count.ToString(),sim.Incidents.Count>0?Red:Mint);
            Cap(829,318,"Protect your operations");
            Para(829,369,504,"Trade rules follow the product’s origin. Existing customs unions and phased AfCFTA preferences can lower tariffs. Rates and eligibility are modelled estimates.",19,Pale,5);
            Para(829,532,504,"Insurance offsets some disruption costs. A freight accord improves clearance times without overriding a closure.",19,Pale,4);
            Btn(829,663,507,56,sim.Insured?"Cancel cover • "+Money(sim.Premium)+" / month":"Insure your network",()=>Order("Disruption insurance",b=>sim.SetInsurance(!sim.Insured,b)),1);
            T(255,774,"Historical events and simulated geopolitical scenarios both affect the economy. Future developments are fictional.",17,Dust);return;
        }
        if(modalTab==1){
            var list=sim.Incidents.OrderBy(i=>i.Until).ToList();int n=4,off=StartOf(list.Count,modalRow,n);
            for(int i=0;i<n&&off+i<list.Count;i++){
                var e=list[off+i];int y=292+110*i;Box(253,y,1092,98,Ink);
                T(271,y+33,e.Title,20,Red,bold,0,740);Cap(1322,y+33,"Until "+e.Until.ToString("MMM yyyy"),Gold,16,2);
                Para(271,y+64,1040,e.Text,17,Pale,2,4);
            }
            if(list.Count==0)Para(255,355,829,"No active disruptions. Monitor border policy, fuel costs and port access as time advances.",20);
            Pager(253,764,1092,list.Count,n);return;
        }
        Field(862,208,482,"query",query,"Search country or market");
        var places=sim.Cities.Select(c=>c.Country).Distinct().Where(c=>Has(c,query)).OrderByDescending(c=>sim.Pacts.ContainsKey(c)).ThenBy(c=>c).ToList();
        int offset=StartOf(places.Count,modalRow,7);
        for(int i=0;i<7&&i+offset<places.Count;i++){
            string name=places[i+offset];int y=279+66*i;DataRow(i,y,null,62);
            bool signed=sim.Pacts.TryGetValue(name,out DateTime expiry);
            T(270,y+38,name,18,White,bold);T(672,y+38,signed?"Active to "+expiry.ToString("MMM yyyy"):"Five years of faster clearance",17,Pale);
            Btn(1090,y+9,237,44,signed?"Signed":"Negotiate  •  $650k",signed?null:()=>Order(name+" freight accord",b=>sim.Pact(name,b)),2);
        }
        Pager(253,764,1092,places.Count,7);
    }
}
