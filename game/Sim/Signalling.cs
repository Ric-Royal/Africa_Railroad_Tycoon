using System;
using System.Collections.Generic;

namespace AfricaSim;

// The economy settles at midnight. Train movements have their own minute
// timetable. A freight lot occupies one representative train path, including
// the wagons carrying that lot. Sidings at boundaries let opposing trains pass.
public sealed class RailPath
{
    public int Start, Run, Lead, Count, Wait, Terminal;
    // Absolute campaign minutes in travel order, including the reverse service.
    public int[] Entry = Array.Empty<int>();
}

public sealed class SignalBlock
{
    public int Index, TrainId = -1;
    public string AspectA = "Green", AspectB = "Green", Status = "", From = "", To = "";
    public double Start, End;
    public bool Held, Occupied, Reserved;
}

public sealed class TrainReading
{
    public int TrainId, Block;
    public string Aspect = "Green", Status = "";
    public double Progress, DistanceKm, SpeedKph, WaitHours;
    public bool Waiting;
}

public sealed partial class Campaign
{
    private const int MinutesInDay = 1440;
    private readonly Dictionary<int,List<Shipment>> _movingTrains = new();
    private readonly Dictionary<int,Shipment> _trains = new();
    private bool _hasStoppedTrains;
    private readonly record struct Slot(int Open, int Enter, int Exit, Shipment Train);

    // Each single-track block has one shared interlocking for BOTH directions.
    // Its calendar contains exclusive, half-open [Open,Exit) intervals.
    private sealed class Section
    {
        private readonly List<Slot> _slots = new();
        public void Clear() => _slots.Clear();
        private int FirstAfter(double minute)
        {
            int lo = 0, hi = _slots.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (_slots[mid].Exit <= minute) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }
        public Slot At(double minute)
        {
            int i = FirstAfter(minute);
            return i < _slots.Count && _slots[i].Open <= minute ? _slots[i] : default;
        }
        public void Release(int open)
        {
            int i = FirstAfter(open);
            if (i < _slots.Count && _slots[i].Open == open) _slots.RemoveAt(i);
        }
        public int Reserve(Shipment train, int open)
        {
            var p = train.Path;
            int i = FirstAfter(open);
            while (i < _slots.Count && _slots[i].Open < open + p.Lead + p.Run)
                open = _slots[i++].Exit;
            _slots.Insert(i, new Slot(open, open + p.Lead, open + p.Lead + p.Run, train));
            return open + p.Lead;
        }
    }
    private readonly Dictionary<int,Section[]> _sections = new();

    private static int Index(Shipment t, Link l, int step) =>
        t.From == l.A ? step : t.Path.Entry.Length - 1 - step;

    private static RailPath NewPath(Shipment t, Link l)
    {
        int n = l.BlockCount;
        double speed = (l.Electrified ? 850 : 660) * Math.Sqrt(1 + .36 * (l.Level - 1)) * (1 + .06 * (l.SignalLevel - 1));
        int run = Math.Max(20, (int)Math.Ceiling(l.Km / speed * MinutesInDay / n));
        int lead = Math.Min(run / 2, l.SignalLevel switch { 1 => 24, 2 => 14, 3 => 8, _ => 4 });
        // Retain border inspections and the pre-existing journey time for
        // terminal handling. Up to six hours of slack can absorb short waits.
        int terminal = Math.Max(0, t.Duration * MinutesInDay - n * run - lead - 360);
        return new RailPath { Start = t.Start, Run = run, Lead = lead, Terminal = terminal, Entry = new int[n] };
    }

    private static void ChargeDelay(Shipment t, Link l, int wait)
    {
        var p = t.Path;
        double hours = (wait - p.Wait) / 60.0;
        if (hours == 0) return;
        // Crew and wagon detention is paid at leg settlement. Update the
        // operating forecast when a future slot is changed or cancelled.
        double charge = hours * (.10 * t.Tonnes + Math.Min(18, t.Tonnes));
        l.WaitHours = Math.Max(0, l.WaitHours + hours);
        t.Costs += charge;
        l.Costs += charge;
        p.Wait = wait;
    }

