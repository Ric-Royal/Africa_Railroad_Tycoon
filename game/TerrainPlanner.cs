using System;
using System.Collections.Generic;
using AfricaSim;

// Bounded least-cost search on a grid aligned with the two markets. Each
// transition advances one cross-section. Keeping incoming heading in the
// state permits curvature constraints without a continent-wide raster graph.
internal sealed class TerrainPlanner
{
    const double North=111.195,Rad=Math.PI/180,Infinity=double.PositiveInfinity;
    const int Directions=5,MaxSteps=174;
    readonly record struct Point(double X,double Y);
    readonly record struct Cell(double Z,int Land,bool River,bool Blocked){
        public bool Wet=>River||Land==10;
    }
    readonly City a,b;
    readonly string mode;
    readonly double east,length,gradeLimit,turnLimit,terrainRate,bendRate,spacing;
    readonly Point start,end;
    readonly bool shoreA,shoreB;
    double directPrice,bestPrice;
    bool feasible;
    List<double[]> best;
    public static (List<double[]> Via,string Message) Plan(City a,City b,string mode)
    {
        if(mode is not ("Rail" or "Road" or "Pipe"))return (null,"Land surveys are available for rail, roads and pipelines.");
        static bool Local(City c)=>c!=null&&!c.Overseas&&c.Lon>=-30&&c.Lon<=65&&c.Lat>=-40&&c.Lat<=40;
        if(!Local(a)||!Local(b))return (null,"Select two African markets in the survey area.");
        if(Survey.Ground==null&&Survey.Terrain==null)return (null,"The elevation survey is unavailable.");
        return new TerrainPlanner(a,b,mode).Find();
    }
    TerrainPlanner(City a,City b,string mode)
    {
        this.a=a;this.b=b;this.mode=mode;
        start=new(a.Lon,a.Lat);end=new(b.Lon,b.Lat);
        east=North*Math.Cos((a.Lat+b.Lat)*.5*Rad);
        length=Math.Sqrt(D2(start,end));
        shoreA=Survey.Sample(a.Lon,a.Lat).Land==10;
        shoreB=Survey.Sample(b.Lon,b.Lat).Land==10;
        spacing=Survey.Ground==null?5.5:1.05;
        // Strategic grade envelopes in metres per kilometre. Survey heights
        // approximate the ground; cutting, filling and bridging affect price.
        (gradeLimit,turnLimit,terrainRate,bendRate)=mode switch {
            "Rail"=>(42,51,1.0,1.15),"Road"=>(85,75,.71,.48),_=>(175,78,.54,.27)};
    }
    (List<double[]>,string) Find()
    {
        const string smaller="Survey a shorter section to compare terrain options.";
        if(length<Math.Max(3,spacing*2))return (null,"Markets are too close for the terrain grid to resolve a detour.");
        if(length>3200)return (null,smaller);
        var direct=Survey.For(a,b,null,mode);
        bestPrice=directPrice=direct.Factor*Distance(start,end);
        int steps=Math.Clamp((int)Math.Ceiling(length/(spacing*2.65)),8,MaxSteps);
        double width=direct.WaterKm>length*.08?.45:.235;
        Search(steps,width,.53);
        // Small routes get a second pass with finer longitudinal spacing
        // and a different lateral grid to expose narrow valleys.
        // Each pass is bounded by MaxSteps, a 153-cell cross-section and
        // five directions. Pick the same passes regardless of CPU load.
        if(steps<115)
            Search(Math.Min(MaxSteps,steps*3/2),width,.43);
        else if(best==null)
            Search(steps,width,.87);
        if(best!=null)
            return (best,$"Terrain survey  •  {100*(1-bestPrice/directPrice):0.0}% lower linear works cost vs direct  •  {best.Count} bends");
        return (null,feasible?"No lower-cost alignment found than the direct line.":"No pass found within the water and grade limits. Try shorter sections.");
    }
    double D2(Point p,Point q){
        double dx=(p.X-q.X)*east,dy=(p.Y-q.Y)*North;
        return dx*dx+dy*dy;
    }
    static double Distance(Point p,Point q)
    {
        double dx=Math.Sin((q.X-p.X)*Rad*.5),dy=Math.Sin((q.Y-p.Y)*Rad*.5);
        return 12742*Math.Asin(Math.Sqrt(Math.Min(1,dy*dy+dx*dx*Math.Cos(p.Y*Rad)*Math.Cos(q.Y*Rad))));
    }
    Cell Sample(Point p)
    {
        if(p.X< -30||p.X>65||p.Y< -40||p.Y>40)return new(0,0,false,true);
        var s=Survey.Sample(p.X,p.Y);
        // Several port coordinates fall in the first coastal water pixel.
        // Permit access out of that pixel but never a sea route or lake shortcut.
        bool open=s.Land==10&&!s.River;
        if(open&&(shoreA&&D2(start,p)<6.25||shoreB&&D2(end,p)<6.25))open=false;
        return new(s.Z,s.Land,s.River,open);
    }
    // Intersect every land-cover cell of an edge. Sampling at fixed intervals
    // alone could miss diagonal shortcuts clipping a water pixel.
    bool WaterFree(Point a,Point b)
    {
        double resolution=Survey.Ground==null?12:60;
        double dx=(b.X-a.X)*resolution,dy=(a.Y-b.Y)*resolution;
        double x=(a.X+30)*resolution+.5,y=(40-a.Y)*resolution+.5;
        static double Boundary(double x,double delta)
        {
            if(Math.Abs(delta)<1e-12)return Infinity;
            return ((delta>0?Math.Floor(x)+1:Math.Ceiling(x)-1)-x)/delta;
        }
        double tx=Boundary(x,dx),ty=Boundary(y,dy);
        double t=0;
        while(t<1){
            double next=Math.Min(1,Math.Min(tx,ty)),mid=(next+t)*.5;
            // Skip costly height interpolation for ordinary dry cells.
            int cell=(int)(y+mid*dy)*Survey.Width+(int)(x+mid*dx);
            if((Survey.Ground==null||Survey.Cover(cell)==10)
                && Sample(new(a.X+mid*(b.X-a.X),a.Y+mid*(b.Y-a.Y))).Blocked)return false;
            if(tx<=next)tx+=1/Math.Abs(dx);
            if(ty<=next)ty+=1/Math.Abs(dy);
            t=next;
        }
        return true;
    }
    double Leg(Point p,Point q,Cell origin,Cell finish,double km,bool validate)
    {
        if(origin.Blocked||finish.Blocked||!WaterFree(p,q))return Infinity;
        int n=Math.Max(1,(int)Math.Ceiling(km/(spacing*(validate?.45:1.2))));
        double step=km/n,cost=km;
        var last=origin;
        if(!origin.Wet&&!finish.Wet&&Math.Abs(finish.Z-origin.Z)>km*gradeLimit)return Infinity;
        for(int i=1;i<=n;i++){
            double t=(double)i/n;
            var s=i==n?finish:Sample(new(p.X+(q.X-p.X)*t,p.Y+(q.Y-p.Y)*t));
            if(s.Blocked)return Infinity;
            if(s.Wet)cost+=terrainRate*(step*2.45+(last.Wet?0:3));
            if(s.Land!=10)cost+=terrainRate*step*Survey.Premium[s.Land];
            if(!last.Wet&&!s.Wet){
                double rise=Math.Abs(s.Z-last.Z);
                if(rise>gradeLimit*step*2.3)return Infinity;
                cost+=terrainRate*(rise/70+(rise>18*step?step*1.25:0)+Math.Max(0,rise-gradeLimit*step*.65)/45);
            }
            last=s;
        }
        return cost;
    }

