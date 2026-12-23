#!/usr/bin/env python3
"""Downloads CC0 sounds and music from freesound.org (HQ OGG previews) into Resources/Audio and writes CREDITS.txt.
Run from the repo root: python3 Tools/Assets/fetch_sounds.py [names...]
Each entry: name -> (search, count, max seconds). Files are saved as <name>_<n>.ogg; Sfx.cs loads every take."""
import os, re, sys, time, urllib.parse, urllib.request

OUT = os.path.join("Assets", "AshenCrown", "Resources", "Audio")
UA = {"User-Agent": "Mozilla/5.0 (AshenCrown asset fetch)"}
SOUNDS = {
    "swing":   ("sword swoosh", 6, 1.5),
    "hit":     ("punch impact", 6, 1.5),
    "metal":   ("sword clash metal", 5, 2),
    "fire":    ("fire whoosh", 5, 2.5),
    "boom":    ("explosion", 4, 4),
    "step":    ("footstep stone", 8, 0.8),
    "hurt":    ("male grunt pain", 5, 1.5),
    "death":   ("monster death", 4, 3),
    "roar":    ("monster roar", 3, 4),
    "gate_close": ("metal gate slam", 2, 3),
    "gate_open":  ("chain rattle", 2, 4),
    "heal":    ("magic spell heal", 3, 3),
    "zap":     ("electric zap", 3, 1.5),
    "roll":    ("cloth whoosh", 3, 1.2),
    "chime":   ("magic chime", 2, 3),
    "click":   ("ui click", 2, 0.4),
    "ice":     ("ice crack", 2, 2.5),
    "spikes":  ("metal spikes trap", 2, 2),
    # surfaces and armour
    "step_snow":  ("footsteps snow", 6, 0.9),
    "step_mud":   ("footsteps mud", 6, 0.9),
    "step_water": ("water splash step", 6, 1.5),
    "step_wood":  ("footstep wood", 5, 0.8),
    "step_grass": ("footsteps grass", 5, 0.9),
    "clank":      ("chainmail", 5, 1.5),
    # weapons on targets
    "hit_flesh":  ("stab", 6, 1.5),
    "hit_bone":   ("bone crack hit", 4, 1.2),
    "hit_metal":  ("sword hit armor metal", 5, 1.5),
    "hit_wood":   ("wood hit impact", 4, 1.2),
    "hit_blunt":  ("body hit", 5, 1.5),
    "whoosh_heavy": ("whoosh", 5, 1.5),
    "whoosh_light": ("knife swish", 4, 1.0),
    # voices
    "f_grunt":  ("female grunt effort", 6, 1.5),
    "f_pain":   ("female pain hurt", 6, 1.5),
    "f_death":  ("female death scream", 3, 3),
    "grunt":      ("grunt", 8, 1.5),
    "pain":       ("pain", 6, 2),
    "growl":      ("zombie growl", 5, 2.5),
    "enemy_shout": ("war cry", 4, 3),
    "enemy_death": ("man death scream", 4, 2),
    "breath":     ("heavy breathing tired", 2, 4),
    # world sound pass (23 Dec 2026): ground steps, loops near things
    "step_dirt":    ("footstep gravel", 6, 0.9),
    "step_stone":   ("footstep concrete", 6, 0.9),
    "loop_fire":    ("campfire crackling loop", 1, 30),
    "loop_torch":   ("torch fire burning", 1, 20),
    "loop_portal":  ("energy hum", 1, 30),
    "loop_lava":    ("lava bubbling", 1, 30),
    "loop_flag":    ("flag flapping wind", 1, 30),
    "drip":         ("water drip cave", 5, 2),
    "chain_creak":  ("chains rattle", 3, 4),
    "ui_open":      ("book page turn", 2, 1.2),
    "ui_hover":     ("ui tick soft", 2, 0.3),
    # area ambience (long loops)
    "amb_rain":   ("rain", 1, 120),
    "amb_wind":   ("blizzard wind", 1, 120),
    "amb_swamp":  ("swamp frogs night ambience", 1, 120),
    "amb_fire":   ("fire crackling burning", 1, 90),
    "amb_cave":   ("cave ambience dripping", 1, 120),
    "amb_battle": ("medieval battle distant", 1, 120),
    # music (long loops)
    "music_ambient": ("dark ambient drone", 1, 300),
    "music_boss":    ("epic battle music", 1, 300),
    "music_dungeon": ("dungeon ambience", 1, 300),
}
MIN_DUR = {"loop_fire": 8, "loop_torch": 6, "loop_portal": 6, "loop_lava": 6, "loop_flag": 6, "music_ambient": 40, "music_boss": 30, "music_dungeon": 40,
           "amb_rain": 25, "amb_wind": 25, "amb_swamp": 25, "amb_fire": 20, "amb_cave": 25, "amb_battle": 25}
BAD = re.compile(r"gun|bullet|crossbow|denied|arrow|machine|sci-?fi|laser|car|phone|robot", re.I)

def get(url, tries=5):
    for i in range(tries):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=60) as r:
                return r.read()
        except Exception as e:
            print("  retry", url, e); time.sleep(3 + 4 * i)
    raise SystemExit("failed: " + url)

def search(q, maxd, mind=0):
    f = f'license:"Creative Commons 0" duration:[{mind} TO {maxd}]'
    url = "https://freesound.org/search/?" + urllib.parse.urlencode({"q": q, "f": f, "s": "Downloads (most first)"})
    html = get(url).decode("utf-8", "replace")
    out, seen = [], set()
    for m in re.finditer(r'href="/people/([^/]+)/sounds/(\d+)/"[^>]*title="([^"]*)"', html):
        user, sid, title = m.group(1), m.group(2), m.group(3)
        if sid in seen: continue
        seen.add(sid)
        pm = re.search(r'previews/(\d+)/(%s_\d+)-lq\.ogg' % sid, html)
        if not pm: continue
        out.append((sid, user, title, f"https://cdn.freesound.org/previews/{pm.group(1)}/{pm.group(2)}-hq.ogg"))
    return out

def main():
    want = set(sys.argv[1:])
    os.makedirs(OUT, exist_ok=True)
    credits_path = os.path.join(OUT, "CREDITS.txt")
    credits = {}
    if os.path.exists(credits_path):
        for line in open(credits_path, encoding="utf-8"):
            if " | " in line: credits[line.split(" | ")[0]] = line.rstrip("\n")
    for name, (q, n, maxd) in SOUNDS.items():
        if want and name not in want: continue
        res = [x for x in search(q, maxd, MIN_DUR.get(name, 0)) if not BAD.search(x[2])][:n]
        if not res: print("no results:", name); continue
        for f in os.listdir(OUT):
            if re.fullmatch(re.escape(name) + r"_\d+\.ogg", f): os.remove(os.path.join(OUT, f))
        for i, (sid, user, title, url) in enumerate(res, 1):
            fn = f"{name}_{i}.ogg"
            with open(os.path.join(OUT, fn), "wb") as fh: fh.write(get(url))
            credits[fn] = f"{fn} | \"{title}\" by {user} | https://freesound.org/s/{sid}/ | CC0"
            time.sleep(1.0)
        print(name, len(res))
    with open(credits_path, "w", encoding="utf-8") as fh:
        fh.write("\n".join(credits[k] for k in sorted(credits)) + "\n")

if __name__ == "__main__":
    main()