    // Existing paths have priority. The order of Traffic is the booking
    // order, with all legs of a booking contiguous and in itinerary order.
    // A later time on one leg therefore propagates to every onward transfer.
    private void PlanSignals(int manualLink = -1, int minute = -1, bool rollover = false)
    {
        if (minute < 0) minute = DayIndex * MinutesInDay;
        _trains.Clear();
        _hasStoppedTrains = false;
        foreach (var l in Links)
        {
            if (l.Mode != "Rail") continue;
            if (!_sections.TryGetValue(l.Id, out var sections))
            {
                sections = _sections[l.Id] = new Section[l.BlockCount];
                for (int i = 0; i < sections.Length; i++) sections[i] = new();
            }
            else foreach (var b in sections) b.Clear();
        }
        foreach (var t in Traffic)
        {
            if (t.Paid || Links[t.LinkId].Mode != "Rail") continue;
            var l = Links[t.LinkId];
            _trains[t.Id] = t;
            var p = t.Path;
            if (p == null || p.Start != t.Start) continue;
            var sections = _sections[l.Id];
            for (int j = 0; j < p.Count; j++)
            {
                int block = Index(t, l, j);
                int open = p.Entry[j] - p.Lead;
                // An authority already given must be honoured. A hold only
                // cancels paths that have not reserved this section yet.
                if (l.Id == manualLink && open > minute && l.HeldBlocks.Contains(block))
                {
                    Array.Clear(p.Entry, j, p.Count - j);
                    p.Count = j;
                    break;
                }
                sections[block].Reserve(t, open);
            }
        }
        int booking = -1, shift = 0;
        Dictionary<int,int> changes = null;
        foreach (var t in Traffic)
        {
            if (t.Paid) continue;
            if (booking != t.Booking) { booking = t.Booking; shift = 0; }
            if (shift != 0) { t.Start += shift; t.Late = true; }
            var l = Links[t.LinkId];
            if (l.Mode != "Rail") continue;
            var sections = _sections[l.Id];
            var p = t.Path;
            bool fresh = p == null;
            if (fresh) p = t.Path = NewPath(t, l);
            int n = p.Entry.Length;
            if (p.Start != t.Start)
            {
                // A previous leg or an international closure shifted this
                // departure. Release its now unusable future reservations.
                if (p.Start == t.Start - shift)
                    for (int j = 0; j < p.Count; j++)
                        sections[Index(t,l,j)].Release(p.Entry[j] - p.Lead);
                p.Count = 0;
                p.Start = t.Start;
                Array.Clear(p.Entry);
            }
            if (p.Count == n) continue;
            int start = t.Start * MinutesInDay;
            int ready = p.Count == 0 ? start : p.Entry[p.Count - 1] + p.Run - p.Lead;
            if (!fresh) ready = Math.Max(ready, minute);
            while (p.Count < n)
            {
                int block = Index(t, l, p.Count);
                if (l.HeldBlocks.Contains(block)) break;
                int entry = sections[block].Reserve(t, ready);
                p.Entry[p.Count++] = entry;
                ready = entry + p.Run - p.Lead;
            }
            bool stopped = p.Count < n;
            _hasStoppedTrains |= stopped;
            int finish = p.Count == 0 ? start : p.Entry[p.Count - 1] + p.Run;
            if (stopped) finish = Math.Max(finish, minute);
            int wait = Math.Max(0, finish - start - p.Count * p.Run - (p.Count > 0 ? p.Lead : 0));
            if (!stopped || manualLink == l.Id || rollover || fresh) ChargeDelay(t, l, wait);
            // A held train has no terminal ETA. Extend it through the next
            // settlement and add terminal dwell on actual release only.
            int arrival = (finish + (stopped ? 0 : p.Terminal) + MinutesInDay - 1) / MinutesInDay;
            if (stopped && rollover) arrival = Math.Max(arrival, DayIndex + 2);
            int extra = arrival - (t.Start + t.Duration);
            if (extra <= 0) continue;
            t.Duration += extra;
            t.Days = t.Duration;
            t.Late = true;
            shift += extra;
            (changes ??= new())[booking] = shift;
        }
        if (changes == null) return;
        foreach (var order in Orders)
            if (changes.TryGetValue(order.Booking, out int days)) order.Arrival += days;
    }

    private void ExtendHolds()
    {
        if (!_arrivals.TryGetValue(DayIndex + 1, out var arrivals)) return;
        foreach (var t in arrivals)
        {
            if (t.Path == null || t.Path.Count == t.Path.Entry.Length) continue;
            PlanSignals(minute: (DayIndex+1)*MinutesInDay, rollover: true);
            RebuildCalendar();
            Preview();
            return;
        }
    }

    public Quote HoldBlock(int linkId, int block, bool hold, bool commit = false, double frac = 0)
    {
        Link l = Owned(linkId);
        if (l == null || l.Mode != "Rail" || block < 0 || block >= l.BlockCount ||
            l.ReadyDays > 0 && l.PendingLevel == 0 || !double.IsFinite(frac)) return No("Select a block on your open railway.");
        if (l.HeldBlocks.Contains(block) == hold) return No(hold ? "Already held." : "Already released.");
        var q = Offer(0, hold
            ? $"Protect block {block+1}. Committed trains clear first. Other trains wait at sidings and new bookings pause."
            : $"Release block {block+1}. Dispatch waiting trains into the next available slots.", id: linkId);
        if (commit && q.Ok)
        {
            if (hold) l.HeldBlocks.Add(block); else l.HeldBlocks.Remove(block);
            if (l.HeldBlocks.Count != 0) l.Status = "Signal hold";
            else if (l.Status == "Signal hold") l.Status = l.Active ? (l.Capacity > 0 ? "Operating" : "Opening next month") : "Suspended";
            PlanSignals(linkId, (int)Clock(frac));
            RebuildCalendar();
            Preview();
        }
        return q;
    }

