# Africa by Rail

## How a shipment wins a place on your train

*Freight and market rules · 2020–2220 · Optional Kenyan tutorial in June 2020*

You run a railway in a single-player game that moves in real time and lets you pause. Start in any African country. You can build or lease terminals, lay track, improve existing roads, construct new links and operate or contract trucks, pipelines, ships and aircraft. Producers decide what to sell. Buyers decide which shipments are worth paying for. Your job is to make a route attractive to both sides while earning enough to run the next train.

The [production plan](Production.md) sets the scope for the complete game. The original illustrated brief shows one optional corridor. See the [transport map](Transport-data.md) for the historical network and [development rules](Development.md) for changes over two centuries.

## The world in 2020

The full campaign opens in January 2020. The tutorial skips to June so the first train can use Naivasha's inland depot. Start with country-level supply, use and trade by product, then distribute those quantities across farms, factories and towns. Keep a record of each estimate. A shipment can exist in the game even if its route never appeared in the records.

Use the sources on page 10 of the [illustrated brief](../output/pdf/Africa-by-Rail.pdf) as a calibration plan. Reconcile importer and exporter reports once. Remove freight and insurance already included in a reported import value before adding simulated charges. Where an export value includes inland transport, estimate that portion separately to avoid billing it twice. Check production against domestic use, exports, imports, losses and stock changes. Leave unknown flows marked as uncertain.

Run a reference year with ordinary rival operators before adding the player. Compare annual volumes, trade partners, seasonal price ranges and port queues with observed data. Phase 2020 disruptions through the year without applying a second pandemic penalty to already depressed annual totals. Historical targets guide the starting conditions. A player who opens a better route can change the results.

## Where demand comes from

A Nairobi mill buys maize because shops order flour. Its daily production depends on grain in the silo, milling capacity and space for the finished goods. An illustrative batch consumes 10 tonnes of maize and yields 8 tonnes of flour and 2 tonnes of bran. Feed producers can buy the bran. A late grain delivery can leave the mill idle and both markets short.

Each buyer estimates what it needs through the next replenishment date, adds a safety reserve, then subtracts usable stock and confirmed deliveries due in time. It posts the remaining quantity, latest arrival date and maximum delivered price. A mill's ceiling depends on expected flour and bran sales less processing costs and its required margin. Households have limited budgets, so rising retail prices can reduce sales and the mill's next order.

## How orders find a route

At each daily market opening, sellers offer uncommitted inventory. Buyers with the earliest deadlines choose first, with higher price ceilings breaking ties. Break remaining ties using a reproducible rotation so no town permanently wins by its database number. Each buyer ranks feasible offers by **expected delivered cost per tonne**. This includes the seller's price, freight across all legs, handling, applicable duties and expected costs of delay and loss. An impossible connection or a price above the ceiling disqualifies an offer.

The buyer books the cheapest option up to the available stock and capacity of the tightest leg, then considers the next offer. Each booking reserves the goods, vehicle space and terminal slots together. Unfilled demand stays visible until its deadline. Selecting a lost contract shows the winning quote, the binding constraint and how much your offer would have needed to improve.

### When the railway fills up

Give each service a cargo compatibility list, a timetable or continuous flow rate, terminal requirements, cost, remaining capacity and cutoff. Include the time and money needed to move goods between modes. Goods in a pipeline occupy pipe capacity and take time to reach storage. A tank farm can run out of room. Air freight competes for urgent, valuable cargo within aircraft payload and runway limits. Trucks can serve scattered customers and temporary diversions on the same roads as other traffic.

An order can split across compatible routes. For a non-divisible item such as a large machine, check the full vehicle and loading clearance before confirming. When a disruption breaks a connection, reroute the stranded amount from its actual location. Release unused downstream reservations once. Keep previous transport charges and any applicable cancellation costs. Repeated unfilled demand appears as potential business on the construction map.

## A Nairobi mill chooses between two suppliers

All figures below are fictional and illustrate a single buying round. After domestic purchases, the mill still needs **300 tonnes** of maize. Its ceiling is **$280 per tonne**. Both routes can meet the deadline.

