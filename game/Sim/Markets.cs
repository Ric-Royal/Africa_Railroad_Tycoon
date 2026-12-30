using System;
using System.Linq;

namespace AfricaSim;

public sealed partial class Campaign
{
    // Scenario coefficients in constant USD: price per tonne, monthly traded
    // tonnes per million residents and specialization of producing districts.
    private readonly record struct Product(string Name, double Price, double Use, double Scale, bool Farm = false, bool Air = false, bool Pipe = false);
    private static readonly Product[] Goods =
    {
        new("Grain",245,2860,5.4,true), new("Food",575,3600,2.7,true),
        new("Fertilizer",330,670,31), new("Oil",366,1470,16,false,false,true),
        new("Fuel",526,2800,9,false,false,true), new("Gas",314,1270,19,false,false,true),
        new("Steel",665,1270,19), new("Cement",127,1880,8.4),
        new("Iron",135,735,30), new("Coal",105,600,34),
        new("Copper",6170,144,41), new("Gold",52000000,.38,30,false,true),
        new("Timber",307,520,15), new("Cotton",1410,192,23,true),
        new("Textiles",3020,365,9), new("Machinery",6350,450,18),
        new("Vehicles",11000,240,27), new("Electronics",26800,108,39,false,true),
        new("Chemicals",1410,510,12), new("Fish",1850,552,6,true,true),
        new("Fruit",965,880,10,true,true), new("Cocoa",2400,95,27,true),
        new("Coffee",1800,133,18,true), new("Tea",2450,95,23,true)
    };

    private static double Size(long population) => Math.Clamp(Math.Pow(population / 1e6, .67), .13, 20);
    private void InitializeMarkets(City c)
    {
        foreach (var p in Goods)
        {
            bool producer = c.Goods.Contains(p.Name);
            double use = p.Use * (.75 + Random() * .5);
            if (c.Overseas && (p.Name is "Coffee" or "Cocoa" or "Copper" or "Tea" or "Gold")) use *= 3;
            double price = p.Price * (.9 + .2 * Random()) * (producer ? .90 : 1.17);
            c.Markets.Add(new Market { Good = p.Name, Reference = price, Price = price, Use = use,
                Production = producer ? p.Scale * p.Use * (.74 + .56 * Random()) : 0,
                Stock = .82 * use * Size(c.Population) });
        }
    }

    private static (int input, int output, double yield) Recipe(City c)
    {
        if (c.Goods.Contains("Oil")) return (3, 4, .87);
        if (c.Goods.Contains("Cotton")) return (13,14,.9);
        if (c.Goods.Contains("Iron")) return (8,6,.63);
        if (c.Goods.Contains("Steel")) return (6,15,.70);
        if (c.Goods.Contains("Copper")) return (10,17,.55);
        if (c.Goods.Contains("Gas")) return (5,2,.75);
        if (c.Goods.Contains("Fruit")) return (20,1,.72);
        if (c.Goods.Contains("Fish")) return (19,1,.81);
        if (c.Goods.Contains("Cocoa")) return (21,1,.89);
        return (0,1,.8);
    }

    private static void OpenFactory(City c)
    {
        c.Factory = true;
        var recipe = Recipe(c);
        string product = Goods[recipe.output].Name;
        if (!c.Goods.Contains(product)) c.Goods.Add(product);
    }

    private static double Transition(int year) => Math.Clamp((year - 2020) / 130.0, 0, 1);
    private void OpenMarkets()
    {
        int year = Date.Year;
        double change = Transition(year);
        foreach (City c in Cities)
        {
            double size = Size(c.Population);
            // Production cycles reverse with the hemisphere. Monthly shocks
            // persist for their stated duration, ending before the next auction.
            double season = Math.Cos((Date.Month - (c.Lat >= 0 ? 9 : 3)) * Math.PI / 6);
            c.Activity = 0;
            double power = .9 + .1 * c.Satisfaction;
            for (int k = 0; k < Goods.Length; k++)
            {
                Product p = Goods[k];
                Market m = c.Markets[k];
                m.Source = m.Destination = "";
                m.Sent = m.Received = 0;
                double technology = k switch
                {
                    3 or 4 or 9 => 1 - .72 * change,
                    5 => 1 - .28 * change,
                    10 or 17 => 1 + .68 * change,
                    _ => 1
                };
                double elasticity = k is 0 or 1 or 4 ? .23 : .58;
                double purchasing = Math.Pow(Math.Max(.2, m.Reference / m.Price), elasticity);
                m.Demand = size * m.Use * technology * purchasing * Math.Pow(c.Prosperity, elasticity);
                if (k is 3 or 5 or 8 or 9 or 10 or 13 && !c.Factory && !c.Overseas) m.Demand *= .48;
                double seasonality = p.Farm ? 1 + .36 * season : 1;
                double depletion = k is 3 or 8 or 9 or 10 or 11 ? 1 - .42 * change : 1;
                m.Supply = size * m.Production * seasonality * power * c.Efficiency *
                    (p.Farm ? c.Yield : 1) * depletion * Math.Clamp(Math.Sqrt(m.Price / m.Reference), .65, 1.4);
                m.Stock += m.Supply;
            }
            if (c.Factory)
            {
                var (input, output, yield) = Recipe(c);
                var raw = c.Markets[input];
                var product = c.Markets[output];
                double qty = size * Math.Max(300, raw.Use) * 1.25 * (1 + .35 * c.FactoryUpgrades);
                double processed = Math.Min(qty, Math.Max(0, raw.Stock - .65 * raw.Demand));
                raw.Stock -= processed;
                product.Stock += processed * yield;
                product.Supply += processed * yield;
                raw.Demand += qty;
                raw.Processed = processed;
            }
        }
    }

