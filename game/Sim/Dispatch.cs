using System;
using System.Collections.Generic;

namespace AfricaSim;

public sealed partial class Campaign
{
    private readonly record struct RouteEdge(int LinkId, int Next, bool Reverse);
    private readonly List<List<RouteEdge>> _adj = new();
    private readonly PriorityQueue<int, double> _queue = new();
    private int[] _origin = Array.Empty<int>(), _back = Array.Empty<int>(), _path = Array.Empty<int>();
    private double[] _bid = Array.Empty<double>(), _surplus = Array.Empty<double>(), _need = Array.Empty<double>();
    private int _monthDays;
    private readonly HashSet<int> _dispatched = new();

    private void PlanMonth()
    {
        int now = DayIndex;
        Traffic.RemoveAll(s => s.Paid);
        Orders.RemoveAll(o => o.Arrival <= now);
        _monthDays = DateTime.DaysInMonth(Date.Year, Date.Month);
        WorldTrade = AfricanTrade = Delivered = TimingTotal = Timely = 0;
        OnTime = 1;
        Events();
        HoldAtClosedBorders(now);
        _dispatched.Clear();
        OpenMarkets();
        if (_bid.Length != Cities.Count)
        {
            _bid = new double[Cities.Count];
            _origin = new int[Cities.Count];
            _back = new int[Cities.Count];
            _surplus = new double[Cities.Count];
            _need = new double[Cities.Count];
            _path = new int[Cities.Count];
            while (_adj.Count < Cities.Count) _adj.Add(new());
        }
        foreach (var a in _adj) a.Clear();
        foreach (Link l in Links)
        {
            Prepare(l);
            if (l.Capacity <= 0) continue;
            _adj[l.EndA].Add(new RouteEdge(l.Id, l.EndB, false));
            _adj[l.EndB].Add(new RouteEdge(l.Id, l.EndA, true));
        }
        int offset = FiscalMonths * 7 % Goods.Length;
        for (int k = 0; k < Goods.Length; k++) Trade((k + offset) % Goods.Length, now);
        foreach (Link l in Links)
        {
            if (l.Capacity > 0 && l.Tonnes == 0) l.Status = "No cargo bids";
            if (l.Capacity > 0 && Math.Max(l.ReservedA, l.ReservedB) >= .995 * l.Capacity) l.Status = "Capacity reached";
            l.Wear = 1 + 1.3 * l.Load;
            if (l.Owned && l.Active && l.Capacity > 0 && Random() < .035 * (1 - l.Condition * .01))
            {
                double bill = UnitPrice(l) * (Insured ? .01 : .07);
                l.Fixed += bill; l.Costs += bill;
                Report("Breakdown", $"Emergency repairs cost ${bill:N0} on {l.A} to {l.B}. Repair the fleet to reduce future risk.");
            }
        }
        PlanSignals();
        RebuildCalendar();
        Preview();
    }

    // A suspended border holds all not-yet-departed legs of a consignment.
    // Cargo that has already cleared the border can continue its journey.
    private void HoldAtClosedBorders(int now)
    {
        foreach (Incident e in Incidents)
        {
            if (e.Kind is not ("Closure" or "Embargo")) continue;
            int reopens = now + (e.Until - Date).Days;
            Dictionary<int, int> delayed = new();
            foreach (var s in Traffic)
            {
                if (s.Start < now) continue;
                if (!delayed.TryGetValue(s.Booking, out int days))
                {
                    if (s.Start >= reopens) continue;
                    var l = Links[s.LinkId];
                    var a = Cities[l.EndA]; var b = Cities[l.EndB];
                    if (a.Country == b.Country || e.Country != a.Country && e.Country != b.Country) continue;
                    if (e.Kind == "Closure" && l.Mode is not ("Road" or "Rail")) continue;
                    if (e.Kind == "Embargo" && s.Good is not ("Oil" or "Gas" or "Fuel")) continue;
                    delayed[s.Booking] = days = reopens - s.Start;
                    if (l.Owned) Report("Freight held at border", $"{s.Good} awaits clearance on {s.From} to {s.To} until {e.Until:MMM yyyy}.");
                }
                s.Start += days;
                s.Late = true;
            }
            if (delayed.Count == 0) continue;
            foreach (var o in Orders)
                if (delayed.TryGetValue(o.Booking, out int days)) o.Arrival += days;
        }
    }

