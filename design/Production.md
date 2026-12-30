# Africa by Rail | Production plan

**Decision · 18 December 2026**  
Windows x64 desktop application. Godot 4.8 .NET, C# and .NET 10 LTS. Single-player, playable offline, real time with pause and adjustable speed. The economic campaign runs from 1 January 2020 to 1 January 2220. It spans 200 complete years.

The player chooses a home country anywhere in Africa and grows a railway and logistics company. All countries trade and develop from the opening day. Kenya's Northern Corridor is an optional tutorial. Players can start on an island, in a landlocked economy or in an area without working rail. A viable first contract might involve only a road and a port. The long-term opportunity is to find enough dependable traffic to finance rail.

This document defines the full release. The [original concept brief](../output/pdf/Africa-by-Rail.pdf) and [motion study](../output/Coffee-Service.mp4) illustrate a single journey. The campaign, market and transport rules below take precedence over their smaller scope.

## One decision the player will face

A refinery needs 1,000 tonnes of fuel per day. The railway can deliver 650. An existing pipeline can take 250 and road tankers another 80. With terminals and stock available, 20 tonnes still go short. The map shows which customers lose supply.

The player can add a passing loop, buy more train paths, enlarge tank storage, improve a road or finance a pump upgrade. A higher-capacity pipeline might free train slots for food and building materials. A short-lived surge might favour hired tankers. Show capital cost, lead time, remaining capacity after transfers, cash flow and demand risk for each option. These quantities are invented to demonstrate the decision.

## The production stack

