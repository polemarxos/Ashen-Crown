#!/usr/bin/env python3
"""Summarise an in-game animation log (F9 in Ashen Crown): per actor and speed band, how high the
lowest foot sits above the ground under it (sole = foot - ground - ankle), how far a planted foot
slides, the clip carrying the legs, step rate and stride trim, frame times.
usage: anim_log_report.py anim_<time>.csv"""
import csv, sys, statistics as st, collections

allrows = list(csv.DictReader(open(sys.argv[1], encoding='utf-8')))
marks = [r for r in allrows if r['who'] and r['who'].startswith('MARK')]
rows = [r for r in allrows if r['who'] and not r['who'].startswith('MARK') and r['who'] != 'camera' and r.get('ly')]
for m in marks:
    t = float(m['time'])
    near = [r for r in rows if r['who'].startswith('me') and abs(float(r['time']) - t) < 0.5]
    print(f"{m['who']} at {t:.2f}s:")
    for r in near[::6]:
        print(f"   {float(r['time']):.2f} speed {float(r['speed']):.2f} {r.get('base1')} {r.get('base2')} act {r.get('act')} stride {r['stride']} yawRate {r.get('yawRate')} grip {r.get('grip')} lowered {r.get('lowered')}")
dts = [float(r['dt']) for r in rows if r['who'].startswith('me')]
if dts: print(f"frames {len(dts)}  mean dt {st.mean(dts)*1000:.1f} ms  worst {max(dts)*1000:.1f} ms")
by = collections.defaultdict(list)
for r in rows: by[r['who']].append(r)
def band(s): return 'stand' if s < 0.3 else 'walk' if s < 2.6 else 'run' if s < 6.5 else 'sprint'
for who, rs in by.items():
    print('==', who, len(rs), 'rows')
    bands = collections.defaultdict(list)
    prev = None
    for r in rs:
        s = float(r['speed']); a = float(r['ankle'])
        soleL = float(r['ly']) - float(r['lg']) - a; soleR = float(r['ry']) - float(r['rg']) - a
        low = min(soleL, soleR)
        slide = None
        if prev is not None and float(r['dt']) > 0:
            foot = 'l' if soleL <= soleR else 'r'
            if min(soleL, soleR) < 0.03:
                dx = float(r[foot+'x']) - float(prev[foot+'x']); dz = float(r[foot+'z']) - float(prev[foot+'z'])
                slide = (dx*dx+dz*dz) ** 0.5 / float(r['dt'])
        prev = r
        bands[band(s)].append((low, slide, r['lead'], float(r['stride']), float(r['groundGap']), r['action']))
    for b, v in bands.items():
        lows = [x[0] for x in v]; sl = [x[1] for x in v if x[1] is not None]
        leads = collections.Counter(x[2] for x in v).most_common(2)
        print(f"  {b:6} n={len(v):5} lowest sole {st.mean(lows):+.3f} (min {min(lows):+.3f} max {max(lows):+.3f})"
              f"  planted slide {st.mean(sl) if sl else 0:.2f} m/s  stride {st.mean(x[3] for x in v):.2f}"
              f"  lowered {st.mean(x[4] for x in v):.3f}  clips {leads}")
