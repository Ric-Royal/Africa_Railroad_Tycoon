"""Offline African elevation and land use. Data sources in game/data/GROUND.txt."""
from pathlib import Path
import json,sys,concurrent.futures,gzip,subprocess
root=Path(__file__).resolve().parents[2]
cache=root/'.build'/'ground'
cache.mkdir(exist_ok=True,parents=True)
sys.path.insert(0,str(cache/'lib'))
data=root/'game'/'data'
def tag(x,y):
    return f"{'N' if y>=0 else 'S'}{abs(y):02}{'E' if x>=0 else 'W'}{abs(x):03}.earth_relief_01m_g.jp2"
def get(url,target):
    p=cache/target
    if p.exists() and p.stat().st_size>20000:return
    subprocess.run(['curl.exe','--fail','-sSL','--retry','3','--max-time','600',url,'-o',str(p)+'.part'],check=True)
    Path(str(p)+'.part').replace(p)
def tile(pos):
    f=tag(*pos)
    get('https://oceania.generic-mapping-tools.org/server/earth/earth_relief/earth_relief_01m_g/'+f,f)
tiles=[(x,y) for y in (-60,-30,0,30) for x in (-30,0,30,60)]
if '--fetch' in sys.argv:
    with concurrent.futures.ThreadPoolExecutor(max_workers=5) as pool:list(pool.map(tile,tiles))
    if '--tiles' in sys.argv:sys.exit()
    get('https://data.naturalcapitalalliance.stanford.edu/download/global/esa_CCI/ESA-CCI-LULC-300m-P1Y-2020-v2.1.1.tif','lulc.tif')
    get(json.loads((Path(__file__).parent/'downloads.json').read_text())['ne_50m_rivers_lake_centerlines.geojson']['url'],'rivers.geojson')
import rasterio as rio
from rasterio.features import rasterize
import numpy as np, struct
from scipy.ndimage import binary_dilation
w,h=5701,4801
heights=np.zeros((h,w),np.int16)
for x,y in tiles:
    left,top=(x+30)*60,(10-y)*60
    with rio.open(cache/tag(x,y)) as src:
        assert (src.width,src.height)==(1801,1801) and abs(src.transform.c-x)<.01
        z=src.read(1)
        i,j=max(-top,0),max(-left,0)
        piece=heights[max(0,top):top+1801,max(0,left):left+1801]
        piece[:]=np.rint(z[i:i+len(piece),j:j+piece.shape[1]]*.5)
assert 1450<heights[2477,4009]<2200
print('Height range',heights.min(),heights.max(),flush=True)
features=json.loads((cache/'rivers.geojson').read_bytes())['features']
rivers=rasterize([(s['geometry'],1) for s in features if s['properties']['featurecla']=='River'],out_shape=(h,w),dtype='uint8',transform=rio.Affine(1/60,0,-30-1/120,0,-1/60,40+1/120))
# Class indices shared by Survey.cs and local landscape generation.
table=np.zeros(256,'u1')
for idx,codes in enumerate([[],[10,11,12,20,30],[40,100,110],[50,60,61,62,70,71,72,80,81,82,90],[120,121,122],[130,140],[150,151,152,153],[160,170,180],[190],[200,201,202],[210],[220]]):
    table[codes]=idx
land=np.empty((h,w),'u1')
with rio.open(cache/'lulc.tif') as src,open(data/'cover.bin','wb') as out:
    assert src.width==129600 and src.height==64800
    # The byte ranges index the 95x80 one-degree tiles, NW to SE.
    offsets=[]
    out.write(b'ABR1'+bytes(4*(95*80+1)))
    for lat in range(80):
        row=table[src.read(1,window=rio.windows.Window(150*360,(50+lat)*360,95*360,360))]
        for lon in range(95):
            v=row[:,lon*360:(lon+1)*360]
            p=np.pad(v,((3,3),(3,3)),mode='edge').reshape(61,6,61,6)
            cells=v[::6,::6]
            # Keep narrow urban and wetland strips if they occupy a third of the sample.
            q=cells.copy()
            for k in (7,8,10):
                q[(p==k).sum(axis=(1,3))[:60,:60]>=12]=k
            land[lat*60:lat*60+60,lon*60:lon*60+60]=q
            offsets.append(out.tell())
            out.write(gzip.compress(v.tobytes(),compresslevel=3,mtime=0))
    offsets.append(out.tell())
    out.seek(4);out.write(struct.pack('<%dI'%len(offsets),*offsets))
land[-1]=land[-2];land[:,-1]=land[:,-2]
assert land[2477,4009]==8 and land[2460,3780]==10
# Store submerged cells at sea level unless the water surface is elevated.
heights[(land==10)&(heights<0)]=0
heights[(land!=10)&(heights<0)&binary_dilation(land==10,iterations=2)]=0
result=np.empty((h,w),dtype=[('z','<i2'),('land','u1')])
result['z']=heights
result['land']=land+128*rivers
(data/'ground.bin').write_bytes(gzip.compress(result.tobytes(),compresslevel=4,mtime=0))
print('Ground classes',np.bincount(land.ravel()),'tile file',offsets[-1], 'relief',(data/'ground.bin').stat().st_size)
