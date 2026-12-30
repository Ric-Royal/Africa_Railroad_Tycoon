using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AfricaSim;

public sealed partial class Campaign
{
    private static readonly JsonSerializerOptions Serializer = new()
    {
        IncludeFields = true, IgnoreReadOnlyProperties = true, PropertyNameCaseInsensitive = true
    };
    private static readonly DateTime LastDay = new(2220, 1, 1);
    private static readonly string[] Firms = { "Crosswind", "Baobab Freight", "Meridian", "Atlantic Cargo", "Sahara Lines", "Pioneer" };
    private readonly Dictionary<int, List<Shipment>> _arrivals = new();
    private readonly Dictionary<int, List<Consignment>> _deliveries = new();

    public static Campaign New(string worldJson, string home = "Nairobi", int seed = 42,
        string company = "Continental Rail", string difficulty = "Standard", bool historicalAfCfta = true)
    {
        var game = JsonSerializer.Deserialize<Campaign>(worldJson, Serializer) ?? throw new InvalidDataException("Missing network");
        if (game.Cities.Count == 0) throw new InvalidDataException("Supply a map with cities.");
        game.Company = string.IsNullOrWhiteSpace(company) ? "Continental Rail" : company.Trim();
        game.Seed = seed;
        game.State = (uint)seed % 2147483646 + 1;
        game.HistoricalAfCfta = historicalAfCfta;
        game.Home = game.Cities.Any(c => c.Name == home && !c.Overseas) ? home : game.Cities.First(c => !c.Overseas).Name;
        game.Difficulty = difficulty;
        game.Cash = difficulty switch { "Relaxed" => 65000000, "Hard" => 15500000, "Sandbox" => 1000000000, _ => 32500000 };
        game.Reindex();
        foreach (City c in game.Cities)
        {
            c.Population = Math.Max(c.Population, 1000);
            c.PopulationStart = c.Population;
            c.PortAtStart = c.Port;
            c.Efficiency = .9 + .23 * game.Random();
            game.InitializeMarkets(c);
            if (c.Name == game.Home) c.Station = true;
        }
        for (int i = 0; i < game.Links.Count; i++)
        {
            Link l = game.Links[i];
            RouteArchive.Apply(l,i);
            game.InitializeLink(l, i);
            if (l.Mode == "Rail" && (l.A == "Naivasha" || l.B == "Naivasha"))
                l.ReadyDays = (new DateTime(2020, 5, 1) - game.Date).Days;
        }
        game.SetGoals();
        game.PlanMonth();
        var start = game.Cities[game._index[game.Home]];
        Link first = game.Links.Where(l => (l.A == start.Name || l.B == start.Name) && l.ReadyDays == 0)
            .OrderByDescending(l => l.Mode == "Rail" && l.Profit > 0).ThenByDescending(l => l.Profit).FirstOrDefault();
        if (first != null)
        {
            game.Assign(first);
            game.Preview();
            game.Report("First concession", $"Your first {first.Mode.ToLowerInvariant()} service connects {first.A} and {first.B}. Watch its cargo, adjust rates and build your next route.");
        }
        game.Report("Welcome to " + start.Name, $"Your base is open in {start.Country}. Revenue arrives on delivery. Freight is booked monthly. Construction, interest and running costs draw on your cash.");
        return game;
    }

    public string Save() => JsonSerializer.Serialize(this, Serializer);
    public static Campaign Load(string saveJson)
    {
        var game = JsonSerializer.Deserialize<Campaign>(saveJson, Serializer);
        if (game == null || game.Version != 1 || game.Cities.Count == 0)
            throw new InvalidDataException("Unsupported campaign file.");
        game.Reindex();
        for (int i = 0; i < game.Links.Count; i++)
        {
            Link l = game.Links[i];
            if (l.Id != i || l.EndA < 0 || l.EndA >= game.Cities.Count || l.EndB < 0 || l.EndB >= game.Cities.Count ||
                l.A != game.Cities[l.EndA].Name || l.B != game.Cities[l.EndB].Name)
                throw new InvalidDataException("A corridor is missing an endpoint.");
        }
        bool migratingPaths = game.Traffic.Exists(t => !t.Paid && t.Path == null && game.Links[t.LinkId].Mode == "Rail");
        game.PlanSignals();
        if (migratingPaths) game.Preview();
        game.RebuildCalendar();
        return game;
    }