    void Search(int steps,double halfWidth,double ratio)
    {
        int radius=Math.Clamp((int)Math.Ceiling(steps*halfWidth/ratio),4,76);
        int width=2*radius+1,row=width*Directions;
        double advance=length/steps;
        double dx=(end.X-start.X)/steps,dy=(end.Y-start.Y)/steps;
        double sx=-dy*North/east*ratio,sy=dx*east/North*ratio;
        Point Grid(int i,double j)=>new(start.X+i*dx+j*sx,start.Y+i*dy+j*sy);
        double Heading(int h)=>Math.Atan((h-2)*ratio)/Rad;
        var turn=new double[Directions*Directions];
        var lengths=new double[Directions];
        for(int h=0;h<Directions;h++){
            double slope=(h-2)*ratio;
            lengths[h]=advance*Math.Sqrt(1+slope*slope);
            for(int k=0;k<Directions;k++){
                double angle=Math.Abs(Heading(h)-Heading(k));
                turn[h*Directions+k]=angle>turnLimit?Infinity:bendRate*angle*angle/(45*45);
            }
        }
        var before=new double[row];var next=new double[row];
        var pred=new byte[(steps+1)*row];
        var left=new Cell[width];var right=new Cell[width];
        Array.Fill(before,Infinity);
        before[radius*Directions+2]=0;
        left[radius]=Sample(start);
        for(int i=1;i<=steps;i++)
        {
            Array.Fill(next,Infinity);
            bool found=false;
            int extent=Math.Min(radius,2*Math.Min(i,steps-i));
            for(int j=-extent;j<=extent;j++)
            {
                int index=radius+j;
                Point dest=Grid(i,j);
                Cell cell=right[index]=Sample(dest);
                if(cell.Blocked)continue;
                for(int h=0;h<Directions;h++){
                    int from=index-(h-2);
                    if(from<0||from>=width)continue;
                    double cheapest=Infinity;
                    int incoming=0;
                    for(int k=0;k<Directions;k++){
                        double cost=before[from*Directions+k]+(i==1?0:turn[h*Directions+k]);
                        if(cost<cheapest){cheapest=cost;incoming=k;}
                    }
                    if(!double.IsFinite(cheapest))continue;
                    double leg=Leg(Grid(i-1,from-radius),dest,left[from],cell,lengths[h],false);
                    if(!double.IsFinite(leg))continue;
                    int state=index*Directions+h;
                    next[state]=cheapest+leg;
                    pred[i*row+state]=(byte)incoming;
                    found=true;
                }
            }
            if(!found)return;
            (left,right)=(right,left);(before,next)=(next,before);
        }
        int heading=0;
        for(int i=1;i<Directions;i++)if(before[radius*Directions+i]<before[radius*Directions+heading])heading=i;
        var offsets=new double[steps+1];
        int pos=radius;
        for(int i=steps;i>0;i--){
            int previous=pred[i*row+pos*Directions+heading];
            pos-=heading-2;
            offsets[i-1]=pos-radius;
            heading=previous;
        }
        // Smooth before simplifying. Every candidate is checked again for
        // water, grades and the exact in-game survey price after rounding.
        for(int pass=0;pass<4;pass++){
            var via=new List<double[]>();
            var smooth=new double[steps+1];
            for(int i=1;i<steps;i++){
                if(Math.Abs(offsets[i-1]+offsets[i+1]-2*offsets[i])>.00001){
                    Point p=Grid(i,offsets[i]);
                    via.Add(new[]{p.X,p.Y});
                }
                smooth[i]=.5*offsets[i]+.25*(offsets[i-1]+offsets[i+1]);
            }
            offsets=smooth;
            Consider(via);
        }
    }
    void Consider(List<double[]> via)
    {
        Point prev=start;
        Cell last=Sample(start);
        double km=0,angle=0;
        for(int i=0;i<=via.Count;i++){
            Point q=i==via.Count?end:new(via[i][0],via[i][1]);
            double direction=Math.Atan2((q.Y-prev.Y)*North,(q.X-prev.X)*east);
            if(i>0&&Math.Abs(Math.IEEERemainder(direction-angle,2*Math.PI))>turnLimit*Rad)return;
            angle=direction;
            Cell here=Sample(q);
            double len=Distance(prev,q);
            if(!double.IsFinite(Leg(prev,q,last,here,len,true)))return;
            km+=len;
            last=here;prev=q;
        }
        feasible=true;
        if(via.Count==0)return;
        var survey=Survey.For(a,b,via,mode);
        double price=km*survey.Factor;
        if(price<bestPrice&&price<directPrice*.999){
            best=via;bestPrice=price;
        }
    }
}
