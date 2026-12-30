# Africa by Rail world compiler

## Historical layers for the installed game

The base world supplies the market nodes, freight services and fallback lines. For new campaigns the game overlays the historical files. Preserve the service order, since the historical route lookup is keyed by the original zero-based service index.

1. Download the January 2020 Africa PBF with `python tools/world/getnetwork.py <cache-directory>`. It supports resuming the same immutable file. Allow space for the archive and compiler output.
2. With the local .NET environment loaded, run `dotnet run -c Release --project tools/world/Network -- <cache-directory>/africa-200101.osm.pbf game/data/world.json <map-directory>`. See the network compiler sources for the tiled index and country audit. Keep the machine-readable map and its notices together.
3. Use `python tools/world/trace.py --network <map-directory>/network.bin --output <map-directory>`. The matcher uses NumPy, SciPy and Shapely. The route file lists transfers, matched geometry and explicit fallback cases. Use `--check` to compare with existing output. Copy the completed archive layers to `game/data`.
4. Use `python tools/world/ground.py --fetch` with NumPy, SciPy, Rasterio and curl to regenerate regional elevation and local cover data from the credited public sources. After that the same command without `--fetch` can rebuild offline while those files remain cached.
5. Run `dotnet run --project tools/SimTests -c Release -- game/data/world.json mapped` to check new campaigns, the block timetable, load compatibility and the 200-year run. The normal project-local Windows build script packages the export and its seekable map files.

The regional survey uses elevations at one arc minute and the detailed cover file stores one-degree tiles of 360 by 360 land classes. See [GROUND.txt](../../game/data/GROUND.txt) for sampling, uncertainty and attribution. The older terrain compiler below rebuilds the smaller fallback layer.

The release ships [the playable world](../../game/data/world.json) and [data credits](../../game/data/CREDITS.txt). The data and the compressed geometry catalog in this folder incorporate © OpenStreetMap contributors and are available under [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/).

## Rebuild offline

Run from the repository root with Python 3.12 and NetworkX 3.6.1. The compiler reads local files exclusively. The optional geometry audit also needs Shapely 2.0.6.

```powershell
python -B tools/world/compile.py --check
python -B tools/world/audit.py
```

The first command compares the generated database to the release file byte for byte. Omit `--check` to replace that file after editing. The audit checks for duplicate edges, unknown endpoints, impossible terminal types, gaps in connectivity, mismatched commodity sets and repeated vertices. Warnings identify coarse coastline crossings for review. The Suez Canal, the Congo and Niger estuaries, Rotterdam port approaches and local bridges are smaller than the terrain map can represent.

## Edit the scenario

* `markets.txt` and `west_north.txt` define named market nodes, commodity baskets, terminal access, coordinates and fallback populations in thousands. Markets are unique by name. Port coordinates represent the loading point. The list of markets using Natural Earth projections is in `population.txt`.
* `services.txt` describes road, rail, pipeline and air connections. Every consecutive pair is a link. A railway terminus automatically gains a station. A new service without stored geometry follows a direct alignment by default. Add bends to `curves.txt` between named endpoints, in longitude,latitude order. The compiler resolves reversed directions.
* `sea.txt` contains a separate graph of navigation anchors. The compiler finds the shortest connected chain of anchors for each service. It rejects accidental port transfers inside a direct sailing.
* `base.json.gz` stores the map shapes, selected urban population estimates and 379 derived alignments. The OSM and Natural Earth layers are reduced to the lines used by the game. Stored geometry is keyed by ordered endpoints and mode. When moving an endpoint, regenerate or manually override its line.
* `sources.tsv` records each non-maritime alignment's provenance. NE means Natural Earth. The four Geofabrik archive names cover five countries. Manual bends and direct links are scenario geometry.
* Preserve existing names and link order for comparability. A new map is intended for a new campaign.

## Optional source refresh

Only map maintainers need the full source archives. A refresh reads about 300 MB of input, then uses additional local space for intermediates. Dependencies tested with Python 3.12 on Windows include NetworkX 3.6.1, SciPy 1.14.1, Shapely 2.0.6, PyShp 2.3.1 and pyosmium 4.4.0 (package `osmium`).

```powershell
python -B tools/world/fetch.py
python -B tools/world/compile.py --refresh --check
```

`fetch.py` is the only step that accesses the network. It obtains the files listed in `downloads.json` and checks SHA-256 digests. If an upstream release changes, recover the listed archive before attempting an exact reproduction. After changing source versions, clear the local generated `*.routes.json` cache inside `tools/world/raw`. Rebuild without `--check` only when deliberately replacing the compressed catalog and game database.

The source build selects road and rail alignments for existing named links. It uses nearby connected vertices in the historical extract when possible, Natural Earth where needed and dedicated control points for corrections. The result is a strategic model of freight corridors. Individual service status, exact transit rights and capacity in 2020 require additional historical research. [The transport data plan](../../design/Transport-data.md) documents that distinction.

## Terrain and water

Use `python -B tools/world/terrain.py --check` to verify the companion grid offline with NumPy, SciPy and Pillow. The local `relief.gz` cache contains resampled elevation and river pixels. To rebuild from the original archives after running `fetch.py`, also install h5py and add `--refresh`. Omit `--check` to update the shipped binary.

`terrain.bin` contains 1141 columns and 961 rows, running east from 30° W and south from 40° N at 12 samples per degree. Bounds are inclusive. Sample index `i = round((40 - latitude) * 12) * 1141 + round((longitude + 30) * 12)`. Read a signed little-endian 16-bit value in metres at byte offset `3 * i` and the mask byte immediately after it. Mask 0 means land, 1 ocean, 2 lake, 4 river. The product measures broad terrain gradients and possible crossings. The source's 31.5 km smoothing width and the coarse water mask limit route-scale precision. See [data credits](../../game/data/CREDITS.txt) for the source publications.