    private void Reindex()
    {
        for (int i = 0; i < Cities.Count; i++) _index[Cities[i].Name] = i;
    }

    private double Random()
    {
        State = State * 48271L % 2147483647;
        return (double)State / 2147483647;
    }

    private void Report(string title, string text)
    {
        News.Insert(0, new NewsItem { Date = Date, Title = title, Text = text });
        if (News.Count > 80) News.RemoveRange(80, News.Count - 80);
    }

    private List<Shipment> CurrentTraffic()
    {
        int now = DayIndex;
        if (_trafficDay == now) return _moving;
        _trafficDay = now;
        _moving.Clear();
        foreach (var trains in _movingTrains.Values) trains.Clear();
        foreach (var s in Traffic)
        {
            if (now < s.Start || now >= s.Start + s.Duration) continue;
            if (s.Path == null) s.Progress = (now - s.Start) / s.Days;
            else
            {
                if (!_movingTrains.TryGetValue(s.LinkId, out var trains)) _movingTrains[s.LinkId] = trains = new();
                trains.Add(s);
                s.Progress = Location(s, now * MinutesInDay, out _, out _);
            }
            _moving.Add(s);
        }
        return _moving;
    }

    private void RebuildCalendar()
    {
        _arrivals.Clear();
        _deliveries.Clear();
        _trafficDay = -1;
        int now = DayIndex;
        foreach (Shipment s in Traffic)
        {
            int at = s.Start + s.Duration;
            if (at <= now) continue;
            if (!_arrivals.TryGetValue(at, out var list)) _arrivals[at] = list = new();
            list.Add(s);
        }
        foreach (Consignment o in Orders)
        {
            if (o.Arrival <= now) continue;
            if (!_deliveries.TryGetValue(o.Arrival, out var list)) _deliveries[o.Arrival] = list = new();
            list.Add(o);
        }
    }

    private void SettleDay()
    {
        int now = DayIndex;
        if (_arrivals.TryGetValue(now, out var arrivals))
        {
            foreach (Shipment s in arrivals)
            {
                Link l = Links[s.LinkId];
                if (l.Owned)
                {
                    if (ActiveContract != null) ContractLeg(s);
                    Cash += s.Revenue - s.Costs;
                    Fiscal.Revenue += s.Revenue;
                    Fiscal.Costs += s.Costs;
                    Fiscal.Tonnes += s.Tonnes;
                    Fiscal.Emissions += s.Emissions;
                    Delivered += s.Tonnes;
                    LifetimeTonnes += s.Tonnes;
                    TimingTotal += s.Tonnes;
                    if (!s.Late) Timely += s.Tonnes;
                    OnTime = Timely / TimingTotal;
                }
                s.Paid = true;
            }
        }
        if (_deliveries.TryGetValue(now, out var delivered))
        {
            foreach (var o in delivered)
            {
                var m = Cities[o.Buyer].Markets[o.Good];
                m.Stock += o.Tonnes;
                m.Received += o.Tonnes;
                m.Incoming = Math.Max(0, m.Incoming - o.Tonnes);
                if (ActiveContract != null) ContractDelivery(o);
            }
        }
        if (ActiveContract != null) ResolveContract();
    }

    public void Advance(int days)
    {
        for (int i = 0; i < days && !Ended; i++)
        {
            int count = DateTime.DaysInMonth(Date.Year, Date.Month);
            var fixedExpense = RunningCosts / count;
            Fiscal.Costs += fixedExpense;
            Cash -= fixedExpense;
            if (_hasStoppedTrains) ExtendHolds();
            Date = Date.AddDays(1);
            SettleDay();
            BuildDay();
            if (Date.Day == 1)
            {
                SettleMonth();
                if (Date >= LastDay)
                {
                    Ended = true;
                    Ending = $"Two centuries complete. {OwnedCount} concessions, {RailKm:N0} km of rail and {LifetimeTonnes:N0} tonnes carried. Your final equity is ${Equity:N0}.";
                    Report("The year 2220", Ending);
                    return;
                }
                PlanMonth();
            }
            if (Cash < 0 && Difficulty != "Sandbox")
            {
                if (++DaysInRed == 1) Report("Cash shortage", "Raise working capital or restore cash within 90 days to avoid administration.");
                if (DaysInRed >= 90)
                {
                    if (ActiveContract != null) ResolveContract(liquidation: true);
                    Ended = true;
                    Ending = "The company ran out of cash for 90 days. Your creditors have taken control.";
                    Report("Administration", Ending);
                }
            }
            else DaysInRed = 0;
        }
    }

