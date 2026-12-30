using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace AfricaSim;

public sealed class City
{
    public string Name = "", Country = "";
    public double Lon, Lat;
    public long Population, PopulationStart;
    public List<string> Goods = new();
    public bool Port, Airport, Rail, Station, Warehouse, Factory;
    public double Prosperity = 1, Satisfaction = 1, Growth, Exchange = 1;
    public List<Market> Markets = new();
    public bool Overseas => Country.StartsWith("World", StringComparison.Ordinal);
    public bool Created, PortAtStart, AddedStation, AddedAirport;
    public double Activity, Yield = 1, Unrest, Efficiency = 1;
    public long NetMigration;

    // Existing saves only stored the open/closed flags. A facility with an
    // open flag and no completed expansions is always level one.
    public const int MaxFacilityLevel = 5;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int PortUpgrades, StationUpgrades, AirportUpgrades, WarehouseUpgrades, FactoryUpgrades;
    public int FacilityLevel(string type) => type switch
    {
        "Station" when Station => 1 + StationUpgrades,
        "Port" when Port => 1 + PortUpgrades,
        "Airport" when Airport => 1 + AirportUpgrades,
        "Warehouse" when Warehouse => 1 + WarehouseUpgrades,
        "Factory" when Factory => 1 + FactoryUpgrades,
        _ => 0
    };
}

public sealed class Market
{
    public string Good = "", Source = "", Destination = "";
    public double Price, Supply, Demand, Stock, Incoming, Received, Sent, Shortage, Reference;
    public double Production, Use, Processed;
}

public sealed class Link
{
    public int Id;
    public string A = "", B = "", Mode = "Road", Status = "", Freight = "", Rival = "", Equipment = "";
    public List<double[]> Via = new();
    public bool Owned, Active = true, AutoMaintain = true;
    public int Level = 1, ReadyDays, Units, Departures, MaxDepartures;
    public double Km, Rate = 1, Tonnes, Revenue, Costs, Capacity, Condition = 100, Fare;
    public double Profit => Revenue - Costs;
    public double Load => Capacity > 0 ? Math.Min(1, Tonnes / (2 * Capacity)) : 0;
    public double CostBasis, Co2, TravelDays, Delay, Wear, PeakCargo, Fixed;
    public int EndA, EndB, PendingLevel;
    public string Gauge = "";
    public bool HistoricalRoute;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<double[]> LayoutControls;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<double[]> PendingVia, OriginalVia;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int Realignments;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public double OriginalTransferKm;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool OriginalHistoricalRoute, OriginalTracedRoute;
    public double TransferKm;
    public bool PlayerBuilt, TracedRoute;
    public double ReservedA, ReservedB;
    public bool Electrified;
    public bool BlockedFuel;
    public double Variable, Carbon;
    public int Rounds;
    public double Reserves;
    public int SignalLevel = 1;
    public int BlockCount => Mode == "Rail" ? Math.Clamp((int)Math.Ceiling(Km / 55), 3, 16) : 0;
    public double WaitHours;
    public List<int> HeldBlocks = new();
}

public sealed class Shipment
{
    public int Id, LinkId, Booking;
    public string From = "", To = "", Good = "", Origin = "", Destination = "";
    [JsonIgnore] public double Progress;
    public double Tonnes, Days;
    public int Start, Duration;
    public double Revenue, Costs, Emissions;
    public bool Paid, Late;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public RailPath Path;
}

public sealed class Consignment
{
    public int Buyer, Good, Arrival, Booking;
    public double Tonnes;
}

public sealed class Annual
{
    public int Year;
    public double Cash, Debt, Revenue, Costs, Tonnes, Profit, Emissions, AfricanTrade, WorldTrade;
}

public sealed class NewsItem
{
    public DateTime Date;
    public string Title = "", Text = "";
}

public sealed class Incident
{
    public string Title = "", Text = "", Country = "", Kind = "";
    public DateTime Until;
    public double Severity;
}

public sealed class Goal
{
    public string Title = "", Text = "";
    public double Progress, Reward;
    public bool Done;
}

public sealed class Project
{
    public string City = "", Type = "";
    public int Days, TargetLevel = 1;
}

public sealed class Quote
{
    public bool Ok;
    public string Message = "";
    public double Cost;
    public int Days, Id = -1;
    public double Km;
}

public sealed partial class Campaign
{
    public DateTime Date = new(2020, 1, 1);
    public int Seed;
    public string Home = "", Company = "", Difficulty = "Standard", Ending = "";
    public bool Ended, AfCfta, Insured;
    public List<City> Cities = new();
    public List<Link> Links = new();
    public List<Goal> Goals = new();
    public List<NewsItem> News = new();
    public List<Incident> Incidents = new();
    public List<Annual> History = new();
    public Dictionary<string, DateTime> Pacts = new();
    public List<Project> Projects = new();
    public double Cash, Debt, Revenue, Costs, Tonnes, Interest, Premium, PolicyCosts;
    public double RailKm, Delivered, Emissions, OnTime = 1, WorldTrade, AfricanTrade;
    public int OwnedCount;
    public double Equity => Cash - Debt + Assets;
    public double Profit => Revenue - Costs;
    public double InterestRate => Math.Clamp(0.065 + Math.Sin((Date.Year - 2020) * .6) * .018 +
        (Difficulty == "Hard" ? .03 : Difficulty == "Relaxed" ? -.02 : 0) +
        Math.Max(0,OilIndex - 1) * .03 + Debt / Math.Max(1, CreditLimit) * .015, .02, .17);
    public double CreditLimit => Math.Round((25000000 + Assets * .55) / 1000) * 1000;
    public bool GreenFleet => ElectricCount > 0;
    [JsonIgnore] public List<Shipment> Shipments => CurrentTraffic();
    public List<Market> MarketAt(string city) => _index.TryGetValue(city, out int id) ? Cities[id].Markets : new();

    public int Version = 1, NextId = 1, ElectricCount, FiscalMonths, DaysInRed, CountAdded;
    public double Assets, LifetimeTonnes, LifetimeEarnings, Timely, TimingTotal;
    public long State;
    public List<Consignment> Orders = new();
    public List<Shipment> Traffic = new();
    public Annual Fiscal = new() { Year = 2020 };
    public int DayIndex => (Date - new DateTime(2020, 1, 1)).Days;
    public bool HistoricalAfCfta = true;
    public double OilIndex = 1;
    private Dictionary<string, int> _index = new();
    private List<Shipment> _moving = new();
    private int _trafficDay = -1;
}
