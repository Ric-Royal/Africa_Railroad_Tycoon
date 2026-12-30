# Campaign regression checks

Use the .NET 10 SDK from the repository root. The provided environment script selects the project-local SDK if you are using this laptop's installation.

```powershell
. .\tools\Environment.ps1
dotnet run --project tools/SimTests -c Release -- game/data/world.json signals modes contracts full ground
```

The console project compiles the game’s actual C# simulation files. It reads the packaged world and keeps test saves in memory. It leaves the player's campaign files alone. Any failed assertion stops the process with an error.

* The basic checks exercise the opening concession, borrowing and repayment, insurance, trade access, station founding, route construction, repairs, electrification, service settings, factory commissioning and save restoration. They compare a continuous advance with a day-by-day replay that also reads the visual shipment list.
* `contracts` signs every opening tender in separate copies of the same campaign. It compares each outcome to an unsigned control, verifies cash adjustments, restores a saved campaign during the job and checks that suspending service can fail a performance target.
* `signals` verifies that no two reservations on a single track overlap, including those for opposing trains. It stops a booked freight train between Nairobi and Voi, checks its location at the signal, delays onward legs and the buyer’s delivery, reloads with the hold in force and releases the train. It compares signalling investment to an unchanged line, holds every block through a monthly auction and resumes service. It checks the three signal colours and on-track positions against reservation records across 40 game days. It also tests loading bookings created without signal timetables.
* `modes` also tests all five transport modes, an island start, a landlocked start, pandemic inspections, Suez disruption, bankruptcy and policy scenarios. A paired run changes ownership and trade rules while checking that externally generated shocks still occur on the same dates.
* `full` advances the standard Nairobi campaign through January 2220. It reconciles annual population movements, checks inventory and prices for invalid values, restores a save in January 2120 and checks campaign completion. Add `sandbox` to start in Dakar with a different seed and AfCFTA preferences disabled.
* `starts` starts each African location and simulates its first month. It reports opening losses, checks a player-built port and tests the commissioning of its shipping and rail services. A loss in one month does not exclude a town from play.
* `ground` runs last in separate sandbox campaigns so loading the shared terrain grids leaves the other scenarios unchanged. It samples the packaged `terrain.bin` and `ground.bin` alongside `world.json`. It checks elevation, slope, urban and river flags, land use, water and bridge charges, a Mount Kenya waypoint, station and airport costs and cross-border fees. Two campaigns compare new construction with rehabilitation of a mapped corridor. Checks cover quoted costs, assets, saved construction timers, actual opening dates and upgrades. The harness passes the reuse choice directly. The client decides which routes qualify.

## Terminal expansion and through freight

Run the standalone terminal suite with the installed terrain, historic alignments and ocean planner.

```powershell
. .\tools\Environment.ps1
dotnet run --project tools/SimTests -c Release -- game/data/world.json terminals
```

This suite checks all five types of facility from initial construction to level 5, charges, commissioning dates and older project saves. A paired test compares operating capacities using the same departures. A new port at Kilifi connects two user-built inland sites to Dubai via rail, road and shipping. The checks cover automatic station access, inland and offshore site rejection, same-day transfers after the port and warehouse upgrades, freight in both directions and payment on both legs after the shipments arrive. Booking totals refer to this scenario only.

## Integration with archived alignments

Use this separate invocation for the final packaged data.

```powershell
. .\tools\Environment.ps1
dotnet run --project tools/SimTests -c Release -- game/data/world.json mapped
```

The `mapped` entry point runs independently from the standard suite. It reads `corridors.bin`, `terrain.bin` and `ground.bin` next to the specified world. It exercises the terrain suite, verifies endpoint transfers and distances for every archived alignment, checks freight and renewal quotes, tests dispatch on an archived railway and runs all 252 selectable markets through February 2020. It reports the number of original scenario geometries retained. The standard Nairobi campaign advances to January 2220 with annual checks for overlapping reservations, broken connections, invalid inventories and unbalanced migration. In 2120 it clears the in-memory archive and reloads a saved campaign to verify that geometry and timetables survive independently.

Append `quick` to the `mapped` command for a shorter integration run ending in January 2022, with the reload in 2021. This still checks every supplied alignment and all 252 openings. Coverage follows the contents of the supplied corridor archive. A regional extract tests only that region’s traced routes and keeps the scenario geometry elsewhere.

## Limits of these checks

The signal model assigns one representative train path per rail consignment. A large freight lot may represent multiple physical trainloads. Adjacent single-track sections have passing sidings with space for waiting trains. The simulation reserves, occupies and releases sections in campaign minutes, then posts freight payments and buyer inventory at daily settlement. The tests exercise this model without simulating the length of each wagon, physical braking curves or track circuits.

The tests cover accounting, decision handling, save state and the simulation clock. They do not measure graphics, verify every historical tariff, validate the economic forecast or exercise the Windows shortcut. The construction checks call the simulation directly. Geographic coastal and land-crossing checks belong to the client.