    public double RunningCosts;
    private void Preview()
    {
        Interest = Debt * InterestRate / 12;
        Premium = Insured ? Math.Max(6500, Assets * .00065) : 0;
        PolicyCosts = Premium;
        RunningCosts = Interest + PolicyCosts;
        Revenue = Costs = Tonnes = RailKm = Emissions = 0;
        OwnedCount = ElectricCount = 0;
        foreach (Link l in Links)
        {
            if (!l.Owned) continue;
            OwnedCount++;
            if (l.Electrified) ElectricCount++;
            if (l.Mode == "Rail" && (l.ReadyDays == 0 || l.PendingLevel > 0 || l.PendingVia != null)) RailKm += l.Km;
            Revenue += l.Revenue;
            Costs += l.Costs;
            Tonnes += l.Tonnes;
            Emissions += l.Co2;
            RunningCosts += l.Fixed;
        }
        Costs += Interest + PolicyCosts;
    }

    private void SettleMonth()
    {
        FiscalMonths++;
        Fiscal.WorldTrade += WorldTrade;
        Fiscal.AfricanTrade += AfricanTrade;
        Fiscal.Profit = Fiscal.Revenue - Fiscal.Costs;
        Develop();
        CheckGoals();
        Fiscal.Cash = Cash;
        Fiscal.Debt = Debt;
        if (Date.Month == 1)
        {
            Annual year = Fiscal;
            History.Add(year);
            LifetimeEarnings += year.Profit;
            Report($"{year.Year} annual report", $"{year.Tonnes:N0} t transported. Revenue ${year.Revenue:N0}. Operating result ${year.Profit:N0}. Cash ${Cash:N0}.");
            Fiscal = new Annual { Year = Date.Year };
        }
        foreach (Link l in Links)
        {
            if (l.Owned && l.Active && (l.PendingLevel > 0 || l.ReadyDays == 0))
            {
                l.Condition = Math.Max(0, l.Condition - l.Wear);
                if (l.AutoMaintain) l.Condition = Math.Min(100, l.Condition + 2.35);
                if (l.Condition <= 20 && !l.AutoMaintain && l.Condition + l.Wear > 20)
                    Report("Equipment warning", $"{l.A} to {l.B} is below 20% condition. Arrange maintenance to avert a shutdown.");
            }
            if (l.Owned || !l.Active || l.ReadyDays > 0) continue;
            // Profitable carriers reinvest a share of operating margins.
            // A poor year cuts departures while preserving basic access.
            l.Reserves = Math.Clamp(l.Reserves + l.Profit * .42, 0, 60000000);
            if (l.Load > .62 || l.Capacity > 0 && Math.Max(l.ReservedA, l.ReservedB) > .94 * l.Capacity)
            {
                if (++l.Rounds >= 8)
                {
                    l.Rounds = 0;
                    int target = (int)Math.Ceiling(l.Departures * 1.2);
                    if (target > l.MaxDepartures && l.Reserves >= UnitPrice(l))
                    {
                        if ((l.Mode == "Pipe" || Frequency(l,1) > l.MaxDepartures) && l.Units < 60)
                        {
                            l.Units++;
                            l.Reserves -= UnitPrice(l);
                        }
                        else if (l.Level < 5 && l.Reserves >= 2 * UnitPrice(l))
                        {
                            l.Level++;
                            l.Reserves -= UnitPrice(l) * 2;
                        }
                    }
                    l.Departures = Math.Min(target, Frequency(l));
                }
            }
            else l.Rounds = Math.Max(0, l.Rounds - 1);
            if (Date.Month == 1)
            {
                if (l.Load < .15 && l.Profit < 0) l.Departures = Math.Max(1, (int)(l.Departures * .9));
                double response = l.Load < .25 ? -.05 : l.Load > .58 ? .045 : 0;
                l.Rate = Math.Clamp(l.Rate * (1 + response + .05 * (Random() - .5)), .74, 1.35);
                double conversion = 900000 + 6900 * l.Km;
                if (Date.Year > 2025 && l.Mode == "Rail" && !l.Electrified && l.Reserves >= conversion && Random() < .18)
                {
                    l.Electrified = true;
                    l.Equipment = "Electric freight set";
                    l.Reserves -= conversion;
                }
            }
        }
    }
}
