"""Resolve self-contact in clipped OSM land-use rings before triangulation."""
from pathlib import Path
import struct
import numpy as np
import shapely
from shapely.ops import triangulate

def shells(geom):
    if geom.is_empty:return
    if geom.geom_type=='Polygon':
        if not geom.interiors:
            yield geom
        else:
            # The district format stores simple rings. Intersect a Delaunay
            # cover with this surface so holes are preserved by the parts.
            for triangle in triangulate(geom):
                for part in shapely.get_parts(shapely.intersection(triangle,geom,grid_size=1)):
                    if part.geom_type=='Polygon' and not part.interiors:yield part
    elif geom.geom_type in ('GeometryCollection','MultiPolygon'):
        for g in geom.geoms:yield from shells(g)

def valid_parts(coords):
    geom=shapely.Polygon(coords)
    if geom.is_valid:
        yield coords if geom.exterior.is_ccw else coords[::-1]
        return
    geom=shapely.set_precision(shapely.make_valid(geom),1)
    for p in shells(geom):
        if p.area<32:continue
        assert p.is_valid and p.bounds[0]>=0 and p.bounds[1]>=0 and max(p.bounds[2:])<=65535
        points=np.array(p.exterior.coords[:-1],dtype='<u2')
        yield points if p.exterior.is_ccw else points[::-1]

def repair(path:Path):
    data=(path/'urban.bin').read_bytes()
    index=(path/'urban.idx').read_bytes()
    out=bytearray()
    keys=bytearray()
    for x,y,offset,size in struct.iter_unpack('<hhii',index):
        start=len(out)
        end=offset+size
        while offset<end:
            kind,flags,count=struct.unpack_from('<BBH',data,offset)
            offset+=4
            coords=np.frombuffer(data,dtype='<u2',offset=offset,count=count*2).reshape(-1,2)
            offset+=4*count
            for part in valid_parts(coords):
                out.extend(struct.pack('<BBH',kind,flags,len(part)))
                out.extend(part.tobytes())
        assert offset==end
        if len(out)>start:keys.extend(struct.pack('<hhii',x,y,start,len(out)-start))
    print('Urban polygon bytes before/after validation',len(data),len(out))
    if data!=out or index!=keys:
        (path/'urban.bin').write_bytes(out)
        (path/'urban.idx').write_bytes(keys)

if __name__=='__main__':
    import sys
    repair(Path(sys.argv[1]))
