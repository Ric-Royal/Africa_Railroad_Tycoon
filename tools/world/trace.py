"""Match the game's road and rail service pairs to an offline AFN1 network.

Run from the repository root with Python 3.11+, NumPy, SciPy and Shapely.
The precise network.bin is preferred. network_main.bin is also accepted.
Only matched pairs are written to ABR1. The original market list is read-only.
"""
import argparse
from collections import Counter, OrderedDict
import hashlib
import json
import math
from pathlib import Path
import struct
import time

import numpy as np
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import connected_components, dijkstra
from scipy.spatial import cKDTree
from shapely.geometry import LineString


ROOT = Path(__file__).resolve().parents[2]
DATA = ROOT / 'game' / 'data'
UNIT = 65535
BIAS = 1 << 26
KM = math.pi * 6371.0088 / 180
MAX_EDGES = 2_800_000
HEADER = struct.Struct('<BBH')
ROW = struct.Struct('<hhii')
EMPTY = (np.empty((0, 2), np.int64), np.empty(0, np.uint16))
RAIL, SIDING, ROAD, TERTIARY = range(4)


def km(a, b):
    """Local equirectangular distances, in km. Accepts N by 2 arrays."""
    x = (a[..., 0] - b[..., 0]) * np.cos(np.deg2rad((a[..., 1] + b[..., 1]) * .5))
    return KM * np.hypot(x, a[..., 1] - b[..., 1])


def coordinates(keys):
    return (np.column_stack((keys >> 32, keys & 0xffffffff)) - BIAS) / (4 * UNIT)


