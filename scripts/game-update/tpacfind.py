import sys, os, struct, hashlib, uuid, re
pk = sys.argv[1]; repo = sys.argv[2]
META = uuid.UUID('a08f8b97-197c-4bea-b95b-53846cae834e')
want = {}
src = open(repo + '/DedicatedHelper/CoopNavalOarGeometry.Records.cs', encoding='utf-8').read()
for m in re.finditer(r'new Record\("([^"]+)", "([^"]+)", (\d+), "([0-9A-F]{64})"', src): want[m.group(2)] = (m.group(1), int(m.group(3)), m.group(4))
src = open(repo + '/DedicatedHelper/CoopNavalAuthoredGeometry.cs', encoding='utf-8').read()
for m in re.finditer(r'ReadRecord\(packages, "([^"]+)", "([^"]+)", (\d+),\s*"([0-9A-F]{64})"', src): want[m.group(2)] = (m.group(1), int(m.group(3)), m.group(4))
print('wanted', len(want))
found = {}
for f in sorted(os.listdir(pk)):
    if not f.endswith('.tpac'): continue
    with open(os.path.join(pk, f), 'rb') as h:
        head = h.read(36)
        magic, ver = struct.unpack_from('<II', head, 0); count, length = struct.unpack_from('<II', head, 24)
        if magic != 0x43415054: print('bad', f); continue
        d = h.read(length)
    p = 0
    for i in range(count):
        t = uuid.UUID(bytes_le=d[p:p+16]); p += 32; p += 4
        n = struct.unpack_from('<I', d, p)[0]; p += 4
        name = d[p:p+n].decode('utf-8'); p += n
        ml = struct.unpack_from('<Q', d, p)[0]; p += 8
        meta = d[p:p+ml]; p += ml; p += 8
        segs = struct.unpack_from('<I', d, p)[0]; p += 4
        p += segs * (24 + 44 + 1)
        deps = struct.unpack_from('<I', d, p)[0]; p += 4; p += deps * 48
        if name in want and t == META:
            found.setdefault(name, []).append((f, len(meta), hashlib.sha256(meta).hexdigest().upper()))
    assert p == len(d), (f, p, len(d))
same = moved = changed = 0
for name in sorted(want):
    old = want[name]; got = found.get(name, [])
    if len(got) != 1: print('!!', name, 'found', got); continue
    g = got[0]
    st = 'same' if g == old else ('MOVED ' + old[0] + ' -> ' + g[0] if g[1:] == old[1:] else 'CHANGED len %d->%d hash %s' % (old[1], g[1], 'same' if old[2] == g[2] else 'differs'))
    if g == old: same += 1
    elif g[1:] == old[1:]: moved += 1
    else: changed += 1
    print('%-28s %s' % (name, st))
print('same', same, 'moved', moved, 'changed', changed)