| Offer | Available | Seller price/t | Freight/t | Other costs/t | Delivered/t |
|---|---:|---:|---:|---:|---:|
| Mexico via Mombasa | At least 300 t | $195 | $49 | $26 | $270 |
| Tanzania | 200 t | $218 | $40 | $16 | $274 |

Other costs cover handling, any duties, delay and risk.

**Current clearance times.** Mexico wins all 300 tonnes at $270 each. The expected total is **$81,000**.

**Faster clearance.** Tanzania's other costs fall by $10 per tonne to $6. Its delivered price falls to $264. The mill books all 200 Tanzanian tonnes for $52,800 and the remaining 100 tonnes from Mexico for $27,000. The expected total falls to **$79,800**, saving **$1,200**.

The mill benefits, but the Mombasa route loses 200 tonnes. Could a scheduled truck connection from the border bring some of that freight back onto your railway?

## Following the money and the cargo

The map shows the actual consignment moving through stations, ports and ships. When a crane loads a container, the port's inventory falls by the same amount the ship's manifest gains. A missed sailing leaves the container at the port until another vessel has room. Only received goods enter the mill's usable stock.

On delivery, your railway earns the contracted freight charge for the service it sold. Deduct the truck and ship bookings you paid for, train operating costs, terminal fees and any penalties. Empty returns also cost money. The seller receives the commodity price. Expected delay and risk help rank offers, while the accounts record actual charges and losses once.

In [the short motion study](../output/Coffee-Service.mp4), the contract ends at the port. The railway earns $6,000 for 20 coffee containers handed over by 17:30. Add the $9,600 earned inland and subtract $8,000 in round-trip costs and $1,200 for the express transfer. The railway keeps **$6,400 before overhead**. The buyer's coffee remains in transit until it arrives in Italy. The fictional voyage illustrates one possible route.

## How sea lanes respond

Start with scheduled vessels serving more than one customer. Each service has a rotation of ports, a cutoff for accepting cargo, a capacity by cargo type and a next available berth. The ocean carrier offers a rate per slot. A booking can include a transfer at a hub, so an arrival delay can cost a full sailing interval. A bulk grain berth cannot substitute for a container crane.

An overseas supplier also serves buyers elsewhere. If a competing region pays more for grain, less remains for Nairobi. If exporters consistently fill a service in both directions, carriers can add a sailing. With low bookings they may combine calls, raise rates or withdraw. The player can guarantee a minimum volume for a faster connection, paying for unused space if the traffic fails to materialize.

Zoom out to see where ships are sailing. Select a lane to see cargo in each direction, unused slots and the next three departures. Zoom in to see trains waiting at signals and ships waiting at anchor. A thick route line represents tonnes actually carried. A dashed planning line shows a possible service and never counts toward traffic.

## How markets respond

Overseas regions have finite stocks, local consumption, competing buyers and production cycles. Each week, sellers raise asking prices when stocks run low and cut them when surpluses build. Limit weekly changes to keep a single missed train from causing extreme price swings. A sustained rise in prices can encourage more planting next season.

A new route competes for future orders. Existing bookings stand. If regional buyers absorb Tanzania's surplus, its asking price can rise and the next order may return to Mombasa. The 2020 trade pattern gives us a starting point and a benchmark for testing.

## Playtest checks

| Test | Expected result |
|---|---|
| Two buyers each request the same 200 t lot | Combined bookings never exceed 200 t. |
| A 300 t shipment misses its sailing | The port holds 300 t, the vessel carries zero from that lot, and the buyer receives zero. |
| The mill processes one full batch | Grain falls by 10 t, flour rises by 8 t and bran rises by 2 t. |
| Repeat the maize example with a $265/t ceiling | Before faster clearance, all 300 t remain unfilled. Afterward, 200 t clear and 100 t remain unfilled. |
| Pause during unloading | Cargo, cash, queues and deadlines remain unchanged until play resumes. |

**AfCFTA experiment.** Replay the same year with identical starting stocks, player schedules, harvests and disruptions. First keep the baseline rules. Then apply preferential tariffs under the African Continental Free Trade Area (AfCFTA) wherever the trading pair, product and rules of origin allow. Test faster border processing separately, then combine both changes. Compare regional tonnes delivered, consumer prices, missed orders, port traffic and railway profit. Inspect any corridor where lower duties failed to attract trade to see which constraint still matters.
