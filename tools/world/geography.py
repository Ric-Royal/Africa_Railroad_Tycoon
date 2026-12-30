"""Build political regions, market points and lake geometry in WGS84."""
from pathlib import Path
import json
import math
import unicodedata

BASE=Path(__file__).parent
GEODATA=BASE/'raw'
OUTPUT=BASE.parents[1]/'game'/'data'
COUNTRY_NAMES={'eSwatini':'Eswatini','S. Sudan':'South Sudan','Somaliland':'Somalia',
               'São Tomé and Principe':'São Tomé and Príncipe','W. Sahara':'Western Sahara',
               'Eq. Guinea':'Equatorial Guinea',"Côte d'Ivoire":'Ivory Coast',
               'Dem. Rep. Congo':'DR Congo','Central African Rep.':'Central African Republic'}
GOODS=set("Grain Coffee Tea Cocoa Fruit Oil Fuel Gas Copper Iron Coal Gold Steel Machinery Textiles Fertilizer Fish Timber Cotton Cement Food Electronics Vehicles Chemicals".split())


def feature(name):
    return json.loads((GEODATA/(name+'.geojson')).read_text(encoding='utf-8'))['features']


def readlines(name):
    for raw in (BASE/name).read_text(encoding='utf8').splitlines():
        line = raw.partition('#')[0].strip()
        if not line:continue
        if line.startswith('['):
            group=line[1:-1]
        else:
            yield group, line


def key(text):
    return unicodedata.normalize('NFKD', text).encode('ascii','ignore').decode().lower().replace('-', ' ')


def cities(population=None):
    places={}
    for f in ([] if population is not None else feature('10m_populated_places')):
        props=f['properties']
        if not props.get('POP2020'): continue
        for n in ('NAME','NAME_EN','NAMEASCII'):
            if props.get(n):places[key(props[n])]=props
    result={}
    measured=set()
    for file in ('markets.txt','west_north.txt'):
        for country,row in readlines(file):
            name,x,y,pop,f,goods=row.split('|')
            x,y,pop=float(x),float(y),int(pop)
            p=places.get(key(name))
            if population and name in population:
                pop=population[name]
                measured.add(name)
            elif p and math.hypot(x-p['LONGITUDE'],y-p['LATITUDE'])<.35 and p['POP2020']>0 and .6*pop<p['POP2020']<1.6*pop:
                pop=p['POP2020']
                measured.add(name)
            assert name not in result and set(goods.split())<=GOODS and pop>0,(name,goods,pop)
            result[name]={'name':name,'country':country,'lon':x,'lat':y,'population':pop*1000,'goods':goods.split(),'port':'P' in f,'airport':'A' in f,'rail':False}
    print(len(result),'markets;',len(measured),'using Natural Earth POP2020',flush=True)
    (BASE/'population.txt').write_text('Natural Earth POP2020 urban centres, thousands of people. Other markets use scenario estimates from markets.txt and west_north.txt.\n'+'\n'.join(sorted(measured))+'\n',encoding='utf8')
    return result


def polygons(g):
    if g.geom_type=='Polygon':
        yield g
    elif g.geom_type in ('MultiPolygon','GeometryCollection'):
        for poly in g.geoms:yield from polygons(poly)


def coord(p):
    return [round(v,5) for v in p[:2]]


def world():
    from shapely.geometry import shape
    from shapely import make_valid
    geometry=[]
    for f in feature('50m_admin_0_countries'):
        p=f['properties']
        africa=p['CONTINENT']=='Africa' or p['ISO_A3'] in ('SYC','MUS')
        region=p['NAME']
        region=COUNTRY_NAMES.get(region,region) if africa else 'World · '+region
        for poly in polygons(make_valid(shape(f['geometry']))):
            if poly.bounds[3]<-65:continue
            if poly.area < (.0015 if africa else .11):continue
            smooth=poly.simplify(.011 if africa else .07)
            geometry.append((smooth.area,region,smooth))
    for f in feature('50m_lakes'):
        for poly in polygons(make_valid(shape(f['geometry']))):
            x,y=poly.centroid.coords[0]
            if not (-22<x<56 and -36<y<38 and poly.area>.018):continue
            geometry.append((-1,'Lake',poly.simplify(.009)))
    return [{'country':region,'points':[coord(p) for p in shape.exterior.coords[:-1]]} for a,region,shape in sorted(geometry,key=lambda t:-t[0])]


if __name__=='__main__':
    c=cities()
    shapes=world()
    print(len(shapes),sum(len(s['points']) for s in shapes))
    print(set(x['country'] for x in c.values() if not x['country'].startswith('World'))-set(s['country'] for s in shapes))
    print('Ports:',[n for n,x in c.items() if x['port']])
    for m,row in readlines('services.txt'):
        for x in row.split(' > '):
            if x not in c:print('Unknown stop', x)
            elif m=='Air' and not c[x]['airport']:print('Missing airport',x)
    (BASE/'raw'/'shapes.json').write_text(json.dumps(shapes,ensure_ascii=False,separators=(',',':')),encoding='utf8')
