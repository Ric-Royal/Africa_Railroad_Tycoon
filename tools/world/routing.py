"""Compile historical line geometry from Natural Earth and regional OSM archives."""
from pathlib import Path
import math
import sys
import json
from collections import defaultdict
from functools import lru_cache

import networkx as nx
from scipy.spatial import cKDTree
from shapely.geometry import LineString

RAW = Path(__file__).with_name('raw')
sys.path.insert(0, str(RAW / 'deps'))
SECTIONS = {'kenya': {'Kenya'}, 'ghana': {'Ghana'}, 'morocco': {'Morocco','Western Sahara'},
            'namibia': {'Namibia'}, 'senegal-and-gambia': {'Senegal','Gambia'}, 'uganda': {'Uganda'}}


def compile_osm(area):
    """Retain freight-capable major roads and railway main tracks."""
    import osmium
    file = RAW / (area+'-200101.osm.pbf')
    cache = RAW / (area+'.routes.json')
    if not file.is_file() or file.stat().st_size == 0 or cache.exists():
        return
    print('Compiling', file.name, flush=True)
    tags = [('highway', name) for name in ('motorway','trunk','primary','secondary','motorway_link','trunk_link','primary_link','secondary_link')]
    tags.append(('railway', 'rail'))
    reader = osmium.FileProcessor(file).with_locations().with_filter(osmium.filter.EntityFilter(osmium.osm.WAY)).with_filter(osmium.filter.TagFilter(*tags))
    lines = defaultdict(list)
    for way in reader:
        if way.tags.get('access') == 'no' or way.tags.get('service') in ('yard','spur','siding'):
            continue
        route = 'Rail' if way.tags.get('railway') == 'rail' else 'Road'
        points = [(round(n.lon,5),round(n.lat,5)) for n in way.nodes if n.location.valid()]
        if len(points) >= 2:
            lines[route].append(list(LineString(points).simplify(.00065).coords))
    print(area, {k:len(v) for k,v in lines.items()}, flush=True)
    cache.write_text(json.dumps(lines,separators=(',',':')),encoding='utf8')


def natural(mode):
    import shapefile
    reader = shapefile.Reader(str(RAW/('roads.zip' if mode == 'Road' else 'railroads.zip')))
    for part in reader.iterShapeRecords(bbox=(-26,-36,53,38)):
        if part.record.continent != 'Africa': continue
        s = part.shape
        cuts = list(s.parts)+[len(s.points)]
        for i,j in zip(cuts,cuts[1:]):
            if j-i > 1:
                yield [(round(lon,5), round(lat,5)) for lon,lat in s.points[i:j]]


def distance(a,b):
    return math.hypot((a[0]-b[0])*math.cos(math.radians((a[1]+b[1])/2)), a[1]-b[1])


@lru_cache(maxsize=4)
def graph(area,mode):
    if area == 'NE':
        source = natural(mode)
    else:
        lines=json.loads((RAW / (area+'.routes.json')).read_text(encoding='utf8'))
        source=([tuple(p) for p in line] for line in lines.get(mode,[]))
    g = nx.Graph()
    for line in source:
        if len(line) < 2: continue
        for a,b in zip(line,line[1:]):
            if a!=b:
                g.add_edge(a,b,weight=distance(a,b))
    nodes = list(g)
    if not nodes:
        return None
    tree = cKDTree(nodes)
    leaves = [n for n in nodes if g.degree(n)==1]
    # Bridge minor gaps from digitisation and local station yards.
    reach = (.040 if mode=='Rail' else .020) if area=='NE' else .006
    if leaves:
        for n,near in zip(leaves,tree.query_ball_point(leaves,reach)):
            for idx in near:
                other=nodes[idx]
                if n!=other and not g.has_edge(n,other): g.add_edge(n,other,weight=distance(n,other)*2)
    comps = {n:id for id,group in enumerate(nx.connected_components(g)) for n in group}
    return g,tree,nodes,comps


def path(area,mode,a,b):
    data = graph(area,mode)
    if data is None: return None
    g,tree,nodes,comps = data
    def nearby(pt):
        dists,inds = tree.query(pt, k=min(150, len(nodes)),distance_upper_bound=.22)
        options = {}
        for d,idx in zip(dists, inds):
            if not math.isfinite(d):break
            node = nodes[idx]
            options.setdefault(comps[node], (d,node))
        return options
    starts, ends = nearby(a), nearby(b)
    common = starts.keys() & ends.keys()
    if not common:return None
    region = min(common,key=lambda x:starts[x][0]+ends[x][0])
    start,end=starts[region][1],ends[region][1]
    points=nx.astar_path(g,start,end,heuristic=lambda p,q:distance(p,q)*.97,weight='weight')
    detour = sum(distance(p,q) for p,q in zip(points,points[1:]))
    if detour>distance(a,b)*1.9+.25:
        return None
    return list(LineString([a]+points+[b]).simplify(.006 if area!='NE' else .011).coords)[1:-1]


if __name__=='__main__':
    for area in SECTIONS:compile_osm(area)
