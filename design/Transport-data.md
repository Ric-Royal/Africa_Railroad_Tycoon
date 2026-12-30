# Africa by Rail | Building the 2020 transport map

The campaign opens on **1 January 2020**. A player can pick any African country, including a landlocked or island economy. Existing infrastructure determines what can move on day one. The company can negotiate access, rehabilitate a line, add capacity or build its own route. The map records each change through 2220.

This is a production data plan. The sources below are candidates for building or checking the world. A complete historical network has yet to be compiled and validated.

## What counts as a working route

Keep three records for each connection. A **physical asset** describes where the line runs and what equipment fits. A **service** describes the cargo, timetable, price and available capacity. **Access** records who can use it, when and under which conditions. A track can exist for years before freight service starts. A public road can be open to cars while its bridge excludes loaded trucks.

### Sources by mode

| Mode | Starting evidence | How to use it |
|---|---|---|
| Roads and crossings | [Geofabrik Africa archive](https://download.geofabrik.de/africa/) lists `africa-200101.osm.pbf` at 3.5 GB. [Osmium time-filter](https://docs.osmcode.org/osmium/latest/osmium-time-filter.html) supports dated extracts from history files. | Verify the snapshot timestamp and region boundary. Retain routes to ports, mines, farms and towns as well as trunk roads. Check surfaces, restrictions, ferry links, missing bridges and border delays against dated local road records. A mapping edit alone cannot establish when a road opened. |
| Rail and stations | Use the same archived geometry. Check gauge and line status in the [World Bank's June 2020 map of sub-Saharan railways](https://documents1.worldbank.org/curated/en/104881601018924681/pdf/Modern-Railway-Services-in-Africa-Building-Traffic-Building-Value.pdf#page=8). Use national operator records throughout Africa, including [Morocco's ONCF 2020 report](https://www.oncf.ma/fr/content/download/79157/1833234/file/RAPPORT%20ANNUEL%202020.pdf#page=25). | Distinguish works, inactive lines, passenger-only service, private industrial rail and public freight. Check track gauge, passing loops, axle limits, train length and cargo handling at each interchange. |
| Shipping and ports | [NGA World Port Index](https://vcps.nga.mil/nauticalpubs-feature/rest/services/WPI/World_Port_Index_Viewer/FeatureServer) for candidate facilities. [IMF PortWatch](https://portwatch.imf.org/) offers activity estimates from 2019. | Verify berths and traffic against 2020 port reports. Record containers, liquid bulk, dry bulk and vehicles separately. Infer sailing schedules where necessary and flag them as estimates. Connect island services, navigable rivers and lake ferries explicitly. |
| Pipelines | Global Energy Monitor's [oil](https://globalenergymonitor.org/projects/global-oil-infrastructure-tracker) and [gas](https://globalenergymonitor.org/projects/global-gas-infrastructure-tracker) trackers plus operator reports such as [Transnet's accounts](https://www.transnet.net/getFile.ashx?id=757#page=31). | Confirm commissioning, shutdowns and each operating phase. Check refined-product lines separately. Track commodity, direction, pumping rate and terminal storage. Coverage of short and local pipelines can be incomplete. |
| Air freight | [OurAirports](https://ourairports.com/data/) for candidate locations and runways. Compare historical traffic to [ICAO cargo statistics](https://www.icao.int/page/air-cargo-dashboard) and airport reports. | Establish 2020 runway availability, cargo handling and customs clearance. Separate dedicated freighters from passenger aircraft carrying cargo. Country totals alone cannot establish an airport pair or flight schedule. |

Use [UN/LOCODE](https://unece.org/sites/default/files/2020-12/ECE-TRADE-459E.pdf#page=13) for trade locations where available. Give each terminal its own stable identifier, even when several share a town code.

## From evidence to the playable map

1. **Build offline.** Extract the network outside the game. Split edges at real junctions. Preserve direction, bridges, tunnels, border posts, ferry docks and transfer points. Link adjoining regions using stable identifiers. Precompute long-distance shortcuts, keeping the underlying paths for construction and local closures.
2. **Record uncertainty.** Store source, publication date, validity interval, unit, version and confidence per attribute. Identify measured values, estimates and unknowns on inspection. Estimate uncertain speeds from similar roads and terrain. Require evidence before granting an unverified international crossing or rail interchange usable capacity.
3. **Make places playable.** Audit every country, island group and major production area for a documented route or a meaningful construction opportunity. If a town lacks road coverage, flag it for review. Give genuinely isolated settlements a construction option. Avoid creating an artificial road across a river or ocean to satisfy a connectivity check.
4. **Keep the laptop workload small.** Ship compressed regional map files and a compact continental route graph. Load visual detail near the camera. Preserve remote vehicle reservations, cargo and queues. The player can build a new road or station anywhere feasible by splitting a local edge and updating the affected shortcuts.
5. **Keep saves reproducible.** Pin the starting map version. Store construction, ownership, upgrades, damage and retirement separately from the baseline. Once play begins, real-world future projects become options unless a historical scenario schedules them. Opening a save in 2170 must preserve decisions made in 2020.

## Tests before release

| Check | Expected result |
|---|---|
| Tanzania–Zambia, 30 March 2020 | The [TAZARA notice](https://www.tazarasite.com/node/392) stopped passenger trains crossing the border while freight trains continued. A passenger restriction must leave freight bookings available. |
| Lagos–Ibadan, January 2020 | Do not grant full commercial service to the new line at the opening date. [Nigeria's State House](https://statehouse.gov.ng/inauguration-of-lagos-ibadan-commercial-operations-another-milestone-in-nigeria-railway-revival/) reports its full commercial inauguration in June 2021. Verify freight service separately. |
| Tanger Med, reference year | Compare the simulated totals to the port's [2020 activity report](https://www.tangermedport.com/wp-content/uploads/2022/08/Fiche-Clef-TANGER-MED-VENG-2021.pdf#page=3), including 5.77 million container units measured in TEU. Keep annual throughput distinct from maximum capacity and domestic imports. |
| Rail saturation, invented example | A refinery orders 1,000 tonnes of a compatible fuel. Rail has space for 650 t, an existing pipeline for 250 t and road tankers for 80 t. Deliver at most 980 t. Show 20 t waiting and the price of each expansion. After a siding opens, recalculate all three options. |

## Distribution

Keep source files, release terms, checksums and transformation records with the build. Plan to distribute the derived OpenStreetMap network under the [Open Database License](https://www.openstreetmap.org/copyright), with a data download or applicable change set and a visible “© OpenStreetMap contributors” link in credits. Follow the [OSMF game attribution guidance](https://osmfoundation.org/wiki/Licence/Attribution_Guidelines) and [database guidance](https://osmfoundation.org/wiki/Licence/Community_Guidelines/Produced_Work_-_Guideline). Check the redistribution terms of each additional source before packaging. Use restricted statistics for validation only where permitted.
