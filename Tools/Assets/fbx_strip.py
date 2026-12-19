"""Remove embedded texture files (Video 'Content' blobs) from a binary FBX, leaving everything else as it was.
The game builds the materials from textures extracted separately, so the embedded copies only bloat the repo.
Optional renames (old=new) are applied to every name string (e.g. hair bones Unity's avatar mapper mistakes for a jaw).
Usage: python -I fbx_strip.py <in.fbx> <out.fbx> [old=new ...]"""
import sys, struct

data = open(sys.argv[1], 'rb').read()
assert data[:20] == b'Kaydara FBX Binary  ', 'not a binary FBX'
ver = struct.unpack_from('<I', data, 23)[0]
wide = ver >= 7500
HDR = 25 if wide else 13
OFF = '<QQQB' if wide else '<IIIB'


def read_props(pos, n):
    props = []
    for _ in range(n):
        t = chr(data[pos]); start = pos; pos += 1
        if t in 'YCIFDL':
            pos += {'Y': 2, 'C': 1, 'I': 4, 'F': 4, 'D': 8, 'L': 8}[t]
        elif t in 'fdlib':
            ln, enc, clen = struct.unpack_from('<III', data, pos); pos += 12 + clen
        elif t in 'SR':
            ln = struct.unpack_from('<I', data, pos)[0]; pos += 4 + ln
        else:
            raise ValueError('prop type ' + t)
        props.append((t, data[start:pos]))
    return props, pos


def read_node(pos):
    end, nprops, plen, nlen = struct.unpack_from(OFF, data, pos)
    if end == 0:
        return None, pos + HDR
    name = data[pos + HDR:pos + HDR + nlen].decode('latin1')
    p = pos + HDR + nlen
    props, p2 = read_props(p, nprops)
    assert p2 == p + plen
    kids = []
    p = p2
    while p < end:
        k, p = read_node(p)
        if k is None:
            break
        kids.append(k)
    return (name, props, kids, p < end or end > p2), end


stripped = [0]
RENAME = [tuple(a.encode().split(b'=', 1)) for a in sys.argv[3:]]


def ren(t, b):
    if t != 'S' or not RENAME: return b
    v = b[5:]
    for o, n in RENAME: v = v.replace(o, n)
    return b'S' + struct.pack('<I', len(v)) + v


def write_node(n, at):
    name, props, kids, has_kids = n
    if name == 'Content':
        blob = b''.join(b for _, b in props)
        if len(blob) > 64:
            stripped[0] += len(blob)
            props = [('R', b'R' + struct.pack('<I', 0))]
    pb = b''.join(ren(t, b) for t, b in props)
    nb = name.encode('latin1')
    body = bytearray()
    p = at + HDR + len(nb) + len(pb)
    for k in kids:
        kb = write_node(k, p)
        body += kb; p += len(kb)
    if kids or has_kids:
        body += b'\0' * HDR; p += HDR
    head = struct.pack(OFF, p, len(props), len(pb), len(nb))
    return head + nb + pb + bytes(body)


pos = 27
nodes = []
while True:
    n, pos = read_node(pos)
    if n is None:
        break
    nodes.append(n)
footer = data[pos:]
out = bytearray(data[:27])
for n in nodes:
    out += write_node(n, len(out))
out += b'\0' * HDR
# footer: 16-byte id, padding to 16-byte alignment, then version and magic; keep the original tail after the padding
fid = footer[:16]
tail = footer[16:].lstrip(b'\0')
pad = (16 - (len(out) + 16) % 16) % 16 or 16
out += fid + b'\0' * pad + b'\0' * 4 + tail
open(sys.argv[2], 'wb').write(out)
print(f'{sys.argv[1]}: {len(data)} -> {len(out)} bytes, stripped {stripped[0]}')