    private void Prepare(Link l)
    {
        City a = Cities[l.EndA], b = Cities[l.EndB];
        bool international = a.Country != b.Country;
        bool accord = l.Owned && (Pacts.ContainsKey(a.Country) || Pacts.ContainsKey(b.Country));
        l.Freight = "";
        l.Delay = 0;
        l.WaitHours = 0;
        l.BlockedFuel = false;
        l.ReservedA = l.ReservedB = l.Tonnes = l.Co2 = l.PeakCargo = l.Revenue = l.Costs = l.Capacity = l.Fixed = 0;
        if (l.PendingVia != null) { l.Status = "Realigning"; return; }
        if (l.ReadyDays > 0 && l.PendingLevel == 0) { l.Status = "Building"; return; }
        l.MaxDepartures = Frequency(l);
        l.Departures = Math.Clamp(l.Departures, 1, l.MaxDepartures);
        var (volume, kmCost, handling, speed, overhead, co2) = l.Mode switch
        {
            "Rail" => (1050, .043, 5, l.Electrified ? 850 : 660, 3500, l.Electrified ? .007 : .021),
            "Pipe" => (1150, .016, 4, 475, 2550, .009),
            "Sea" => (19200, .0072, 24, 670, 14500, .012),
            "Air" => (64, .52, 102, 7500, 9500, .68),
            _ => (30, .099, 7, 466, 1700, .085)
        };
        double infrastructure = 1 + (l.Level - 1) * .36;
        l.Fixed = (overhead * l.Units + 9 * l.Km + 155 * l.Departures) * (1 + (l.Level - 1) * .12) * (l.AutoMaintain ? 1.17 : 1);
        if (l.Mode == "Rail") l.Fixed += 95 * l.BlockCount * (l.SignalLevel - 1);
        if (l.Mode is "Road" or "Pipe") l.Fixed -= 128 * l.Departures;
        if (!l.Active || l.Condition <= 0)
        {
            l.Status = l.Active ? "Needs repairs" : "Suspended";
            l.Fixed *= .09;
            l.Costs = l.Fixed;
            return;
        }
        l.Status = l.PendingLevel == 0 ? "Operating" : "Upgrading";
        l.Costs = l.Fixed;
        if (l.HeldBlocks.Count != 0) { l.Status = "Signal hold"; return; }
        double delay = international ? (accord ? .24 : 1.15) : 0;
        double risk = 0, access = 1;
        foreach (Incident e in Incidents)
        {
            if (e.Kind == "Suez")
            {
                if (l.Mode == "Sea" && Math.Max(a.Lat,b.Lat) > 24 && Math.Min(a.Lat,b.Lat) < 19 && Math.Max(a.Lon,b.Lon) > 31)
                {
                    delay += 7; risk += .4; access *= 1 - e.Severity;
                    l.Status = "Sea diversion";
                }
                continue;
            }
            if (e.Country != "Global" && e.Country != a.Country && e.Country != b.Country) continue;
            switch (e.Kind)
            {
                case "Health": delay += international ? (accord ? 1.1 : 2) : .6; access *= l.Mode == "Air" ? .48 : .82; risk += .18; break;
                case "Closure" when international && l.Mode is "Rail" or "Road":
                    l.Status = "Border closed"; l.Delay = (e.Until - Date).Days; return;
                case "Flood" when l.Mode is "Road" or "Rail": delay += 3; access *= .49; risk += .44; l.Status = "Flood delays"; break;
                case "Customs" when international:
                    delay += accord ? .45 : 3.5; risk += accord ? .07 : .29; l.Status = "Inspections"; break;
                case "Strike" when l.Mode == "Sea": delay += 5; access *= .38; risk += .58; l.Status = "Port strike"; break;
                case "Accord" when international: delay *= .3; access *= 1.08; break;
                case "Embargo" when international: l.BlockedFuel = true; l.Status = "Fuel embargo"; break;
            }
        }
        if (l.Mode == "Pipe" && l.BlockedFuel) { l.Delay = 30; return; }
        // Expansions increase both berthing/handling speed and the payload
        // that can be cleared for each scheduled departure.
        double terminals = 1 + .08 * a.FacilityLevel("Warehouse") + .08 * b.FacilityLevel("Warehouse");
        if (l.Mode == "Rail") terminals += .08 * a.FacilityLevel("Station") + .08 * b.FacilityLevel("Station");
        if (l.Mode == "Sea") terminals += .15 * (a.PortUpgrades + b.PortUpgrades);
        if (l.Mode == "Air") terminals += .12 * (a.AirportUpgrades + b.AirportUpgrades);
        l.Capacity = volume * l.Departures * infrastructure * terminals * access * (.32 + .0068 * l.Condition);
        if (l.Mode == "Rail") l.Capacity *= 1 + .08 * (l.SignalLevel - 1);
        if (l.Mode == "Pipe") l.Capacity *= l.Units * .5;
        double baseFare = (handling + kmCost * l.Km);
        l.Fare = baseFare * l.Rate;
        l.Delay = delay;
        l.TravelDays = Math.Max(1, l.Km / (speed * Math.Sqrt(infrastructure) * (1 + .06 * (l.SignalLevel - 1))) + delay +
            (l.Mode == "Sea" ? 1.9 : .32) / terminals);
        double oil = l.Electrified || l.Mode == "Pipe" ? .87 : .55 + .45 * OilIndex;
        l.Variable = baseFare * (l.Electrified ? .33 : .46) * oil / Math.Pow(infrastructure,.28) *
            (1 + risk * (Insured && l.Owned ? .26 : 1)) * (Difficulty == "Hard" ? 1.12 : Difficulty == "Relaxed" ? .87 : 1);
        l.Carbon = l.Km * co2 / 1000;
    }

