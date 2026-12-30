using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace AfricaSim;

public sealed class Contract
{
    public int Id, LinkId;
    public string Customer = "", Good = "", From = "", To = "";
    public double Tonnes, Delivered, Reward, Deposit, Fine;
    public DateTime Deadline;
    public double Progress => Tonnes > 0 ? Math.Min(1, Delivered / Tonnes) : 0;

    // A transfer at a player's terminal earns the normal haulage fee. The
    // performance bonus waits for the same consignment to reach its buyer.
    public HashSet<int> AwaitingBuyer = new();
}

public sealed partial class Campaign
{
    public Contract ActiveContract;
    public int ContractsWon, ContractsLost;
    private readonly List<Contract> _offers = new();
    private DateTime _offerDate;
    private int _offerCount;

    [JsonIgnore]
    public List<Contract> Offers
    {
        get
        {
            if (Ended || ActiveContract != null || Date.AddDays(90) > LastDay)
            {
                _offers.Clear();
                return _offers;
            }
            int services = Links.Count(l => l.Owned && l.Active && l.Capacity > 0);
            if (_offerDate == Date && _offerCount == services && _offers.All(o => Links[o.LinkId].Active))
                return _offers;
            _offerDate = Date;
            _offerCount = services;
            _offers.Clear();

            // Quote existing unsatisfied orders only. Opening this view must
            // never draw a random number or reserve stock or vehicle capacity.
            int cutoff = DayIndex + 90;
            var eligible = Traffic.Where(s => !s.Paid && Links[s.LinkId].Owned && Links[s.LinkId].Active &&
                    Links[s.LinkId].Capacity > 0 && s.Start + s.Duration <= cutoff)
                .GroupBy(s => (s.LinkId, s.From, s.To, s.Good, s.Destination))
                .Select(g => new { g.Key, Id = g.First().Id, Qty = g.Sum(s => s.Tonnes), Fee = g.Sum(s => s.Revenue) })
                .Where(g => g.Qty >= 1)
                .OrderByDescending(g => g.Key.Destination == g.Key.To).ThenByDescending(g => g.Fee).ThenBy(g => g.Id).Take(8);
            foreach (var offer in eligible)
            {
                int tier = _offers.Count % 3;
                // Entry jobs can use confirmed freight. Higher tiers require
                // additional orders from the same customer and risk a deposit.
                double target = Math.Max(1, Math.Floor(offer.Qty * (.94 + .41 * tier)));
                double reward = Math.Round(Math.Clamp(offer.Fee * (.13 + .16 * tier), 1000, 500000) / 100) * 100;
                _offers.Add(new Contract
                {
                    Id = offer.Id, LinkId = offer.Key.LinkId, Customer = offer.Key.Destination,
                    Good = offer.Key.Good, From = offer.Key.From, To = offer.Key.To,
                    Tonnes = target, Reward = reward, Deposit = Math.Round(reward * tier * .12),
                    Fine = Math.Round(reward * .33), Deadline = Date.AddDays(90)
                });
            }
            return _offers;
        }
    }

    public Quote AcceptContract(int offerId, bool commit = false)
    {
        if (ActiveContract != null) return No("Finish your current contract first.");
        var c = Offers.FirstOrDefault(j => j.Id == offerId);
        if (c == null) return No("This tender is no longer available.");
        string terms = $"{c.Tonnes:N0} t of {c.Good} to {c.Customer} via {c.From} → {c.To} by {c.Deadline:dd MMM yyyy}. " +
            $"Earn ${c.Reward:N0} plus your deposit back. Failure costs the deposit and a ${c.Fine:N0} fine.";
        Quote q = Offer(c.Deposit, terms, 90, offerId);
        if (!q.Ok || !commit) return q;
        Cash -= c.Deposit;
        ActiveContract = c;
        _offerDate = default;
        Report("Freight contract signed", terms);
        return q;
    }

    private void ContractLeg(Shipment s)
    {
        var c = ActiveContract;
        if (s.LinkId == c.LinkId && s.From == c.From && s.To == c.To &&
            s.Destination == c.Customer && s.Good == c.Good)
            c.AwaitingBuyer.Add(s.Booking);
    }

    private void ContractDelivery(Consignment order)
    {
        var c = ActiveContract;
        if (Cities[order.Buyer].Name == c.Customer && Goods[order.Good].Name == c.Good &&
            c.AwaitingBuyer.Remove(order.Booking))
            c.Delivered += order.Tonnes;
    }

    private void ResolveContract(bool liquidation = false)
    {
        var c = ActiveContract;
        if (c.Delivered >= c.Tonnes)
        {
            ContractsWon++;
            Cash += c.Deposit + c.Reward;
            Fiscal.Revenue += c.Reward;
            Report("Freight contract fulfilled", $"{c.Customer} received {c.Delivered:N0} t of {c.Good}. You earned ${c.Reward:N0} and recovered ${c.Deposit:N0} in escrow.");
        }
        else if (Date >= c.Deadline || liquidation)
        {
            ContractsLost++;
            Cash -= c.Fine;
            Fiscal.Costs += c.Fine + c.Deposit;
            Report("Freight contract missed", $"{c.Customer} received {c.Delivered:N0} of {c.Tonnes:N0} t of {c.Good}. You lost ${c.Deposit:N0} in escrow and paid a ${c.Fine:N0} fine.");
        }
        else return;
        ActiveContract = null;
        _offerDate = default;
    }
}
