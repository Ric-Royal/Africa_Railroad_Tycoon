"""Build game/data/world.json using local sources. See README for acquisition."""
from collections import Counter
import argparse
import gzip
import sys
import json
import math
import networkx as nx
from geography import BASE,GEODATA,OUTPUT,cities,world,coord,readlines,GOODS

sys.stdout.reconfigure(encoding='utf-8')


def manual(c):
    bend={}
    for mode,line in readlines('curves.txt'):
        names=line.split(' > ')
        points=[tuple(map(float,v.split(','))) for v in names[1:-1]]
        assert names[0] in c and names[-1] in c,line
        bend[mode,names[0],names[-1]]=points
        bend[mode,names[-1],names[0]]=points[::-1]
    return bend


def land(c,alignments):
    used=set()
    links=[]
    names=[]
    for mode,line in readlines('services.txt'):
        assert mode in ['Rail','Road','Pipe','Air']
        stops=line.split(' > ')
        for a,b in zip(stops,stops[1:]):
            assert a in c and b in c and a!=b,line
            key=(mode,)+tuple(sorted([a,b]))
            if key in used:continue
            used.add(key)
            if mode=='Rail':c[a]['rail']=c[b]['rail']=True
            if mode=='Air':assert c[a]['airport'] and c[b]['airport'],line
            links.append(dict(a=a,b=b,mode=mode,via=[]))
            names.append('straight')
    lookup={(link['mode'],link['a'],link['b']):i for i,link in enumerate(links)}
    for k,values in manual(c).items():
        if k in lookup:
            i=lookup[k]
            links[i]['via']=[coord(pt) for pt in values]
            names[i]='manual'
    if alignments is not None:
        for m,a,b,source,via in alignments:
            i=lookup.get((m,a,b))
            if i is not None and names[i]=='straight':
                links[i]['via']=via
                names[i]=source
    else:
        from routing import path,SECTIONS
        for section in list(SECTIONS)+['NE']:
            if section!='NE' and not (GEODATA/(section+'.routes.json')).is_file(): continue
            for mode in ['Rail','Road']:
                for i,link in enumerate(links):
                    if mode!=link['mode'] or names[i]!='straight':continue
                    a,b=link['a'],link['b']
                    if section!='NE' and ({c[n]['country'] for n in [a,b]}-SECTIONS[section]): continue
                    points=[(c[n]['lon'],c[n]['lat']) for n in [a,b]]
                    via=path(section,mode,*points)
                    if via is not None:
                        link['via']=[coord(pt) for pt in via]
                        names[i]=section
    print('alignment sources',Counter(names),flush=True)
    (BASE/'sources.tsv').write_text('mode\tfrom\tto\tgeometry\n'+''.join(f"{l['mode']}\t{l['a']}\t{l['b']}\t{n}\n" for l,n in zip(links,names)),encoding='utf8')
    return links,names


def sea(c):
    g=nx.Graph()
    geo={n:(p['lon'],p['lat']) for n,p in c.items() if p['port']}
    services=[]
    for section,line in readlines('sea.txt'):
        if section=='Anchors':
            name,x,y=line.split()
            assert name not in geo,name
            geo[name]=(float(x),float(y))
        elif section=='Lanes':
            stops=line.split(' > ')
            for a,b in zip(stops,stops[1:]):
                assert a in geo and b in geo,(a,b)
                x,y=geo[a]
                X,Y=geo[b]
                g.add_edge(a,b,weight=math.hypot((X-x)*math.cos(math.radians((Y+y)/2)),Y-y))
        elif section=='Services':
            stops=line.split(' > ')
            for a,b in zip(stops,stops[1:]):
                assert a in c and b in c and c[a]['port'] and c[b]['port'],(a,b)
                if (a,b) not in services and (b,a) not in services:
                    services.append((a,b))
    used=set()
    links=[]
    for a,b in services:
        via=nx.shortest_path(g,a,b,weight='weight')[1:-1]
        assert not any(p in c for p in via),(a,b,via)
        links.append(dict(a=a,b=b,mode='Sea',via=[coord(geo[p]) for p in via]))
        used.update((a,b))
    print('Unserved ports:', [n for n,p in c.items() if p['port'] and n not in used])
    return links


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--refresh',action='store_true',help='Rebuild the cached alignments from local archived source files.')
    parser.add_argument('--check',action='store_true',help='Verify bit-exact output without writing game files.')
    args=parser.parse_args()
    cache=BASE/'base.json.gz'
    if args.refresh:
        from routing import SECTIONS,compile_osm
        from fetch import acquire
        acquire(offline=True)
        for area in SECTIONS:compile_osm(area)
        c=cities()
        links,names=land(c,None)
        shapes=world()
        measured=set((BASE/'population.txt').read_text(encoding='utf8').splitlines()[1:])
        population={n:c[n]['population']//1000 for n in c if n in measured}
        alignments=[[l['mode'],l['a'],l['b'],src,l['via']] for l,src in zip(links,names) if src not in ('manual','straight')]
        catalog=dict(shapes=shapes,population=population,alignments=alignments)
        if not args.check:
            cache.write_bytes(gzip.compress(json.dumps(catalog,ensure_ascii=False,separators=(',',':')).encode('utf8'),mtime=0))
    else:
        catalog=json.loads(gzip.decompress(cache.read_bytes()))
        c=cities(catalog['population'])
        links,names=land(c,catalog['alignments'])
        shapes=catalog['shapes']
    links.extend(sea(c))
    assert {p['country'] for p in c.values() if not p['country'].startswith('World')}=={p['country'] for p in shapes if not p['country'].startswith('World') and p['country']!='Lake'}
    assert set().union(*(set(p['goods']) for p in c.values()))==GOODS
    network=nx.Graph()
    network.add_nodes_from(c)
    network.add_edges_from((l['a'],l['b']) for l in links)
    print('Components:',[sorted(s) if len(s)<30 else len(s) for s in nx.connected_components(network)])
    assert nx.is_connected(network)
    print('Link counts:',Counter(l['mode'] for l in links))
    data=dict(cities=list(c.values()),links=links,shapes=shapes)
    out=OUTPUT/'world.json'
    result=json.dumps(data,ensure_ascii=False,separators=(',',':')).encode('utf8')
    if args.check:
        if result!=out.read_bytes():sys.exit('Mismatch with '+str(out))
        print('Identical to '+str(out))
        sys.exit()
    tmp=out.with_suffix('.tmp')
    tmp.write_bytes(result)
    tmp.replace(out)
    print(out.stat().st_size,'bytes')