## January 2020 historical atlas

This build is independent of the strategic corridor compiler. It reads the continent-wide [Geofabrik archive](https://download.geofabrik.de/africa/) in one streaming pass. The archive and derived databases incorporate © OpenStreetMap contributors under [ODbL 1.0](https://www.openstreetmap.org/copyright). The open data and game code have separate licensing. See [the shipped source and coverage report](../../game/data/NETWORK.txt) for counts, hashes, assumptions and limits.

Use Python 3.12 with NumPy 2.1.3 and Shapely 2.0.6 and the .NET 8 SDK on 64-bit hardware. The first command downloads the archive once and can resume a partial transfer. It requires approximately 3.5 GiB in the chosen archive folder. To run offline, supply that file locally instead. The remaining steps read only the local files. The atlas compiler has no external NuGet dependencies. Use a separate output folder for verification so the running game can keep its files open.

```powershell
python -B tools/world/getnetwork.py .build/archives
dotnet build tools/world/Network/Network.csproj -c Release -p:NuGetAudit=false
dotnet tools/world/Network/bin/Release/net8.0/Network.dll .build/archives/africa-200101.osm.pbf game/data/world.json .build/network
python -B tools/world/repair_urban.py .build/network
python -B tools/world/network_report.py .build/archives/africa-200101.osm.pbf .build/network
& .\tools\Update-Atlas.ps1 -Directory .build\network
```

The compiler reads the sorted archive's dense node records and retains a sparse rank index from OSM ID to coordinate. It then extracts road, railway, settlement and building features from the same snapshot. It validates every transport tile, record and point after writing. The polygon repair step separates self-touching rings and standardizes winding for triangulation. The report reads the generated `source.json` and `audit.json`, checks timestamps, validates every label and building and computes coverage for each campaign market. Compare `.build/network/NETWORK.txt` with the shipped report to verify reproducibility. For a deliberate update, publish the eight data files below and the report together.

### Matching freight services

The final command uses SciPy, NumPy and Shapely to trace the road and rail services in `world.json`. It then copies the atlas, geometry and audit notes into `game/data` and verifies the copies. Run the Windows build separately to update the installation. The tool targets the project folder on this laptop. To work elsewhere or inspect the result before copying, run the trace command directly.

```powershell
python -B tools/world/trace.py --network .build/network/network.bin --output .build/network
```

The router searches a window around each pair of endpoints. It prefers main railways and major roads and records terminal transfers and any short inferred connections. `CORRIDORS.txt` lists every match and exception. To verify an existing set of results use the same command with `--check`. Each record in `corridors.bin` attaches to the zero-based link index in the exact world file identified by the report hash. The little-endian format starts with ASCII ABR1 and an Int32 record count. Each record has an Int32 link index, two Float32 terminal distances in km, an Int32 point count and Float32 longitude and latitude pairs. Re-run the match after editing or reordering world links.

### Formats

* `network.bin` and `network_main.bin` use little-endian AFN1. The file starts with literal ASCII AFN1 and an Int32 tile count. Each tile index entry holds signed Int16 x and y, Int32 absolute byte offset and Int32 byte length. Coordinates count quarter-degrees east and north. Each tile contains variable-length lines through the end of its byte range. A line starts with UInt8 class, UInt8 flags and UInt16 point count. Each point is a pair of UInt16 values u, v. The decoded coordinates in degrees are `lon = (x + u / 65535) / 4`, `lat = (y + v / 65535) / 4`. Round only after converting to floating point.
* Line classes 0 through 8 represent main rail, local or yard rail, motorway or trunk, primary, secondary, tertiary, unclassified, street or service, and track. Flag values are 1 bridge, 2 tunnel, 4 explicitly one-way, 8 selected unpaved surfaces, 16 narrow gauge or gauge below 1435 mm, and 32 heavy-rail spur, siding, yard or crossover. Reverse one-way geometry is stored in the permitted direction. The regional file retains only classes 0, 2, 3, 4 with a 60 m Douglas–Peucker tolerance. Junctions between retained ways remain fixed.
* `places.tsv` is headerless UTF-8, one record per line, with four tab-separated fields for name, longitude, latitude and place or station type.
* `signals.tsv` is headerless UTF-8 with tab-separated longitude, latitude, railway feature type (signal, level_crossing, station or halt) and name. The name field is empty when unmapped. These records represent point features only.
* `buildings.bin` is a sequence of 16-byte little-endian records. Two signed Int32 values store longitude and latitude in ten-millionths of a degree. Three UInt16 fields give box length and width in decimetres and direction of the long axis in tenths of a degree clockwise from north. The final two bytes are mapped storeys (0 unknown) and category (0 unspecified, 1 residential, 2 industrial or agricultural, 3 commercial, 4 public or civic).
* `buildings.idx` and `urban.idx` are headerless little-endian indices to the corresponding binary files. Each 12-byte entry holds signed Int16 x and y in tenths of a degree, an Int32 absolute byte offset, then an Int32 byte count. Query a cell by rounding longitude times 10 and latitude times 10 down toward negative infinity.
* `urban.bin` records closed-way land-use and water polygons around campaign markets. A record contains UInt8 category (1 water, 2 parks or grass, 3 woodland or scrub, 4 farmland, 5 residential, 6 industrial, 7 commercial, 8 railway grounds, 9 airfield), one reserved zero byte and a UInt16 point count, followed by pointCount pairs of UInt16 u and v. Decode like AFN1 with 10 cells per degree. The last point connects back to the first. The file uses counterclockwise rings in geographic coordinates. Coverage includes each market cell and its eight immediate neighbours.