| Layer | Choice | Responsibility |
|---|---|---|
| Windows client | [Godot 4.8 stable, .NET edition](https://godotengine.org/download/archive/4.8-stable/) with matching Windows export templates | 3D landscapes, train movement, station construction, user interface, sound, controls and accessibility. Ship a Windows executable with its dependencies. |
| Simulation | [C# on .NET 10 LTS](https://dotnet.microsoft.com/en-us/platform/support/policy), x64 | Independent library for transport, dispatch, contracts, companies, growth and global markets. Run the same library inside the client and in unattended testing. |
| Graphics | [Forward+ using Vulkan](https://docs.godotengine.org/en/stable/tutorials/rendering/renderers.html) on the NVIDIA GPU, validate Direct3D 12 fallback | Use physically based materials, selective shadows, weather and several levels of detail. Offer a lighter preset and adjustable resolution. |
| Geography | Python, GDAL/OGR, PROJ, Osmium and QGIS offline | Compile historical data into compressed tiles, regional graphs and a small global transport graph. No online map service is required during play. |
| Art and sound | Blender, glTF 2.0, Godot materials and spatial audio | Modular regional buildings, rolling stock, cranes, vessels, roads, vegetation and matching soundscapes. |
| Content and saves | SQLite via Microsoft.Data.Sqlite, versioned binary chunks and compressed history | Separate the read-only world catalog from each campaign. Keep hot simulation arrays in memory. Store player edits and long-term changes independently. |
| Quality and delivery | Git, Git LFS, xUnit, automated Windows exports, repeatable headless runs | Check freight conservation, route access, save migration, CPU time, frame pacing, graphics memory and release packaging. |

Use C# for both simulation and gameplay. Only move a measured bottleneck to a native C++ module if improving the algorithm, layout and caching fails a repeatable performance test. The main risks are path searches, crowding at terminals, map streaming and excessive engine calls per object.

[Unity 6.7 LTS](https://unity.com/blog/unity-6.7-lts-is-now-available) with URP is a viable alternative. The deciding factors here are ordinary .NET tooling for the whole model, a portable editor and a narrow boundary between simulation and display. Unreal's [recommended development hardware](https://dev.epicgames.com/documentation/en-us/unreal-engine/hardware-and-software-specifications-for-unreal-engine) includes 8 GB of graphics RAM. This laptop has 4 GB. Godot still requires us to build the geographic streaming, track tools and economic systems ourselves.

## Laptop and storage

The checked HP Victus runs Windows 11 x64 with an i7-12650H, 10 cores and 16 logical processors, approximately 32 GB RAM, a GeForce RTX 3050 Ti Laptop GPU with 4 GB dedicated video memory and a 1920 × 1080 display.

The Windows installation and development workspace are on E in `E:\Africa_Railroad_Tycoon`. Keep the portable Godot editor, SDK, package caches, project imports and staging files together in this workspace. Campaign saves and settings belong in `play\Saves`. Keep future map processing and raw archives on E.

Only SDK 8.0.300 appeared in the installed .NET SDK list. [Godot 4.8 requires .NET 10 or later](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html). Pin the first production build to the current serviced .NET 10 SDK and matching Godot templates. No game engine or SDK has been installed as part of this decision.

## How a railway changes the map

1. **Find traffic.** Inspect unfilled orders, rival rates, loading equipment, available time slots and the value of possible return loads. Show where a cheap import beats a local producer because of a slow border crossing.
2. **Survey and finance.** Draw an alignment or edit a suggested one. See the vertical profile, grade, curve limits, gauge, land acquisition, drainage, habitat impacts, earthworks, bridges and tunnels. Compare alternative stations and port sites before signing concessions or taking debt.
3. **Build in stages.** Construction consumes labour, materials, equipment and money. Existing roads and ports deliver supplies. A partly built line cannot carry through freight. Open productive sections early and use their cash flow to reach the next district.
4. **Run trains.** Buy or lease locomotives, choose wagons, assign train length and power, set rates, stops, passing priorities and maintenance. Model block occupancy, train braking, siding length, axle limits and conflicts with other operators. At a gauge break, transfer cargo or use compatible equipment.
5. **Invest again.** Compare higher frequency, a longer passing loop, double track and electrification with feeder roads or a second port. Let players automate routine dispatch while reserving major capital decisions for themselves.

| Mode | Player construction and operations | Capacity and failure conditions |
|---|---|---|
| Rail | Main lines, branch lines, stations, yards, signals, depots, interchanges | Train paths, grades, gauge, haulage power, maintenance and loading rate |
| Road | Use the 2020 road network, extend or pave it, bridge gaps, run or hire trucks | Congestion, bridge limits, weather, diesel cost, pavement and border queues |
| Pipeline | Build commodity-specific routes, pumps, storage and loading terminals | Compatible fluids only, throughput, transit delay, inventory inside the line, energy and downtime |
| Water | Develop ports, berths, cranes, storage, coastal and international services, lake and river links | Depth, access channels, sailing schedules, berth queues, seasonal water levels and transfers |
| Air | Build or improve airstrips, airports, cargo terminals and cold stores. Buy or charter flights | Runway length, range, payload, customs, time-sensitive demand and cost |

Every transfer has time, cost, storage and equipment requirements. Candidate routes compete on delivered price, reliability and arrival date. The player may reserve railway capacity or prioritize it in dispatch. Customers can still choose a cheaper or faster competitor. Profit comes from the service sold. The full commodity value belongs to its owner.

## A changing economy, 2020–2220

Calibrate the opening economy to 2020 trade, production, consumption, prices and infrastructure. Keep measured, inferred and simulated values distinct. Model foreign markets with finite stocks, changing local demand and competing trading partners. Allow African customers to outbid foreign buyers. New links can support trade that did not occur in the reference year.

Use local currencies for salaries, debts and sales. Exchange rates change imported fuel and equipment costs. Keep a constant-2020 purchasing-power view beside nominal accounts. Bound price responses, reconcile the books and apply inflation once. A common planning currency lets the player compare long-lived investments.

Start with existing regional arrangements. [AfCFTA trading began on 1 January 2021](https://au.int/en/newsevents/20210112/press-briefing-status-afcfta). Apply preferences by date, product, country pair and proof of origin. A bonded transit movement does not automatically become an import at each boundary. In scenario mode replay the same weather and starting conditions with tariff changes, faster clearance or both. Compare results for families, firms, governments and the railway.

The campaign branches after its initial conditions. Jobs, housing, migration, education, credit, energy, land, water, climate, resource depletion, technology and maintenance determine growth or decline. The year's date alone never guarantees a breakthrough or a prosperous town. Give the player an annual report and a 2220 retrospective showing solvency, network reach, trade within Africa, real household purchasing power, reliability and environmental impacts. Track each result separately so players can see the trade-offs.

Further specifications cover [markets and shipments](Simulation.md), [growth and decline](Development.md) and [the historical network](Transport-data.md).

## One continent at several distances

![Visual targets for a city, market town, agricultural valley and wilderness](art/Environments.png)

The [art direction](art/Art-direction.md) outlines regional differences and sound. The image is a visual target. The runtime needs its own 3D assets, materials, lighting and train models.

* **Continental view.** Show economic regions, shipment flows, trains, flights and actual shipping lanes. Click a stalled order to highlight the terminal or border limiting it. Distinguish planned, active and interrupted services.
* **Corridor view.** Display terrain, towns, map contours, crops, bridges, terminals, train meeting points and queues. Switch between older and newly built infrastructure. Show how the local economy has changed since the player arrived.
* **Local view.** Follow a locomotive, see each wagon take the curve, watch cranes move containers and see the yard empty after departure. Highlight cold storage, a refinery tank, an air cargo shed or a specific customer's consignment. Rain, crop cycles, day and night, traffic and mechanical sounds should reflect the place and operations.

Begin with [ESA WorldCover 2020](https://worldcover2020.esa.int/data/docs/WorldCover_PUM_V1.1.pdf), [Copernicus elevation data](https://dataspace.copernicus.eu/explore-data/data-collections/copernicus-contributing-missions/collections-description/COP-DEM) and [Global Human Settlement layers](https://human-settlement.emergency.copernicus.eu/datasets.php). Check product dates and correct surface heights for trees and buildings before estimating slopes. Add regional architectural libraries and manually review important stations, ports and junctions. A forest or protected wetland needs construction restrictions, habitat and drainage consequences. Repeated flooding can lead to a raised bridge or abandoned alignment.

Maintain double-precision geographic coordinates and integer distances along routes. Draw local meshes relative to a nearby origin to manage [precision over large distances](https://docs.godotengine.org/en/stable/tutorials/physics/large_world_coordinates.html). Stream tiles within a memory budget. Batch repeated vegetation and buildings by small area using [MultiMesh](https://docs.godotengine.org/en/stable/tutorials/performance/using_multimesh.html). Keep landmarks and interactive objects separate. Distant tiles use simplified geometry. The camera never changes the simulation rules.

## A two-century simulation that can be tested

Keep one authoritative clock with signed 64-bit time and a stable order for simultaneous events. A 200-year campaign spans 6,311,347,200 seconds. Use integer cargo units and fixed-point monetary accounts with checked wide intermediates. Preserve rounding remainders when splitting shipments.

| Cadence | Work |
|---|---|
| At each event | Train block changes, arrivals, unloading, missed connections, construction openings and equipment failures |
| Every day | Production, inventories, orders, dispatch and alternative route selection |
| Weekly and monthly | Prices, hiring, bills, loan service, currency changes and household budgets |
| Quarterly and annually | Investment, plant closures, population, migration, crop plans, land use and network renewal |
| Every display frame | Interpolate visible movements between authoritative positions and update sounds and camera |

Use a hierarchy of local networks, corridor connections and scheduled long-distance services. Recalculate affected routes when a bridge closes or new track opens. Share route candidates across similar shipments. Recheck departure time, capacity, clearance and cost at booking. Process independent regions on workers, resolve competing claims in a stable order and publish read-only snapshots to the [Godot main thread](https://docs.godotengine.org/en/stable/tutorials/performance/thread_safe_apis.html). Keep remote consignments in the ledger even when no vehicles are drawn.

Fast-forward jumps between scheduled events. Allow automatic pausing for insolvency, expensive repairs and lost access. Limit routine notifications and let a player delegate mature lines. A century of normal operation should not require approving every train or replacement part.

Save map version, clock, random streams, pending events, construction, ownership, accounts, cargo, train positions and reservations together. Write a consistent snapshot, verify it, then rotate backup saves. Migrate old schemas using fixtures from earlier releases. Retain annual history, recent detailed transactions and selected milestones. Avoid keeping every movement forever.

### What has been checked on the laptop

The [C# calendar and freight audit](../tools/CampaignAudit.cs) ran twice under the x64 .NET 11 runtime bundled with PowerShell, compiled in memory with optimization and checked arithmetic. The first run continued uninterrupted. The second round-tripped the synthetic ledger through a binary memory buffer on 1 January 2120. Both passed 2,400 monthly reconciliations and produced byte-identical final state.

| Per run | Observed result |
|---|---:|
| Synthetic locations | 2,048 |
| Days elapsed | 73,048 |
| Daily location updates | 149,602,304 |
| Synthetic transfers scheduled | 149,409,624 |
| Elapsed time, continuous / with reload | 3.587 s / 3.501 s |

The audit uses fixed destinations and five example travel delays. It excludes routing, prices, graphics, disk saves and the production .NET 10 runtime. Its timings establish the cost of that small loop only. Repeat it with the production SDK using [file-based execution](https://learn.microsoft.com/en-us/dotnet/core/sdk/file-based-apps) and run the integrated tests below before making performance claims.

## Release criteria

* **Coverage.** Audit every African country for a playable start, domestic customers, a credible route to external markets and a feasible investment. Test at least one island, one landlocked exporter, a dense port and an area starting without rail. Keep real 2020 access restrictions visible.
* **Operations.** Build a custom port, a station, a railway across a border, an upgraded road, a compatible pipeline and an air cargo service. Follow shipments to their buyers. Saturate the rail line and confirm alternative modes take only physically compatible excess freight. Close the port and account for every stranded tonne.
* **Longevity.** Run several complete 200-year campaigns with different economic and climate assumptions. Compare each with its own saved-and-reloaded run at another speed. No duplicated loads, negative physical stocks, disappearing households, runaway arithmetic or changes caused by camera position. Test interruptions during save and recovery with a previous backup.
* **Laptop performance.** Proposed targets on AC power at 1080p are 60 fps in map view and at least 30 fps in a busy terminal at normal speed. Start with 3 GiB dedicated graphics memory and 12 GiB system memory as working budgets for the game. Measure frame times, memory, streaming stalls and simulated days per second in late-game saves. Reduce scenery cost first. Never drop economic events to meet a frame target.
* **Complete product.** Include guided starts, free play, scenario comparisons, rival operators, difficulty settings, remappable controls, scalable text, colour-independent network symbols, audio controls, autosaves and recovery, data acknowledgements and a tested offline Windows installer. The final campaign report must explain what changed and which investments mattered.