def tile_edges(buf, tx, ty, local=False):
    """Keep each shared vertex, including interior intersections.

    Use integer coordinates until after joining tiles. At a boundary, 65535
    in one tile is exactly zero in its neighbour. Never create a junction
    from two intersecting line segments without a common vertex.
    """
    groups = [[] for _ in range(4)]
    pos = 0
    while pos < len(buf):
        kind, flags, count = HEADER.unpack_from(buf, pos)
        if count < 2 or pos + 4 + count * 4 > len(buf):
            raise ValueError(f'Invalid AFN1 record at tile {tx}, {ty} + {pos}')
        if kind == 0:
            group = RAIL
        elif kind == 1 and flags & 32:
            group = SIDING
        elif 2 <= kind <= 4:
            group = ROAD
        elif kind == 5 or (local and kind in (6, 7)):
            group = TERTIARY
        else:
            group = -1
        if group >= 0:
            groups[group].append((pos // 4 + 1, count - 1, kind | (flags << 8)))
        pos += 4 + 4 * count
    words = np.frombuffer(buf, '<u4')
    result = []
    for records in groups:
        if not records:
            result.append(EMPTY)
            continue
        starts, counts, tags = np.asarray(records, np.int32).T
        # The variable-length header records are not edges. Select only
        # consecutive point pairs belonging to the same source polyline.
        offsets = starts - (np.cumsum(counts) - counts)
        indices = np.repeat(offsets, counts)
        indices += np.arange(indices.size)
        pairs = words[indices[:, None] + np.arange(2)]
        x = (pairs & 65535).astype(np.int64) + (BIAS + tx * UNIT)
        y = (pairs >> 16).astype(np.int64) + (BIAS + ty * UNIT)
        result.append(((x << 32) | y, np.repeat(tags.astype(np.uint16), counts)))
    return result


class Network:
    def __init__(self, path, local=False):
        self.local = local
        self.f = path.open('rb')
        length = path.stat().st_size
        magic, n = struct.unpack('<4si', self.f.read(8))
        if magic != b'AFN1' or not 0 < n <= (length - 8) // ROW.size:
            raise ValueError('Not a complete AFN1 network')
        self.tiles = list(ROW.iter_unpack(self.f.read(n * ROW.size)))
        for x, y, offset, size in self.tiles:
            if offset < 8 + ROW.size * n or offset + size > length or size <= 0 or size % 4:
                raise ValueError(f'Invalid AFN1 tile {x}, {y}')
        self.centres = (np.array(self.tiles, dtype=float)[:, :2] + .5) / 4
        self.cache = OrderedDict()
        self.used = 0

    def read(self, i):
        if i in self.cache:
            self.cache.move_to_end(i)
            return self.cache[i][0]
        x, y, offset, size = self.tiles[i]
        self.f.seek(offset)
        data = tile_edges(self.f.read(size), x, y, self.local)
        memory = sum(a.nbytes + b.nbytes + 256 for a, b in data)
        self.cache[i] = (data, memory)
        self.used += memory
        while self.used > 320 * 1024 ** 2:
            self.used -= self.cache.popitem(last=False)[1][1]
        return data

    def window(self, distances, limit, rail, fallback):
        # The ellipse includes a half-diagonal buffer at both terminals.
        groups = ((RAIL, SIDING) if rail else (ROAD, TERTIARY))
        source, meta, n = [], [], 0
        for i in np.flatnonzero(distances <= limit + 40):
            tile = self.read(i)
            for group in groups[:2 if fallback else 1]:
                edges, tags = tile[group]
                if len(tags) == 0:
                    continue
                n += len(tags)
                if n > MAX_EDGES:
                    raise OverflowError('search region exceeds memory budget')
                source.append(edges)
                meta.append(tags)
        if not source:
            return EMPTY
        return np.concatenate(source), np.concatenate(meta)


def gap_pairs(points, edges, rail):
    """Join only closely aligned dead ends in different components.

    Short links through yards or imperfectly digitised intersections can
    bridge a map gap. Never snap arbitrary nearby parallel lines together.
    """
    n = len(points)
    deg = np.bincount(edges.ravel(), minlength=n)
    tips = np.flatnonzero(deg == 1)
    if len(tips) < 2:
        return EMPTY[0]
    radius = .12 if rail else .035
    tree = cKDTree(points[tips])
    pairs = tips[tree.query_pairs(radius / (.74 * KM), output_type='ndarray')]
    if not len(pairs):
        return EMPTY[0]
    graph = csr_matrix((np.ones(len(edges), np.int8), (edges[:, 0], edges[:, 1])), shape=(n, n))
    _, comp = connected_components(graph, directed=False)
    del graph
    pairs = pairs[comp[pairs[:, 0]] != comp[pairs[:, 1]]]
    neighbours = np.empty(n, np.int32)
    neighbours[edges[:, 0]] = edges[:, 1]
    neighbours[edges[:, 1]] = edges[:, 0]
    valid = []
    for a, b in pairs:
        gap = km(points[a], points[b])
        if gap > radius:
            continue
        direction = points[b] - points[a]
        good = True
        for v, delta in ((a, direction), (b, -direction)):
            tangent = points[v] - points[neighbours[v]]
            if gap > .004 and np.dot(tangent, delta) < (.65 if rail else .4) * np.linalg.norm(tangent) * np.linalg.norm(delta):
                good = False
                break
        if good:
            valid.append((a, b))
    return np.asarray(valid, np.int32).reshape(-1, 2)


def route(edges, tags, start, end, rail, fallback, direct, max_length, terminal_radius=None, feeder=False):
    if not len(edges):
        return None, 'no nearby line'
    keys, nodes = np.unique(edges, return_inverse=True)
    points = coordinates(keys)
    nodes = nodes.reshape(-1, 2).astype(np.int32)
    n = len(keys)
    del keys, edges

    # Virtual origin and destination give the router multiple access points.
    # A high last-mile penalty favours a real station or road near the city.
    radius = terminal_radius or ((22 if rail else 8) if fallback else (8 if rail else 3))
    radius = min(radius, (.32 if feeder else .13) * direct + .5)
    termini = []
    for place in (start, end):
        d = km(points, place)
        options = np.flatnonzero(d <= radius)
        if not len(options):
            return None, 'no terminal in range'
        if len(options) > 4000:
            options = options[np.argsort(d[options], kind='stable')[:4000]]
        termini.append((options.astype(np.int32), d[options] * (5.0 if rail else 7.0) + .0001))
    del d
    if fallback:
        gaps = gap_pairs(points, nodes, rail)
        if len(gaps):
            nodes = np.vstack((nodes, gaps)).astype(np.int32, copy=False)
            tags = np.append(tags, np.full(len(gaps), 9, np.uint16))

    kinds = tags & 255
    lengths = km(points[nodes[:, 0]], points[nodes[:, 1]])
    # Preference for trunk roads and main line tracks. Synthetic gap links
    # attract a high fixed penalty to avoid bypassing physical infrastructure.
    weights = lengths * np.take([1, 2.8, 1, 1.10, 1.25, 1.60, 2, 3, 4, 8], kinds)
    weights[(tags & (8 << 8)) != 0] *= 1.25
    weights[kinds == 9] += 35
    reverse = slice(None) if rail else (tags & (4 << 8)) == 0
    (a, wa), (b, wb) = termini
    rows = np.concatenate((nodes[:, 0], nodes[reverse, 1], np.full(len(a), n, np.int32), b))
    cols = np.concatenate((nodes[:, 1], nodes[reverse, 0], a, np.full(len(b), n + 1, np.int32)))
    cost = np.concatenate((weights, weights[reverse], wa, wb))
    graph = csr_matrix((cost, (rows, cols)), shape=(n + 2, n + 2))
    del rows, cols, cost, weights, lengths
    dist, prev = dijkstra(graph, directed=True, indices=n, return_predecessors=True)
    if not np.isfinite(dist[n+1]):
        return None, 'no continuous path'
    cursor = prev[n+1]
    trace = []
    while cursor != n:
        trace.append(int(cursor))
        cursor = prev[cursor]
    trace.reverse()
    if len(trace) < 2:
        return None, 'no distinct terminals'
    path = points[trace]
    da, db = km(path[0], start), km(path[-1], end)
    legs = km(path[1:], path[:-1])
    length = da + db + legs.sum()
    if length > max_length or da + db > (.32 if feeder else .20) * direct + .25:
        return None, 'excess detour or terminal distance'

    # Attribute only the arcs traversed by this solution, in journey order.
    on_path = np.zeros(n, bool)
    on_path[trace] = True
    mask = on_path[nodes[:, 0]] & on_path[nodes[:, 1]]
    attrs = {}
    for (u, v), t in zip(nodes[mask], tags[mask]):
        key = (min(u, v), max(u, v))
        if key not in attrs or t & 255 < attrs[key] & 255:
            attrs[key] = int(t)
    taken = np.array([attrs[min(i, j), max(i, j)] for i, j in zip(trace, trace[1:])])
    gaps = (taken & 255) == 9
    sidings = (taken & 255) == 1
    minor = (taken & 255) == 5
    if gaps.sum() > 2 or legs[gaps].sum() > min(.22, .002 * direct + .025):
        return None, 'too many gaps'
    if legs[sidings].sum() > min(4, direct * .04 + .5):
        return None, 'excess yard track'
    notes = []
    for i in np.flatnonzero(gaps):
        notes.append(f'gap {legs[i]*1000:.0f}m at {path[i,0]:.5f},{path[i,1]:.5f}')
    if sidings.any():
        notes.append(f'yard {legs[sidings].sum():.2f}km')
    if minor.any():
        notes.append(f'tertiary {legs[minor].sum():.2f}km')
    local = np.isin(taken & 255, (6, 7))
    if local.any():
        notes.append(f'local streets {legs[local].sum():.2f}km')
    if rail:
        narrow = (taken[~gaps] & (16 << 8)) != 0
        if narrow.any():
            notes.append('narrow-gauge tags' if narrow.all() else 'mixed gauge tags')
    elif (taken & (8 << 8)).any():
        notes.append('unpaved')

    # Preserve both ends of every explicitly disclosed local gap when
    # simplifying. All other retained points are original network vertices.
    splits = sorted(set([0, len(path) - 1] + [j for i in np.flatnonzero(gaps) for j in (i, i+1)]))
    short = [path[0]]
    for i, j in zip(splits, splits[1:]):
        part = LineString(path[i:j+1]).simplify(.080 / KM, preserve_topology=False)
        short.extend(list(part.coords)[1:])
    via = np.asarray(short, dtype='<f4')
    if len(via) and np.array_equal(via[0], start.astype('<f4')):
        via = via[1:]
    if len(via) and np.array_equal(via[-1], end.astype('<f4')):
        via = via[:-1]
    # ABR1 paths exclude the exact city centres added by the runtime.
    return (da, db, length, via, notes), ''


def match(network, start, end, rail, prefer_standard=False):
    direct = km(start, end)
    limit = (1.90 * direct + 32) if rail else (1.73 * direct + 22)
    d1, d2 = km(network.centres, start), km(network.centres, end)
    if min(d1) > 44 or min(d2) > 44:
        return None, 'outside extract'
    # Small ellipses keep memory bounded even with the full Africa file.
    # Re-open on a wider area only for disconnected or unusually winding pairs.
    for retry, factor in ((False, 1.38), (False, 1.90), (True, 1.90)):
        try:
            edges, tags = network.window(d1 + d2, min(limit, direct * factor + 32), rail, retry)
            if prefer_standard:
                # The Mombasa–Voi–Nairobi service in the game uses the
                # standard gauge line. Nairobi Terminus is outside the CBD.
                use = (tags & (16 << 8)) == 0
                result, reason = route(edges[use], tags[use], start, end, rail, retry, direct, limit, 12)
                if result is not None:
                    return result, ''
            result, reason = route(edges, tags, start, end, rail, retry, direct, limit)
            # A missing gauge tag is common. Prefer one consistent set of
            # tags where it gives a comparable continuous path, and disclose
            # any remaining mixed tags in the audit report.
            if result and rail and 'mixed gauge tags' in result[-1]:
                for narrow in (False, True):
                    use = ((tags & (16 << 8)) != 0) == narrow
                    alternative, _ = route(edges[use], tags[use], start, end, rail, retry, direct, limit)
                    if alternative and alternative[2] <= result[2] * 1.08:
                        result = alternative
                        break
            del edges, tags
        except OverflowError as e:
            reason = str(e)
            break
        if result is not None:
            return result, ''
    return None, reason


def checksum(path):
    with path.open('rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest()


def extended_match(network, start, end, rail, a, b):
    # A junction away from both endpoints, a coast, a border crossing
    # or a lake can require a long detour. Never join disconnected
    # components by enlarging the short gap tolerance.
    pair = frozenset((a,b))
    direct = km(start, end)
    to_terminals = km(network.centres, start) + km(network.centres, end)
    coast = not rail and 'Bata' in pair and ('Libreville' in pair or 'Kribi' in pair)
    feeder = rail and pair == {'Conakry','Kindia'}
    streets = not rail and pair == {'Fianarantsoa','Manakara'}
    # The Bata services can take mapped inland roads without assuming
    # a direct seashore crossing. Close to Manakara allow local streets.
    window = (3.65 if coast else 2.45 if streets else 2.90) * direct + 22
    local = Network(Path(network.f.name), True) if streets else network
    try:
        edges,tags = local.window(to_terminals,window,rail,True)
        result, reason = route(edges,tags,start,end,rail,True,direct,
                               6*direct if coast else 3*direct+10,
                               36 if feeder else None,feeder)
        if result:
            da,db,length,_,notes = result
            if feeder:
                notes.append(f'railhead transfer, {max(da,db):.1f}km estimated local access, no through track assumed')
            if length>1.73*direct:
                notes.append(f'long detour {length/direct:.2f} times direct distance')
            if coast:
                notes.append('inland alternative, border access unverified')
        return result, reason
    except OverflowError as e:
        return None,str(e)
    finally:
        if streets: local.f.close()


def compile_routes(network_path, world_path, country, verbose):
    network = Network(network_path)
    world = json.loads(world_path.read_text(encoding='utf8'))
    cities = {c['name']: c for c in world['cities']}
    points = {k: np.array([v['lon'], v['lat']], float) for k, v in cities.items()}
    attempted = Counter()
    matched = Counter()
    records, lines = [], []
    stamp = time.perf_counter()
    for i, link in enumerate(world['links']):
        mode, a, b = link['mode'], link['a'], link['b']
        if mode not in ('Rail', 'Road'):
            continue
        if country and (cities[a]['country'] != country or cities[b]['country'] != country):
            continue
        attempted[mode] += 1
        prefer_standard = mode == 'Rail' and 'Voi' in (a, b)
        result, reason = match(network, points[a], points[b], mode == 'Rail', prefer_standard)
        if result is None and reason not in ('outside extract','no nearby line'):
            result,reason=extended_match(network,points[a],points[b],mode=='Rail',a,b)
        label = f'{i}\t{mode}\t{a}\t{b}'
        if result is None:
            row = f'{label}\toriginal\t-\t-\t-\t{reason}'
        else:
            da, db, length, via, notes = result
            matched[mode] += 1
            records.append(struct.pack('<iffi', i, da, db, len(via)) + via.tobytes())
            row = f'{label}\ttraced\t{da:.3f}\t{db:.3f}\t{length:.2f}\t' + ', '.join(notes)
        lines.append(row)
        if verbose:
            print(row, flush=True)
        elif len(lines) % 25 == 0:
            print(f'{len(records)}/{len(lines)} matched in {time.perf_counter()-stamp:.1f}s', flush=True)
    network.f.close()
    if not records:
        raise ValueError('No matches. Check the input network, markets and country selection.')
    payload = struct.pack('<4si', b'ABR1', len(records)) + b''.join(records)
    summary = ', '.join(f'{matched[m]}/{attempted[m]} {m.lower()}' for m in ('Rail', 'Road'))
    scope = f'{country} sample' if country else 'Africa'
    report = [
        f'Africa by Rail | {scope} | {summary} corridors traced',
        '',
        'Map data © OpenStreetMap contributors, ODbL 1.0.',
        'https://www.openstreetmap.org/copyright',
        'https://opendatacommons.org/licenses/odbl/1-0/',
        'Historical Geofabrik network extract, 1 January 2020. See CREDITS.txt.',
        '',
        'These modelled freight corridors may differ from actual operating services.',
        'The offline router follows mapped vertices. It prefers main lines and major',
        'roads. A road path respects tagged one-way arcs in the listed direction.',
        'Both directions of a service share that display geometry. Turn restrictions,',
        'gauge compatibility, current access and operating permissions are unverified.',
        'Terminal A and B give straight-line distances from each market centre to',
        'the nearest selected line access in km. These represent local transfers.',
        'No track is implied by these transfers. Kindia has a longer feeder leg.',
        'Detours are mapped options, not evidence of historical freight rights.',
        'Gaps, if listed, are short inferred connectors between aligned dead ends.',
        'Corridor km includes both transfers before simplification at 80 m tolerance.',
        'Rows marked original keep the original scenario geometry from world.json.',
        '',
        f'{network_path.name} SHA256 {checksum(network_path)}',
        f'{world_path.name} SHA256 {checksum(world_path)}',
        f'corridors.bin SHA256 {hashlib.sha256(payload).hexdigest()}',
        '',
        'ID\tMode\tFrom A\tTo B\tGeometry\tA km\tB km\tCorridor km\tNotes',
        *lines, ''
    ]
    print(f'{scope}: {summary}, {len(records)} total in {time.perf_counter()-stamp:.1f}s', flush=True)
    return payload, '\n'.join(report).encode('utf8')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--network', type=Path, default=DATA/'network.bin')
    parser.add_argument('--world', type=Path, default=DATA/'world.json')
    parser.add_argument('--output', type=Path, default=DATA)
    parser.add_argument('--country', help='Only pairs based entirely within this country.')
    parser.add_argument('--verbose', action='store_true')
    parser.add_argument('--check', action='store_true', help='Rebuild in memory and compare to existing output.')
    args = parser.parse_args()
    if args.country and args.output.resolve() == DATA.resolve():
        parser.error('Select a separate --output folder for a country sample.')
    payload, report = compile_routes(args.network, args.world, args.country, args.verbose)
    for name, data in (('corridors.bin', payload), ('CORRIDORS.txt', report)):
        target = args.output / name
        if args.check:
            if data != target.read_bytes():
                raise ValueError('Mismatch at ' + str(target))
        else:
            args.output.mkdir(parents=True, exist_ok=True)
            tmp = target.with_suffix(target.suffix + '.tmp')
            tmp.write_bytes(data)
            tmp.replace(target)
        print(target, len(data), 'bytes')


if __name__ == '__main__':
    main()
