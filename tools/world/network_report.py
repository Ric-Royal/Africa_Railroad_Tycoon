"""Validate the game data and publish the OSM source and coverage notes."""
from collections import Counter,defaultdict
from datetime import UTC,datetime
from pathlib import Path
import argparse
import hashlib
import json
import math
import struct
import numpy as np

parser=argparse.ArgumentParser()
parser.add_argument('archive',type=Path)
parser.add_argument('directory',type=Path)
parser.add_argument('--sample',action='store_true',help='Validate a regional test extract without publishing the release notes.')
args=parser.parse_args()
out=args.directory
if not args.sample and (args.archive.stat().st_size!=3724136474 or args.archive.name!='africa-200101.osm.pbf'):
    raise ValueError('Use the pinned continental archive')
base=Path(__file__).resolve().parents[2]/'game'/'data'
world=json.loads((base/'world.json').read_text(encoding='utf8'))
source=json.loads((out/'source.json').read_text(encoding='utf8'))
audit=json.loads((out/'audit.json').read_text(encoding='utf8'))

def digest(path):
    with path.open('rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()

def instant(value):
    stamp=datetime.fromtimestamp(value,UTC)
    assert stamp.year==2020 and stamp.month==1 and stamp.day==1,stamp
    return stamp.strftime('%d %B %Y, %H:%M:%S UTC')

markets=[c for c in world['cities'] if not c['country'].startswith('World')]
assert len(markets)==252
grid=defaultdict(list)
for city in markets:
    lon,lat=city['lon'],city['lat']
    x=math.floor(lon*10)
    y=math.floor(lat*10)
    for a in range(x-1,x+2):
        for b in range(y-1,y+2):
            grid[a,b].append((city['name'],lon,lat,111320*math.cos(math.radians(lat))))

def nearby(lon,lat,counts):
    found=False
    for name,x,y,scale in grid.get((math.floor(lon*10),math.floor(lat*10)),()):
        if ((lon-x)*scale)**2+((lat-y)*111320)**2<=7000**2:
            counts[name]+=1
            found=True
    return found

labels,places,stations,markers=Counter(),Counter(),Counter(),Counter()
with (out/'places.tsv').open('rt',encoding='utf8') as f:
    for row in f:
        name,x,y,kind=row.rstrip('\n').split('\t')
        x,y=float(x),float(y)
        assert name and -180<x<180 and -90<y<90
        assert kind in ('station','halt','city','town','village','suburb','hamlet')
        labels[kind]+=1
        nearby(x,y,stations if kind in ('station','halt') else places)

with (out/'signals.tsv').open('rt',encoding='utf8') as f:
    for row in f:
        x,y,kind,name=row.rstrip('\n').split('\t')
        assert -180<float(x)<180 and -90<float(y)<90
        assert kind in ('signal','level_crossing','station','halt')
        markers[kind]+=1

def index(name):
    data=(out/(name+'.idx')).read_bytes()
    pos=0
    for x,y,offset,size in struct.iter_unpack('<hhii',data):
        assert -1800<=x<1800 and -900<=y<900
        assert offset==pos and size>0
        pos+=size
        yield x,y,offset,size
    assert pos==(out/(name+'.bin')).stat().st_size

def inspect_buildings():
    buildings=Counter()
    dtype=np.dtype([('x','<i4'),('y','<i4'),('l','<u2'),('w','<u2'),('b','<u2'),('n','u1'),('c','u1')])
    data=np.memmap(out/'buildings.bin',mode='r',dtype=dtype)
    groups=np.zeros(5,dtype=np.int64)
    levels=0
    for i in range(0,len(data),500000):
        p=data[i:i+500000]
        assert np.all((12<=p['w'])&(p['w']<=p['l'])&(p['l']<=10000)&(p['b']<1800)&(p['c']<=4))
        levels+=np.count_nonzero(p['n'])
        groups+=np.bincount(p['c'],minlength=5)
    tiles=0
    for x,y,offset,size in index('buildings'):
        assert size%16==0
        tiles+=1
        p=data[offset//16:(offset+size)//16]
        assert np.all(p['x']//1000000==x) and np.all(p['y']//1000000==y)
        for name,u,v,scale in grid.get((x,y),()):
            n=np.count_nonzero(((p['x']/1e7-u)*scale)**2+((p['y']/1e7-v)*111320)**2<=7000**2)
            if n:buildings[name]+=int(n)
    return buildings,groups,levels,tiles

def inspect_urban():
    polygons=Counter()
    data=(out/'urban.bin').read_bytes()
    assert len(data)<100000000
    for x,y,offset,size in index('urban'):
        end=offset+size
        while offset<end:
            k,flags,n=struct.unpack_from('<BBH',data,offset)
            assert 1<=k<=9 and flags==0 and n>=3
            offset+=4
            assert data[offset:offset+4]!=data[offset+n*4-4:offset+n*4]
            polygons[k]+=1
            offset+=4*n
        assert offset==end
    return polygons

buildings,groups,levels,building_tiles=inspect_buildings()
polygons=inspect_urban()

counts=source['counts']
for layer,file in [('detail','network.bin'),('regional','network_main.bin')]:
    data=audit[layer]
    expected=8+12*data['tiles']+4*(sum(data['lines'])+sum(data['points']))
    assert expected==(out/file).stat().st_size

if args.sample:
    print('Sample validated',sum(counts),'ways,',sum(labels.values()),'labels,',sum(groups),'buildings,',sum(polygons.values()),'polygon parts.')
    raise SystemExit

names=['Main railway','Yard, siding or local rail','Motorway or trunk','Primary','Secondary',
       'Tertiary','Unclassified or road','Residential, service or living street','Track']
record_names=('Ordinary or unspecified','Residential','Industrial or agricultural','Commercial','Public or civic')
detail=audit['detail']
regional=audit['regional']
lines=[f"""AFRICA BY RAIL
==============
January 2020 transport and neighbourhood archive

Map data © OpenStreetMap contributors.
https://www.openstreetmap.org/copyright

The accompanying network.bin, network_main.bin, places.tsv, signals.tsv,
buildings.bin, buildings.idx, urban.bin and urban.idx are derived databases
distributed under the Open Database License (ODbL) 1.0.
Keep this attribution, licence and access to the data when redistributing.
https://opendatacommons.org/licenses/odbl/1-0/

Geofabrik, Africa historical extract dated 1 January 2020
https://download.geofabrik.de/africa/
https://download.geofabrik.de/africa/africa-200101.osm.pbf
Source SHA-256
{digest(args.archive)}

The source includes {source['nodes']:,} nodes and {source['ways']:,} ways.
Latest node edit read from the archive was {instant(source['latestNode'])}.
Latest way edit read from the archive was {instant(source['latestWay'])}.
These are dates of edits to the map. A route may have opened earlier or later.

What appears on the map
-----------------------
The historical atlas includes mapped road and railway centrelines. OSM
coverage varies between cities and countries. The archive can omit roads,
contain obsolete paths or have gaps at borders. It can also include private,
seasonal and restricted routes. A mapped route carries no guarantee of
service, safety, cargo access or physical condition. The simulation defines
freight services, capacities, operating rights and tariffs separately.

The detailed map has {detail['tiles']:,} occupied tiles, {sum(detail['lines']):,} line parts
and {sum(detail['points']):,} vertices. It uses quarter-degree tiles and rounds
positions within each tile to approximately 0.42 m at the equator. The
source coordinates may be less accurate. A way crossing a tile boundary
is cut there. Vertices that round to the same point in sequence are merged.
Selected ways with a missing referenced point were skipped ({source['missing']:,}).

The regional map retains main railway lines and motorway, trunk, primary
and secondary roads, including connecting ramps. Bends are simplified
at 60 m tolerance while retaining shared nodes in these classes. It has
{regional['tiles']:,} occupied tiles, {sum(regional['lines']):,} line parts and {sum(regional['points']):,} vertices.

Roads primarily intended for walking or cycling, proposed or construction
lines and abandoned rail tags are excluded. Local rail includes light rail,
tram, subway and monorail. Short rail connections include spurs, crossovers
and yard tracks. The database records explicit bridge, tunnel, one-way
and selected unpaved surface tags. Missing tags indicate uncertainty.
Turn restrictions and service schedules are outside this atlas.

Transport category                     Source ways    Tiled parts"""]
for name,count,parts in zip(names,counts,detail['lines']):
    lines.append(f'{name:38}{count:12,}{parts:15,}')
lines.append(f"""
Settlement labels and buildings
-------------------------------
There are {sum(labels.values()):,} named features. Names use English where mapped
and the local OSM name otherwise. Settlement points include suburbs.
Station and halt features can include a point and a separately mapped
station area. The latter uses the mean of its vertices.
""")
for name,n in sorted(labels.items()):lines.append(f'{name:32}{n:12,}')
lines.append("""
Rail point markers include unnamed features. Named stations or halts
can also appear in the settlement labels. Mapped signals and crossings
do not indicate live dispatch conditions.
""")
for name,n in sorted(markers.items()):lines.append(f'{name:32}{n:12,}')
lines.append(f"""
There are {sum(groups):,} building records across {building_tiles:,} occupied 0.1-degree
cells in the Africa extract. {len(buildings)} of 252 African market centres
have records within approximately 7 km of their scenario point.
Each record approximates a mapped closed building outline by
a box aligned with its longest edge. Very small, large or non-closed
outlines and relation-only footprints are excluded. Of these records,
{levels:,} specify their level count. Where the map lacks detail, the game
can estimate heights and add scenery. An empty count indicates a gap
in the sample. It does not establish that a site was uninhabited.
""")
for n,name in enumerate(record_names):lines.append(f'{name:32}{groups[n]:12,}')
lines.append(f"""
There are {sum(polygons.values()):,} land and water polygon parts in the 0.1-degree
cells of the market centres and up to eight adjacent cells around each.
Only simple closed ways are included. Features drawn as relations can
be missing. Where land use overlaps, areas may represent multiple uses.
This local layer supplements the game's regional land cover map.
""")
for n,name in enumerate(('Water','Parks or grass','Woods and scrub','Agricultural','Residential',
                        'Industrial or quarry','Commercial','Rail grounds','Aerodrome or apron'),1):
    lines.append(f'{name:32}{polygons[n]:12,}')
lines.append("""
Market coverage within approximately 7 km of each scenario point
----------------------------------------------------------------
Overlapping circles may count a feature more than once. Rail labels
include named halts and stations. Place labels cover other localities.

Country\tMarket\tBuildings\tPlace labels\tRail labels""")
for c in sorted(markets,key=lambda city:(city['country'],city['name'])):
    n=c['name']
    lines.append(f"{c['country']}\t{n}\t{buildings[n]}\t{places[n]}\t{stations[n]}")
lines.append("""
SHA-256 checksums for the shipped databases
------------------------------------------""")
for file in ('network.bin','network_main.bin','places.tsv','signals.tsv','buildings.bin','buildings.idx','urban.bin','urban.idx'):
    lines.append(f'{digest(out/file)}  {file}')
(out/'NETWORK.txt').write_text('\n'.join(lines)+'\n',encoding='utf8',newline='\n')
print('Verified',sum(counts),'ways,',sum(labels.values()),'labels,',sum(groups),'buildings,',len(buildings),'markets with buildings.')
