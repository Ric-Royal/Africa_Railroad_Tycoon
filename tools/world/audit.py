"""Check graph continuity, data schema and land/sea crossings after compilation."""
import sys
from geography import OUTPUT, GOODS
import json
from shapely.geometry import Polygon, LineString, Point
import networkx as nx
from shapely.strtree import STRtree
from collections import Counter
sys.stdout.reconfigure(encoding='utf8')
data=json.loads((OUTPUT/'world.json').read_text(encoding='utf8'))
land=[Polygon(s['points']).buffer(0) for s in data['shapes'] if s['country']!='Lake']
lakes=[Polygon(s['points']).buffer(0) for s in data['shapes'] if s['country']=='Lake']
tree=STRtree(land)
treewater=STRtree(lakes)
c={p['name']:p for p in data['cities']}
g=nx.Graph()
g.add_nodes_from(c)
seen=set()
issues=[]
for i,l in enumerate(data['links']):
    a,b,mode=l['a'],l['b'],l['mode']
    assert a in c and b in c and a!=b
    key=(mode,)+tuple(sorted([a,b]))
    assert key not in seen,key
    seen.add(key)
    g.add_edge(a,b)
    assert all(len(coords)==2 and -180<=coords[0]<=180 and -90<=coords[1]<=90 for coords in l['via'])
    points=[(c[a]['lon'],c[a]['lat'])]+l['via']+[(c[b]['lon'],c[b]['lat'])]
    route=LineString(points)
    assert route.length>.01 and all(t!=s for t,s in zip(map(tuple,points),map(tuple,points[1:]))), (a,b)
    if mode=='Sea':
        assert c[a]['port'] and c[b]['port']
        pieces=[route.intersection(land[j]) for j in tree.query(route)]
        length=sum(p.length for p in pieces)
        if length>.135: issues.append((round(length,3),mode,a,b,[(round(p.centroid.x,2),round(p.centroid.y,2)) for p in pieces if p.length>.1]))
    if mode in ('Rail','Road'):
        if mode=='Rail':assert c[a]['rail'] and c[b]['rail']
        pieces=[route.intersection(lakes[j]) for j in treewater.query(route)]
        length=sum(p.length for p in pieces)
        if length>.06:issues.append((round(length,3),mode,a,b,'Lake'))
        check=route
        for j in tree.query(route):check=check.difference(land[j])
        if check.length>.12:issues.append((round(check.length,3),mode,a,b,'Ocean'))
    if mode=='Air': assert c[a]['airport'] and c[b]['airport']
for issue in sorted(issues,reverse=True):print(*issue)
print('Shapes',len(data['shapes']), 'circulation',Counter(l['mode'] for l in data['links']))
print('Total sites',len(c),'ports',sum(p['port'] for p in c.values()),'airports',sum(p['airport'] for p in c.values()),'rail depots',sum(p['rail'] for p in c.values()))
print('Countries with no highway', sorted({x['country'] for x in c.values() if not x['country'].startswith('World')} - {c[l[k]]['country'] for l in data['links'] if l['mode']=='Road' for k in ('a','b')}))
print('Cities with a single connection:',[n for n in g if g.degree(n)==1])
assert len(c)==len(data['cities'])
assert set().union(*(set(p['goods']) for p in c.values()))==GOODS
assert nx.is_connected(g)