    private void Develop()
    {
        double change = Transition(Date.Year);
        foreach (City c in Cities)
        {
            double demand = 0, filled = 0;
            for (int k = 0; k < Goods.Length; k++)
            {
                Market m = c.Markets[k];
                double use = Math.Min(m.Stock, Math.Max(0, m.Demand - m.Processed));
                m.Stock -= use;
                m.Shortage = Math.Max(0, m.Demand - use - m.Processed);
                double weight = k is 0 or 1 or 4 ? 2.5 : 1;
                filled += weight * (use + m.Processed);
                demand += weight * m.Demand;
                m.Processed = 0;
                double balance = (m.Stock + m.Incoming) / Math.Max(.001, m.Demand);
                double scarcity = Math.Clamp(m.Shortage / Math.Max(.001, m.Demand), 0, 1);
                double benchmark = m.Reference * c.Exchange * (Goods[k].Pipe ? OilIndex : 1);
                double target = benchmark * (1.19 + .68 * scarcity - Math.Min(.5, balance * .29));
                m.Price = Math.Clamp(m.Price * .77 + target * .23, m.Reference * .52, m.Reference * 2.75);
                // Spoilage, inventory attrition and storage limits.
                double loss = k is 19 or 20 ? .33 : Goods[k].Farm ? .065 : .005;
                double spoilage = c.Warehouse ? .28 / (1 + .5 * c.WarehouseUpgrades) : 1;
                m.Stock = Math.Min(m.Stock * (1 - loss * spoilage), (4 + c.WarehouseUpgrades) * (m.Demand + m.Supply));
            }
            c.Satisfaction = Math.Min(1, filled / Math.Max(.01, demand));
            double transport = Math.Min(.32, c.Activity / Math.Max(1,demand) * .28);
            double jobs = (c.Factory ? .18 : 0) + (c.Station ? .08 : 0) + (c.Warehouse ? .05 : 0);
            double targetIncome = .38 + .70 * c.Satisfaction + transport + jobs + .36 * change;
            c.Prosperity = Math.Clamp(c.Prosperity * .978 + .022 * targetIncome, .4, 2.8);
            c.Growth = Math.Clamp(.015 - .018 * change + (c.Prosperity - 1) * .021 + (c.Satisfaction - .78) * .064
                - .014 * Math.Log(Math.Max(.5, (double)c.Population / c.PopulationStart)) - c.Unrest * .03, -.035, .043);
            if (c.Created && c.Activity > 0) c.Growth += .013;
            c.Population = Math.Max(1000, (long)Math.Round(c.Population * (1 + c.Growth / 12)));
            if (Date.Month == 1)
            {
                c.Efficiency = Math.Clamp(c.Efficiency + .015 * (c.Prosperity - .95) + .015 * (Random() - .45), .6, 1.85);
                if (!c.Factory && c.Prosperity > 1.21 && c.Activity > 12000 && Random() < .028 &&
                    !Projects.Exists(p => p.City == c.Name && p.Type == "Factory"))
                {
                    OpenFactory(c);
                    if (c.Station) Report("Industry expands", $"A new private processor opened at {c.Name}, increasing local demand for {Goods[Recipe(c).input].Name.ToLowerInvariant()}.");
                }
            }
        }
        if (Date.Month == 1) Migration();
    }

    private void Migration()
    {
        // Households consider adjacent labour markets. Better living standards
        // attract migration, while housing pressure and borders restrain it.
        // Simultaneous moves conserve residents across the entire network.
        foreach (var c in Cities) c.NetMigration = 0;
        foreach (Link line in Links)
        {
            if (line.Mode is not ("Rail" or "Road") || !(line.Capacity > 0)) continue;
            City a = Cities[line.EndA], b = Cities[line.EndB];
            if (a.Overseas || b.Overseas) continue;
            double scoreA = a.Prosperity - .11 * Math.Log((double)a.Population / a.PopulationStart) - a.Unrest * .3;
            double scoreB = b.Prosperity - .11 * Math.Log((double)b.Population / b.PopulationStart) - b.Unrest * .3;
            double pull = Math.Clamp((scoreB-scoreA) * .009, -.003, .003) / (1 + line.Km / 520);
            if (a.Country != b.Country) pull *= .2;
            long move = (long)Math.Round(pull * Math.Min(a.Population, b.Population));
            move = Math.Clamp(move, -Math.Max(0, b.Population + b.NetMigration - 1000), Math.Max(0, a.Population + a.NetMigration - 1000));
            a.NetMigration -= move;
            b.NetMigration += move;
        }
        foreach (City c in Cities) c.Population += c.NetMigration;
    }
}
