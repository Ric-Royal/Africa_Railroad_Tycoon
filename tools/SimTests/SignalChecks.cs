using System;
using System.Collections.Generic;
using System.Linq;
using AfricaSim;

internal static class SignalChecks
{
    private static void Verify(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    internal static void Timetable(Campaign c)
    {
        var schedule = new Dictionary<(int,int), List<(int open,int exit)>>();
        foreach (var t in c.Traffic)
        {
            if (t.Paid || c.Links[t.LinkId].Mode != "Rail") continue;
            var l = c.Links[t.LinkId];
            var p = t.Path;
            Verify(p != null && p.Start == t.Start && p.Entry.Length == l.BlockCount,"Missing path");
            int exit = t.Start * 1440;
            for (int i = 0; i < p.Count; i++)
            {
                var block = (l.Id,t.From == l.A ? i : l.BlockCount-1-i);
                Verify(p.Entry[i] >= exit,"Skipped a block");
                exit = p.Entry[i] + p.Run;
                if (!schedule.TryGetValue(block, out var slots)) schedule[block] = slots = new();
                slots.Add((p.Entry[i] - p.Lead, exit));
            }
            Verify(exit <= (t.Start + t.Duration) * 1440,"Settled before arrival");
            if (p.Count < p.Entry.Length) Verify(l.HeldBlocks.Count > 0,"Unrecoverable path");
        }
        foreach (var pair in schedule)
        {
            int last = -1;
            foreach (var slot in pair.Value.OrderBy(x=>x.open))
            {
                Verify(slot.open>=last,"Conflicting reservations on "+pair.Key);
                last = slot.exit;
            }
        }
        var orders = c.Orders.ToDictionary(o=>o.Booking);
        foreach (var chain in c.Traffic.GroupBy(t=>t.Booking))
        {
            int due = 0;
            foreach (var t in chain)
            {
                Verify(t.Start >= due,"Missed connection");
                due = t.Start + t.Duration;
            }
            Verify(orders[chain.Key].Arrival == due,"Customer received freight at wrong time");
        }
    }

    public static void Run(Campaign initial)
    {
        string original = initial.Save();
        var c = Campaign.Load(original);
        Timetable(c);
        var legacy = Campaign.Load(original);
        foreach (var t0 in legacy.Traffic) t0.Path = null;
        var migrated = Campaign.Load(legacy.Save());
        Timetable(migrated);
        Verify(migrated.Save()==Campaign.Load(migrated.Save()).Save(),"Legacy timetable migration");
        var l = c.Links.Single(l=>l.Owned);
        var active = c.Trains(l.Id);
        Verify(active.Count > 0 && active.All(t=>c.Shipments.Contains(t)), "No starter train");
        var t = active.First();
        int first = t.From == l.A ? 0 : l.BlockCount-1;
        int dir = t.From == l.A ? 1 : -1;
        int block = first + dir;
        var authority = c.Signals(l.Id)[first];
        Verify(authority.Reserved && !authority.Occupied && authority.TrainId==t.Id,"No advance route lock");
        Verify((dir==1?authority.AspectB:authority.AspectA)=="Red","Opposition not protected");
        double frac = (t.Path.Entry[0]+t.Path.Run*.2)/1440;
        var occupied = c.Signals(l.Id,frac)[first];
        Verify(occupied.Occupied && occupied.TrainId==t.Id && occupied.AspectA=="Red" && occupied.AspectB=="Red","Occupied signal");
        var run = c.TrainState(t.Id,frac);
        Verify(run.Block==first && run.SpeedKph>0 && run.DistanceKm>0 && run.Progress>0,"No motion");
        Verify(!c.HoldBlock(l.Id,-1,true,true).Ok && !c.HoldBlock(l.Id,l.BlockCount,true,true).Ok,"Unsafe range");
        Verify(c.HoldBlock(l.Id,block,true).Ok && c.Save()==original,"Hold preview mutated calendar");
        Verify(c.HoldBlock(l.Id,block,true,true,frac).Ok && !c.HoldBlock(l.Id,block,true,true,frac).Ok,"Hold operation");
        Verify(c.TrainState(t.Id,frac).Progress==run.Progress && c.TrainState(t.Id,frac).Aspect=="Red","Hold rewound a train");
        var order = c.Orders.Single(o=>o.Booking==t.Booking);
        int arrival = order.Arrival;
        double oldCost = t.Costs;
        double waitFrac = (t.Path.Entry[0] + t.Path.Run + 1)/1440d;
        var stop = c.TrainState(t.Id,waitFrac);
        Verify(stop.Waiting && stop.SpeedKph==0 && stop.Aspect=="Red" && Math.Abs(stop.Progress*l.BlockCount-1)<.001,"Did not wait at stop signal");
        c.Advance(5);
        Verify(!t.Paid && t.Late && t.Costs>oldCost && order.Arrival>arrival && c.TrainState(t.Id).Progress==stop.Progress,"Held delivery escaped");
        Verify(c.Signals(l.Id)[block].Held && c.Signals(l.Id)[block].TrainId<0,"Protected block entered");
        Timetable(c);
        var saved = c.Save();
        var copy = Campaign.Load(saved);
        Verify(saved==copy.Save(),"Held save not stable");
        foreach(var game in new[]{c,copy})
        {
            Verify(game.HoldBlock(l.Id,block,false,true,.15).Ok,"Release");
            Timetable(game);
            Verify(game.TrainState(t.Id,.45).Progress>stop.Progress,"Did not resume");
            game.Advance(10);
        }
        Verify(t.Paid && c.Save()==copy.Save(),"Release settlement after reload");
        Console.WriteLine($"Train {t.Id} waited at {t.From} → {t.To}, block {block+1}. Delivery delayed {order.Arrival-arrival} days. Detention ${t.Costs-oldCost:N2}.");
        c = Campaign.Load(original);
        l = c.Links[l.Id];
        double before = c.Cash;
        var price = c.UpgradeSignals(l.Id);
        Verify(price.Ok && c.Save()==original && c.UpgradeSignals(l.Id,true).Ok && c.Cash==before-price.Cost && l.SignalLevel==2,"Signal investment");
        Verify(c.UpgradeSignals(l.Id,true).Ok && c.UpgradeSignals(l.Id,true).Ok && !c.UpgradeSignals(l.Id,true).Ok,"Upgrade ceiling");
        c.Advance(31);
        var control = Campaign.Load(original);
        control.Advance(31);
        Verify(l.Capacity>control.Links[l.Id].Capacity && c.Traffic.Any(t=>t.LinkId==l.Id && t.Path.Lead==4),"No upgraded timetable");
        for(int i=0;i<l.BlockCount;i++) Verify(c.HoldBlock(l.Id,i,true,true).Ok,"Hold entire line");
        c.Advance(40);
        Verify(l.Capacity==0 && l.Tonnes==0 && c.Trains(l.Id).Count>0,"Overbooked closed line");
        Verify(c.Save()==Campaign.Load(c.Save()).Save(),"Unstable held timetable at month boundary");
        Timetable(c);
        for(int i=0;i<l.BlockCount;i++) Verify(c.HoldBlock(l.Id,i,false,true,.1).Ok,"Release line");
        Timetable(c);
        c.Advance(35);
        Verify(l.Capacity>0 && l.Tonnes>0,"Closed line failed to recover");
        var aspects = new HashSet<string>();
        bool bothWays=false, waits=false;
        for(int i=0;i<40;i++)
        {
            if(i%10==0) Timetable(c);
            foreach(var line in c.Shipments.Where(t=>t.Path!=null).GroupBy(t=>t.LinkId))
            {
                bothWays |= line.Select(t=>t.From).Distinct().Count()>1;
                foreach(double f in new[]{0,.24,.57,.89})
                {
                    var blocks = c.Signals(line.Key,f);
                    foreach(var b in blocks)
                    {
                        aspects.Add(b.AspectA); aspects.Add(b.AspectB);
                        Verify(!b.Occupied||b.AspectA=="Red"&&b.AspectB=="Red","Occupied block green");
                    }
                    foreach(var job in line)
                    {
                        var state = c.TrainState(job.Id,f);
                        waits |= state.Waiting;
                        if (state.SpeedKph>0) Verify(blocks[state.Block].TrainId==job.Id && blocks[state.Block].Occupied,"Train without authority");
                    }
                }
            }
            c.Advance(1);
        }
        Verify(aspects.SetEquals(new[]{"Red","Yellow","Green"})&&bothWays&&waits,"Missing caution, opposing traffic or queues");
        Console.WriteLine("Interlocking, hold/release, transfer, signal investment and opposing traffic checks passed");
    }
}
