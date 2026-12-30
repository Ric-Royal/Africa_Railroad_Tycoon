"""Download the 1 January 2020 Geofabrik Africa archive, resuming partial transfers."""
import argparse
from pathlib import Path
import time, urllib.request, hashlib

URL='https://download.geofabrik.de/africa/africa-200101.osm.pbf'
SIZE=3724136474
SHA256='e4b202b619078dae62750f5209f983ad3223da2c9a4721d729cd9f146fd617c3'
opts=argparse.ArgumentParser()
opts.add_argument('folder',type=Path)
args=opts.parse_args()
out=args.folder
out.mkdir(parents=True,exist_ok=True)

def fetch(part):
    for retry in range(8):
        pos=part.stat().st_size if part.exists() else 0
        if pos==SIZE:return
        if pos>SIZE:raise ValueError('Archive too large')
        try:
            request=urllib.request.Request(URL,headers={'Range':f'bytes={pos}-'} if pos else {})
            with urllib.request.urlopen(request,timeout=100) as r, part.open('ab') as f:
                if pos and (r.status!=206 or r.headers['Content-Range']!=f'bytes {pos}-{SIZE-1}/{SIZE}'):
                    raise ValueError(f'Unexpected response {r.status} {r.headers}')
                if int(r.headers['Content-Length'])!=SIZE-pos:raise ValueError('Archive changed')
                print(f'Resuming at {pos} bytes',time.ctime(),flush=True)
                then=time.monotonic()
                while b:=r.read(65536):
                    f.write(b)
                    if time.monotonic()-then>60:
                        print(f.tell(),'bytes',time.ctime(),flush=True)
                        then=time.monotonic()
            if part.stat().st_size==SIZE:return
        except OSError as error:
            print(error,flush=True)
            time.sleep(5*2**retry)
    raise OSError('Download incomplete. Resume later.')

complete=out/'africa-200101.osm.pbf'
fetch(complete)
with complete.open('rb') as f:
    actual=hashlib.file_digest(f,'sha256').hexdigest()
    print('Archive SHA256',actual,flush=True)
    if actual!=SHA256:raise ValueError('Geofabrik archive differs from the pinned release.')
