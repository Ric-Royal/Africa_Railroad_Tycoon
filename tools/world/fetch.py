"""Optionally obtain the source geography needed for a from-source refresh."""
import hashlib
import json
import shutil
import urllib.request
from pathlib import Path


def sha256(file):
    with file.open('rb') as stream:
        return hashlib.file_digest(stream,'sha256').hexdigest()


def acquire(offline=False):
    dest=Path(__file__).parent/'raw'
    files=json.loads((dest.parent/'downloads.json').read_text(encoding='utf8'))
    dest.mkdir(exist_ok=True)
    for name,meta in files.items():
        path=dest/name
        if not path.is_file():
            if offline:
                raise FileNotFoundError(f'{name} is missing. See README.md for archive acquisition.')
            print('Downloading',name)
            tmp=dest/(name+'.download')
            with urllib.request.urlopen(meta['url'],timeout=240) as source, tmp.open('wb') as out:
                shutil.copyfileobj(source,out)
            if sha256(tmp)!=meta['sha256']:
                raise ValueError(f'{name} source changed. Check archive version.')
            tmp.replace(path)
        elif sha256(path)!=meta['sha256']:
            raise ValueError(f'{name} hash mismatch. Check local copy.')
    print('Verified',len(files),'source archives.',flush=True)


if __name__=='__main__':acquire()
