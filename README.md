# Africa by Rail

Build a freight network across Africa from 2020 to 2220. Shape railways around terrain, connect producers to ports and compete for cargo by rail, road, sea, pipeline and air. The Windows game uses Godot and C#.

[Player guide](tools/release/How%20to%20play.txt) · [Build from source](#local-build) · [Simulation tests](tools/SimTests/README.md) · [Map credits](game/data/CREDITS.txt)

![The freight map at the start of an East African campaign](design/screenshots/map.png)

## Ports, upgrades and custom track

Current campaigns work with this update. Select a city and open **Facilities** to build or upgrade its rail station, port, warehouse, airport or factory. Press **P** to establish a seaport at a new coastal site. **Connect port** offers sea connections to Africa and overseas markets and inland links to your network. Routes have their own prices, opening times and freight auctions.

Choose two new rail endpoints under **Build**, then select **Shape route**. Add bends, drag handles, select a curvature and review the survey. Existing owned railways have **Reshape track** on their service panel. Booked trains finish their journeys before the replacement opens. The [player guide](tools/release/How%20to%20play.txt) covers route controls, timing and terminal bonuses.

On the installed laptop, double-click **Africa by Rail** on the Windows desktop or open `play\Africa by Rail.exe`. Select **Start a campaign**, choose any African market, then select **Begin**. Press **Space** to start or pause.

Use **H** to inspect January 2020 infrastructure and **F** to find a named settlement. Zoom in and click a road or railway, or use **D** for its 3D district. Press **T** to cycle through the elevation, land-use and construction cost layers. **V** switches between the geographic and satellite backdrops.

Choose **Manage line** and **Signals** on an open railway to dispatch trains. Press **S** to reach the same controls. Choose **Follow in 3D** and press **V** to switch between side and overhead views. **F1** opens the field guide and **F5** saves.

Select two markets under **Build** and open **Compare routes**. You can draw an alignment, trace an existing road or railway for rehabilitation, or compare a terrain detour. A failed search can reflect disconnected mapping, terrain or search limits. Check the route and cost before committing.

* [Player guide](tools/release/How%20to%20play.txt)
* [Track editor screenshot](design/screenshots/newAlignment.png)
* [Original game design brief](output/pdf/Africa-by-Rail.pdf) and [coffee shipment motion study](output/Coffee-Service.mp4)
* [Geography and data sources](game/data/CREDITS.txt)
* [Road, railway and settlement archive](game/data/NETWORK.txt)
* [Individual freight route matches and exceptions](game/data/CORRIDORS.txt)
* [Terrain and land use](game/data/GROUND.txt)
* [Simulation checks](tools/SimTests/README.md)
* [World compiler and sources](tools/world/README.md)

## Installed game

The installed January 2020 map contains 46,418 railway features and 10,871,617 road and track features from OpenStreetMap. A feature is a mapped way and can represent part of a line or street. The search index contains 244,642 place names, station and halt entries. The district renderer reads simplified records for 54,520,315 mapped buildings. All 252 African starting markets have some mapped buildings within seven kilometres. Density varies considerably by location.

All 128 rail and 307 road services in a new campaign use traced routes. Some make long detours inland. The running map separates the mapped lines from dashed transfers between a market and the nearest selected terminal. For example, the Conakry service has a modelled transfer of nearly 32 km at the Kindia end. The 2020 data contains only 12 points tagged as railway signals. Working signals in the game belong to the simulation.

The Windows x64 release in `E:\Africa_Railroad_Tycoon\play` includes the .NET runtime. Keep its files and folders together. The desktop shortcut opens this installation. The game runs offline. Autosaves, quick saves, manual saves, backups and settings all live in `play\Saves` beside the executable. Preserve this folder when replacing a build. The former Windows game data folder under AppData points to the same location on E for engine logs and caches.

Run the installed executable with `-- --verify-storage` to test writing a temporary campaign, replacing it and loading both the campaign and its backup. This test uses its own slot and removes only its test files.

The 2020–2220 campaign simulates freight at district and corridor level. Its historical atlas uses OpenStreetMap road, rail, building and settlement records from January 2020. New campaigns follow mapped paths where the offline route search found a connection. The [route report](game/data/CORRIDORS.txt) records local transfers, estimated links and tagged limitations. Existing saves retain their own alignments. Industry volumes, prices, access restrictions, tariff schedules and political events use scenario assumptions. Fourteen gateways represent overseas markets. The satellite backdrop is a July 2004 composite.

The district view combines terrain, 2020 land cover, mapped ways and buildings, estimated heights and simulated infill. The tracking camera presents a stylised local scene with a geographic position inset. The signal system uses minute-resolution block reservations, passing points, timetable changes and delivery delays. Each simulated train represents a consignment. Its operational sections are modelled separately from any historic trackside equipment recorded by mappers.

The documents in `design` describe production ambitions and the original motion study. The player guide covers the features in this installation. The model does not recreate every signal installation, individual wagon, surveyed structure or civil-engineering detail.

## Local build

### Get the source and historical maps

Use Git with Git LFS installed. The full January 2020 road, railway and building databases total about 1.67 GB. A source ZIP may contain only their small pointer files. On a fresh Windows machine with an empty destination on E, run these PowerShell commands.

```powershell
Set-Location E:\
git clone https://github.com/Ric-Royal/Africa_Railroad_Tycoon.git
Set-Location .\Africa_Railroad_Tycoon
git lfs install --local
git lfs pull
git lfs fsck
```

The original laptop already has this working copy. For an existing clone, run the last three commands in the project folder. The [atlas inventory](game/data/NETWORK.txt) lists file checksums and credits. The [world compiler](tools/world/README.md#january-2020-historical-atlas) documents how to reproduce the map from the original extract. Map data © OpenStreetMap contributors, available under the [Open Database License 1.0](https://opendatacommons.org/licenses/odbl/1-0/).

### Prepare the Windows toolchain

The export scripts use the fixed path `E:\Africa_Railroad_Tycoon`. For a fresh installation, set up these dependencies there. Git excludes local tools, exports, backups and player saves.

* Install the Windows x64 .NET 10 SDK under `.build\sdk` with `dotnet.exe` at its root. The existing build uses SDK 10.0.405.
* Extract the Godot 4.8 stable .NET editor into `.build\Godot_v4.8-stable_mono_win64`. Create an empty `_sc_` file beside the editor executable for self-contained mode. Install the matching .NET export templates in `editor_data\export_templates\4.8.stable.mono` inside that directory.
* The game resolves packages from the editor's `GodotSharp\Tools\nupkgs` folder. For the Windows export, place the matching .NET x64 runtime packages there too. This build uses version 10.0.16 of `Microsoft.NETCore.App.Runtime.win-x64`, `Microsoft.AspNetCore.App.Runtime.win-x64` and `Microsoft.WindowsDesktop.App.Runtime.win-x64`.

### Build and test

Use PowerShell in `E:\Africa_Railroad_Tycoon`. Load `. .\tools\Environment.ps1` before running project commands. The build, data update and test scripts use the E installation, including SDK, packages, downloads, local caches and temporary files. Keep game updates and future installations on E. Use the existing desktop shortcut. The old D locations are compatibility links. Never replace `play\Saves` with a build or test folder.

To verify new facilities and alignment changes in the installed client, run `-- --audit-game --terminals`. The script uses an isolated QA directory and tests save compatibility against any pre-update copies in `.build\backups\pre-harbours`.

The portable Godot 4.8 .NET tools, export templates and .NET 10 SDK are in `.build` on this laptop. To rebuild from PowerShell with the game closed, run `& .\tools\Build-Windows.ps1`. It exports the project, checks the runtime files and copies the data and notices. The project source is under `game`. The simulation under `game/Sim` also runs independently of the renderer.

To check a build with the packaged executable, start it with the arguments `-- --audit-game`. This walks through a scripted campaign and quits. The test campaign and screenshots go to `.build\qa` on this machine, separate from normal saves.
