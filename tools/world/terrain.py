"""Compile the engineering grid for Africa, using local cached topography."""
from pathlib import Path
import json, sys, gzip, hashlib
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import map_coordinates, distance_transform_edt
from geography import BASE, GEODATA, OUTPUT

W,H=1141,961
def pixel(pt):
    return round((pt[0]+30)*12), round((40-pt[1])*12)


def create_base():
    sys.path.insert(0,str(GEODATA/'deps'))
    import h5py
    with h5py.File(GEODATA/'earth_relief_06m_g.grd') as src:
        z=src['z']
        assert (src['lon'][0],src['lat'][0])==(-180.,-90.) and z.shape==(1801,3601)
        crop=z[500:1301,1500:2451]
        assert z.attrs['_FillValue'][0] not in crop
        meters=crop.astype(float)*float(z.attrs['scale_factor'][0])
    # The source has ascending latitude. The game stores northernmost row first.
    yy,xx=np.mgrid[800:0:961j,0:950:1141j]
    grid=np.rint(map_coordinates(meters,[yy,xx],order=1)).astype('<i2')
    river=Image.new('L',(W,H),0)
    pen=ImageDraw.Draw(river)
    features=json.loads((GEODATA/'ne_50m_rivers_lake_centerlines.geojson').read_bytes())['features']
    for f in features:
        if f['properties']['featurecla']!='River':continue
        geom=f['geometry']
        paths=[geom['coordinates']] if geom['type']=='LineString' else geom['coordinates']
        for path in paths:
            pen.line([pixel(pt) for pt in path],fill=4,width=1)
    return grid.tobytes()+river.tobytes()


def build():
    source=BASE/'relief.gz'
    if '--refresh' in sys.argv:
        source.write_bytes(gzip.compress(create_base(),mtime=0))
    raw=gzip.decompress(source.read_bytes())
    assert len(raw)==W*H*3
    elevation=np.frombuffer(raw,dtype='<i2',count=W*H).reshape(H,W).copy()
    rivers=np.frombuffer(raw,dtype=np.uint8,offset=W*H*2).reshape(H,W)
    mask=Image.new('L',(W,H),1)
    pen=ImageDraw.Draw(mask)
    for feature in json.loads((OUTPUT/'world.json').read_bytes())['shapes']:
        pen.polygon([pixel(pt) for pt in feature['points']],fill=2 if feature['country']=='Lake' else 0)
    flags=np.array(mask)
    flags[flags==0]|=rivers[flags==0]
    # Remove a smoothed offshore depth on a land-labelled coastal node.
    # Keep real inland below-sea-level depressions such as Qattara.
    coastal=(distance_transform_edt(flags!=1)<=2.3)&(flags!=1)
    elevation[coastal & (elevation<0)]=0
    result=np.empty((H,W),dtype=[('elev','<i2'),('flags','u1')])
    result['elev']=elevation
    result['flags']=flags
    for lon,lat,label in [(36.82,-1.29,'Nairobi'),(38.76,9.03,'Addis'),(33.08,-1,'Lake Victoria'),(-12,-12,'ocean'),(28.05,-26.20,'Johannesburg'),(18.46,4.4,'Bangui'),(32.56,15.6,'Khartoum')]:
        x,y=pixel((lon,lat))
        print(label,x,y,result[y,x])
    assert 1300<result['elev'][495,802]<2150
    assert result['flags'][624,216]==1
    assert result['flags'][492,757]==2
    assert result['flags'][293,751]==4
    print('Elevation min/max',elevation.min(),elevation.max(),'mask counts',np.bincount(flags.ravel()))
    out=OUTPUT/'terrain.bin'
    binary=result.tobytes()
    assert len(binary)==W*H*3
    if '--check' in sys.argv:
        assert binary==out.read_bytes()
    else:
        out.write_bytes(binary)
    print(len(binary),hashlib.sha256(binary).hexdigest())


if __name__=='__main__':build()