    private static double Space(Link l, bool reverse) => l.Capacity - (reverse ? l.ReservedB : l.ReservedA);
    private static int Prev(Link l, int dest) => l.EndA == dest ? l.EndB : l.EndA;

    private static int TransferDays(City site, string incoming, string outgoing)
    {
        // A modern seaport with a bonded warehouse can cross-dock a
        // consignment to/from inland transport on the day of arrival.
        if (site.PortUpgrades >= 2 && site.WarehouseUpgrades >= 1 &&
            (incoming == "Sea" || outgoing == "Sea")) return 0;
        return 1;
    }

    private void Trade(int k, int now)
    {
        Product p = Goods[k];
        int n = Cities.Count;
        double threshold = k == 11 ? .001 : .5;
        int buyers = 0, sellers = 0;
        for (int i = 0; i < n; i++)
        {
            City c = Cities[i]; Market m = c.Markets[k];
            double target = (m.Demand - m.Processed) * (c.Warehouse ? 1.6 : 1.31);
            _surplus[i] = m.Production > 0 || m.Supply > 0 ? Math.Max(0, m.Stock - target) : 0;
            _need[i] = Math.Max(0, target - m.Stock - m.Incoming);
            if (_need[i] > threshold) buyers++;
            if (_surplus[i] > threshold) sellers++;
        }
        if (buyers == 0 || sellers == 0) return;
        double time = Math.Min(450, p.Price * (p.Air ? .029 : p.Farm ? .0065 : .0017));

        // A multi-source price wave computes cheapest available offers.
        // Re-run after saturation to admit the next supplier or transport mode.
        for (int pass = 0; pass < 3; pass++)
        {
            _queue.Clear();
            Array.Fill(_bid, double.PositiveInfinity);
            Array.Fill(_back, -1);
            Array.Fill(_origin, -1);
            for (int i = 0; i < n; i++) if (_surplus[i] >= threshold)
            {
                double price = Cities[i].Markets[k].Price;
                _bid[i] = price;
                _origin[i] = i;
                _queue.Enqueue(i, price);
            }
            while (_queue.TryDequeue(out int i, out double bid))
            {
                if (bid > _bid[i]) continue;
                foreach (var arc in _adj[i])
                {
                    Link l = Links[arc.LinkId];
                    if (Space(l, arc.Reverse) < threshold || l.Mode == "Pipe" && !p.Pipe ||
                        l.BlockedFuel && p.Pipe || l.Mode == "Air" && !p.Air ||
                        _surplus[arc.Next] >= threshold) continue;
                    double cost = bid + l.Fare + time * (l.TravelDays + 12.0 / l.Departures) + l.Delay * 3;
                    if (_back[i] >= 0)
                    {
                        Link incoming = Links[_back[i]];
                        if (incoming.Mode != l.Mode || incoming.Gauge != l.Gauge)
                        {
                            City hub = Cities[i];
                            double transferCost = hub.Warehouse ? 4 - .5 * hub.WarehouseUpgrades : 11;
                            cost += transferCost + time * TransferDays(hub, incoming.Mode, l.Mode);
                        }
                    }
                    if (cost >= _bid[arc.Next]) continue;
                    _origin[arc.Next] = _origin[i];
                    _bid[arc.Next] = cost;
                    _back[arc.Next] = arc.LinkId;
                    _queue.Enqueue(arc.Next, cost);
                }
            }
            int served = 0;
            for (int j = 0; j < n; j++)
            {
                int b = (j + FiscalMonths * 47 + k * 19) % n;
                int a = _origin[b];
                if (_need[b] < threshold || a < 0 || a == b || _surplus[a] < threshold) continue;
                City source = Cities[a], dest = Cities[b];
                Market from = source.Markets[k], to = dest.Markets[k];
                double delivered = _bid[b] + Duty(source,dest,k) * from.Price;
                double ceiling = to.Price * (1.63 + .35 * dest.Prosperity) / dest.Exchange;
                if (delivered > ceiling) continue;
                double amount = Math.Min(_need[b], _surplus[a]);
                int length = 0, city = b;
                while (city != a && length < n)
                {
                    var link = Links[_back[city]];
                    _path[length++] = link.Id;
                    amount = Math.Min(amount, Space(link, city == link.EndA));
                    city = Prev(link, city);
                }
                if (amount < threshold || city != a) continue;
                served++;
                _need[b] -= amount; _surplus[a] -= amount;
                from.Stock = Math.Max(0, from.Stock - amount);
                from.Sent += amount; to.Incoming += amount;
                from.Destination = dest.Name; to.Source = source.Name;
                to.Price = .95 * to.Price + .05 * delivered;
                if (source.Country != dest.Country)
                {
                    WorldTrade += amount;
                    if (!source.Overseas && !dest.Overseas) AfricanTrade += amount;
                }
                int at = now, booking = NextId;
                string transport = "", gauge = "";
                for (int step = length - 1; step >= 0; step--)
                {
                    Link l = Links[_path[step]];
                    int next = Prev(l, city);
                    if (city == a && !_dispatched.Add(l.Id))
                        at += (int)(Random() * Math.Max(1, _monthDays - 1));
                    if (step < length - 1 && (l.Mode != transport || l.Gauge != gauge))
                        at += TransferDays(Cities[city], transport, l.Mode);
                    bool reverse = l.EndB == city;
                    if (reverse) l.ReservedB += amount; else l.ReservedA += amount;
                    int travel = Math.Max(1, (int)Math.Ceiling(l.TravelDays));
                    var job = new Shipment { Id = NextId++, Booking = booking, LinkId = l.Id, From = Cities[city].Name, To = Cities[next].Name,
                        Origin = source.Name, Destination = dest.Name, Good = p.Name, Tonnes = amount,
                        Days = travel, Duration = travel, Start = at, Revenue = l.Fare * amount,
                        Costs = l.Variable * amount, Emissions = amount * l.Carbon, Late = l.Delay > 2 };
                    Traffic.Add(job);
                    l.Tonnes += amount; l.Costs += job.Costs; l.Revenue += job.Revenue; l.Co2 += job.Emissions;
                    Cities[city].Activity += amount; Cities[next].Activity += amount;
                    if (amount > l.PeakCargo) { l.Freight = p.Name; l.PeakCargo = amount; }
                    transport = l.Mode; gauge = l.Gauge;
                    at += travel;
                    city = next;
                }
                Orders.Add(new Consignment { Buyer = b, Good = k, Booking = booking, Arrival = at, Tonnes = amount });
            }
            if (served == 0) break;
        }
    }
}
