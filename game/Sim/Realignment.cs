using System;
using System.Collections.Generic;
using System.Linq;

namespace AfricaSim;

public sealed partial class Campaign
{
    // Compare at every bend of the two polylines. Inserting extra points on
    // straight segments must not turn an unchanged route into a paid project.
    private static bool SameTrack(City a, City b, List<double[]> left, List<double[]> right)
    {
        double scale = Math.Cos((a.Lat + b.Lat) * Math.PI / 360);
        (double x,double y,double length)[] Path(List<double[]> via)
        {
            var points = new (double x,double y,double length)[via.Count+2];
            points[0]=(a.Lon*scale,a.Lat,0);
            for (int i=1;i<points.Length;i++)
            {
                double x=(i<=via.Count?via[i-1][0]:b.Lon)*scale;
                double y=i<=via.Count?via[i-1][1]:b.Lat;
                var p=points[i-1];
                points[i]=(x,y,p.length+Math.Sqrt((x-p.x)*(x-p.x)+(y-p.y)*(y-p.y)));
            }
            return points;
        }
        var u=Path(left); var v=Path(right);
        const double tolerance=.000045; // Approximately five metres.
        if (Math.Abs(u[^1].length-v[^1].length)>tolerance) return false;
        int i=1,j=1;
        while (i<u.Length && j<v.Length)
        {
            double stop=Math.Min(u[i].length,v[j].length);
            var p=u[i-1]; var q=v[j-1];
            double f=(stop-p.length)/Math.Max(1e-12,u[i].length-p.length);
            double g=(stop-q.length)/Math.Max(1e-12,v[j].length-q.length);
            double dx=p.x+f*(u[i].x-p.x)-q.x-g*(v[j].x-q.x);
            double dy=p.y+f*(u[i].y-p.y)-q.y-g*(v[j].y-q.y);
            if (dx*dx+dy*dy>tolerance*tolerance) return false;
            if (u[i].length<=stop)i++;
            if (v[j].length<=stop)j++;
        }
        return true;
    }

    public Quote Realign(int linkId, List<double[]> via, bool commit=false)
    {
        var l=Owned(linkId);
        if(l==null || l.Mode!="Rail")return No("Choose a railway you operate.");
        if(l.ReadyDays>0 || l.PendingVia!=null || l.PendingLevel>0)return No("Finish the current works before redrawing this line.");
        if(l.HeldBlocks.Count>0)return No("Release the signal holds before changing track.");
        if(via==null || via.Count>4096 || via.Any(p=>p==null || p.Length!=2 ||
           !double.IsFinite(p[0]+p[1]) || p[0]<-30 || p[0]>65 || Math.Abs(p[1])>40))
            return No("Choose an alignment inside the African survey area.");
        var a=Cities[l.EndA]; var b=Cities[l.EndB];
        double km=Length(a,b,via);
        if(!double.IsFinite(km) || km<.5 || km>50000)return No("Invalid railway length.");
        if(SameTrack(a,b,l.Via,via))return No("Move a bend or choose a different alignment.");
        double factor=Survey.For(a,b,via,"Rail").Factor;
        double renewal=Math.Min(km,Math.Max(0,l.Km-l.TransferKm));
        double extra=km-renewal;
        double cost=300000+19400*factor*(.45*renewal+extra);
        double days=12+(renewal/6.4+extra/2.9)*(1+.55*(factor-1));
        if(a.Country!=b.Country){cost*=1.075;days+=12;}
        int now=DayIndex;
        foreach(var t in Traffic)
            if(t.LinkId==l.Id && !t.Paid) days=Math.Max(days,t.Start+t.Duration-now);
        if(now+days>(LastDay-new DateTime(2020,1,1)).Days)return No("The project would finish after the campaign.");
        var q=Offer(cost,$"{l.Km:N1} to {km:N1} km. Pause new bids. Booked trains finish on the old track before reopening.",(int)Math.Ceiling(days),linkId);
        q.Km=km;
        if(q.Ok && commit)
        {
            l.PendingVia=via.Select(p=>p.ToArray()).ToList();
            l.ReadyDays=q.Days;
            Cash-=q.Cost; Assets+=q.Cost; l.CostBasis+=q.Cost;
            l.Status="Realigning";
            Preview();
            Report("Track works started",$"{l.A} to {l.B} pauses new bookings for at least {q.Days} days. Existing trains keep their timetables.");
        }
        return q;
    }

    private void FinishRealignment(Link l)
    {
        // Upstream block holds and border closures may extend an earlier
        // booking beyond the original completion estimate.
        if(Traffic.Exists(t=>t.LinkId==l.Id && !t.Paid))
        {
            l.ReadyDays=1;
            l.Status="Clearing traffic";
            return;
        }
        if(l.Realignments==0)
        {
            l.OriginalVia=l.Via;
            l.OriginalTransferKm=l.TransferKm;
            l.OriginalHistoricalRoute=l.HistoricalRoute;
            l.OriginalTracedRoute=l.TracedRoute;
        }
        l.Realignments++;
        l.Via=l.PendingVia;
        l.PendingVia=null;
        l.Km=Math.Max(1,Length(Cities[l.EndA],Cities[l.EndB],l.Via));
        l.HistoricalRoute=l.TracedRoute=false;
        l.TransferKm=0;
        l.MaxDepartures=Frequency(l);
        l.Departures=Math.Min(l.Departures,l.MaxDepartures);
        _sections.Remove(l.Id);
        _trafficDay=-1;
        l.Status=l.Active?"Opening next month":"Suspended";
        Report("Track works complete",$"{l.A} to {l.B} now covers {l.Km:N1} km with {l.BlockCount} signal blocks.");
        Preview();
    }
}