    public Quote UpgradeSignals(int linkId, bool commit = false)
    {
        Link l = Owned(linkId);
        if (l == null || l.Mode != "Rail" || l.ReadyDays > 0) return No("Select an open railway that you operate.");
        if (l.SignalLevel >= 4) return No("Signalling is fully upgraded.");
        int level = l.SignalLevel + 1;
        var q = Offer((42000 * l.BlockCount + 760 * l.Km) * (1 + .4 * (level - 2)),
            $"Level {level} signalling. Shorter headways, +8% of base capacity, +6% of base speed and ${95*l.BlockCount:N0}/month upkeep from the next timetable.", id: linkId);
        if (commit && q.Ok)
        {
            Cash -= q.Cost;
            l.CostBasis += q.Cost;
            Assets += q.Cost;
            l.SignalLevel = level;
            Report("Signalling upgraded", $"{l.A} to {l.B} will run level {level} signalling at the next monthly timetable.");
            Preview();
        }
        return q;
    }

    private double Clock(double frac) => (DayIndex + Math.Clamp(double.IsFinite(frac) ? frac : 0, 0, .999999999)) * MinutesInDay;

    public List<Shipment> Trains(int linkId)
    {
        CurrentTraffic();
        return _movingTrains.TryGetValue(linkId, out var list) ? list : new();
    }

    private string Aspect(Link l, int block, int direction, double minute)
    {
        if (block < 0 || block >= l.BlockCount || !_sections.TryGetValue(l.Id,out var sections)) return "Green";
        var slot = sections[block].At(minute);
        if (slot.Train != null)
        {
            if (minute >= slot.Enter || (slot.Train.From == l.A) != (direction > 0)) return "Red";
        }
        else if (l.HeldBlocks.Contains(block)) return "Red";
        int next = block + direction;
        if (next >= 0 && next < sections.Length &&
            (l.HeldBlocks.Contains(next) || sections[next].At(minute).Train != null)) return "Yellow";
        return "Green";
    }

    public List<SignalBlock> Signals(int linkId, double frac = 0)
    {
        var result = new List<SignalBlock>();
        if (linkId < 0 || linkId >= Links.Count || Links[linkId].Mode != "Rail") return result;
        var l = Links[linkId];
        int n = l.BlockCount;
        double minute = Clock(frac);
        _sections.TryGetValue(linkId, out var sections);
        for (int i = 0; i < n; i++)
        {
            var slot = sections == null ? default : sections[i].At(minute);
            bool occupied = slot.Train != null && minute >= slot.Enter;
            bool held = l.HeldBlocks.Contains(i);
            result.Add(new SignalBlock
            {
                Index = i, Start = (double)i/n, End = (double)(i+1)/n, Held = held,
                TrainId = slot.Train?.Id ?? -1, From = slot.Train?.From ?? "", To = slot.Train?.To ?? "",
                Occupied = occupied, Reserved = !occupied && slot.Train != null,
                Status = occupied ? "Occupied" : slot.Train != null ? "Reserved" : held ? "Held" : "Clear",
                AspectA = Aspect(l, i, 1, minute), AspectB = Aspect(l, i, -1, minute)
            });
        }
        return result;
    }

    // Returns progress in travel direction. Waiting trains are in a siding
    // off the main line, exactly at the entry to the protected section.
    private static double Location(Shipment t, double minute, out int step, out bool moving)
    {
        var p = t.Path;
        moving = false;
        for (step = 0; step < p.Count; step++)
        {
            int enter = p.Entry[step];
            if (minute >= enter + p.Run) continue;
            if (minute < enter) break;
            moving = true;
            return (step + (minute - enter) / p.Run) / p.Entry.Length;
        }
        return (double)step / p.Entry.Length;
    }

    public TrainReading TrainState(int shipmentId, double frac = 0)
    {
        if (!_trains.TryGetValue(shipmentId, out var t) || DayIndex < t.Start || DayIndex >= t.Start+t.Duration) return null;
        var l = Links[t.LinkId];
        var p = t.Path;
        int n = p.Entry.Length, dir = t.From == l.A ? 1 : -1;
        double minute = Clock(frac);
        double progress = Location(t, minute, out int step, out bool moving);
        bool arrived = step == n;
        int block = Index(t, l, Math.Min(n-1,step));
        int signal = moving ? block+dir : block;
        string aspect = arrived ? "Green" : Aspect(l, signal, dir, minute);
        bool authorised = !moving && step < p.Count && minute >= p.Entry[step] - p.Lead;
        bool waiting = !moving && !arrived && !authorised;
        if (waiting) aspect = "Red";
        double wait = arrived ? p.Wait : Math.Max(0, minute - t.Start * MinutesInDay - progress * n * p.Run - p.Lead);
        return new TrainReading
        {
            TrainId = t.Id, Block = block, Progress = progress, Waiting = waiting, Aspect = aspect,
            SpeedKph = moving ? l.Km * 60 / n / p.Run : 0,
            DistanceKm = moving ? Math.Max(0, (double)(step+1)/n - progress) * l.Km : 0,
            WaitHours = wait/60,
            Status = arrived ? "At terminal" : moving ? "Running" : authorised ? "Reserved" :
                l.HeldBlocks.Contains(block) ? "Signal hold" : "Waiting for clearance"
        };
    }
}
