import json, re, sys, collections
dump, log, out = sys.argv[1], sys.argv[2], sys.argv[3]
d = json.load(open(dump, encoding='utf-8-sig'))
t = open(log, encoding='utf-8', errors='replace').read()

VANILLA_NPCS = set("""Abigail Alex Caroline Clint Demetrius Dwarf Elliott Emily Evelyn George Gil Governor Grandpa Gunther Gus Haley Harvey Jas Jodi Kent Krobus Leah Leo Lewis Linus Marlon Marnie Maru Morris Mister\xa0Qi MrQi Qi Pam Penny Pierre Robin Sam Sandy Sebastian Shane Vincent Willy Wizard Bouncer Henchman Birdie Fizz Raccoon""".split())

PACKS = collections.defaultdict(set)
for a, p in re.findall(r"Content Patcher loaded asset 'Characters/([^'/]+)' \(for the '([^']+)' content pack", t):
    PACKS[p].add(a)
npc_mod = {}
for p, names in PACKS.items():
    mod = ('Stardew Valley Expanded' if 'Stardew Valley Expanded' in p else 'Ridgeside Village' if 'Ridgeside' in p
           else 'East Scarp' if 'East Scarp' in p else 'Downhill Project' if 'Downhill' in p
           else 'Stardew Aquarium' if 'Aquarium' in p else p)
    for n in names: npc_mod[n] = mod
for n in ['Gabriel', 'Zinnia', 'Daisy', 'Daniel', 'Silly']: npc_mod[n] = "Adventurer's Guild Expanded"

HOME = {x['Name']: x['Home'] for x in d['Npcs']}
EXTRA_VANILLA = {'???', 'Bear', 'Mister Qi', 'Old Mariner', 'Welwick'}
def npc_owner(n):
    home = HOME.get(n, '')
    if home and loc_owner(home) != 'Vanilla': return loc_owner(home)
    if n in npc_mod: return npc_mod[n]
    if n in EXTRA_VANILLA: return 'Vanilla'
    if n.startswith('Aimon111'): return 'Distant Lands'
    if n.startswith('Lemurkat') or n.startswith('EastScarp'): return 'East Scarp'
    if n.startswith('RSV') or n.startswith('Rafseazz'): return 'Ridgeside Village'
    if n in VANILLA_NPCS: return 'Vanilla'
    return 'Vanilla' if n.isalpha() and n[0].isupper() and n in KNOWN_VANILLA else 'Other / unsure'

KNOWN_VANILLA = VANILLA_NPCS

def loc_owner(n):
    if n.startswith('Custom_Ridgeside_'): return 'Ridgeside Village'
    if n.startswith('Custom_GE_'): return "Adventurer's Guild Expanded"
    if n.startswith('Custom_'): return 'Stardew Valley Expanded'
    if n.startswith('EastScarp'): return 'East Scarp'
    if n.startswith('Gervig91'): return 'Stardew Aquarium'
    if n.startswith('DH.'): return 'Downhill Project'
    if n.startswith('Aimon111'): return 'Distant Lands'
    if n.startswith('Pathoschild.CentralStation'): return 'Central Station'
    return 'Vanilla'

def shop_owner(i):
    if i.startswith('FlashShifter'): return 'Stardew Valley Expanded'
    if i.startswith('RSV'): return 'Ridgeside Village'
    if i.startswith('Lemurkat'): return 'East Scarp'
    if i.startswith('Gervig91'): return 'Stardew Aquarium'
    if i.startswith('Pathoschild'): return 'Central Station'
    return 'Vanilla'

MODS = ['Stardew Valley Expanded', 'Ridgeside Village', 'East Scarp', 'Stardew Aquarium', 'Downhill Project',
        "Adventurer's Guild Expanded", 'Distant Lands', 'Central Station', 'Other / unsure', 'Vanilla']

locs = d['Locations']; npcs = d['Npcs']; events = d['Events']; shops = d['Shops']
loc_by = collections.defaultdict(list)
for l in locs: loc_by[loc_owner(l['Name'])].append(l)
npc_by = collections.defaultdict(list)
for n in npcs: npc_by[npc_owner(n['Name'])].append(n)
shop_by = collections.defaultdict(list)
for s in shops: shop_by[shop_owner(s['Id'])].append(s)
ev_by_loc = collections.defaultdict(list)
for e in events: ev_by_loc[e['Location']].append(e)
display = {n['Name']: n['Display'] for n in npcs}

# heart events: "f <npc> <points>" preconditions
hearts = collections.defaultdict(list)
for e in events:
    for m in re.finditer(r'(?:^|/)f ([^/]+)', e['Conditions']):
        parts = m.group(1).split()
        for i in range(0, len(parts) - 1, 2):
            if parts[i + 1].isdigit():
                hearts[parts[i]].append((int(parts[i + 1]) // 250, e['Location'], e['Id']))

def cell(s): return str(s).replace('|', '/').replace('\n', ' ')

L = []
w = L.append
w('# Expansion compatibility reference')
w('')
w(f"Generated from a live game on {d['Generated'][:10]} with G-Core's `gcore_dumpworld` command, on the test save. "
  'The raw data is in [data/world_dump.json](data/world_dump.json). Run `gcore_dumpworld` again after adding or updating expansions, then regenerate this file.')
w('')
w('**Load check:** SMAPI 4.5.2 and Stardew Valley 1.6.15. All 27 mods and 23 content packs loaded, and the save loaded with no errors or warnings. '
  'The only alert was that Weather Wonders has a 1.5.3 beta available.')
w('')
w('## Totals')
w('')
w('| Mod | Locations | NPCs | Shops | Events in its own locations |')
w('|---|---:|---:|---:|---:|')
for m in MODS:
    ev = sum(len(ev_by_loc[l['Name']]) for l in loc_by[m])
    if loc_by[m] or npc_by[m] or shop_by[m]:
        w(f"| {m} | {len(loc_by[m])} | {len(npc_by[m])} | {len(shop_by[m])} | {ev} |")
w(f"| **All** | {len(locs)} | {len(npcs)} | {len(shops)} | {len(events)} (every location) |")
w('')
w('Events that expansions add to vanilla places (Town, Forest, Mountain and so on) are counted under Vanilla, because the dump only sees the place an event happens in.')
w('Weather Wonders, Cloudy Skies and More Nightly Events add no places or NPCs: they add weather types and night events.')
w('Distant Lands adds one NPC, Goblin Zic (`Aimon111.WitchSwampOverhaulCP_GoblinZic`), but only once the Witch Swamp henchman is gone (mail flag `henchmanGone`), so the test save does not have him yet.')
w('NPCs in the tables are credited to a mod by their home location; a few vanilla-looking names (Marlon, Morris, Gunther, Scarlett) are SVE copies with their own ids.')
w('')
w('## What this means for G-Core')
w('')
w('| G-Core feature | What the expansions change | Status |')
w('|---|---|---|')
w(f'| Teleport > Locations | {len(locs)} places in total; {sum(1 for l in locs if l.get("InTeleportList"))} are real places. The rest are behind-the-scenes: rooms where NPCs wait until their story starts (SVE warp rooms, Ridgeside hidden rooms, East Scarp waiting rooms), date and festival stages, and picture maps. | Done: those are left out of the list; `gcore_warpcheck` reports 0 places that need a look. |')
w('| Teleport arrival tile | Expansion maps often have warps into walls or the void. | Done: arrival tiles are checked for solid ground; players can set their own with "Use my spot". |')
w('| Location names | Many modded maps have no display name, Downhill names end in a full stop, and several places share a name (Scarp Inn, Spa, Ridgeside Event Hall). | Done: every name in the list was checked in the live game for codes, underscores, dots and brackets (none left), and places that share a name get the rest of their id in brackets, for example "Scarp Inn (Bath)". |')
w(f'| Find villager | {len(npcs)} NPCs, {len(npcs) - len(npc_by["Vanilla"])} of them from mods. Some wait in hidden rooms until their story starts; some have no name yet ("???"); SVE has its own Marlon, Gunther and Morris. | Done: villagers in hidden rooms and unnamed ones are left out ({len(d.get("FindVillager", []))} listed), and same-name copies show their full name ("Gunther Silvian", "Marlon Fay"). |\n| Friendship tools, gifts, birthdays | Hearts and gifts read the game data, so modded villagers appear once met. 25 days have two or three birthdays. | Done: shared birthdays come as one message ("Birthdays today: Morgan, Rosa and Michael!"), and the Progress page says who shares the day. |')
w('| Events | 1,319 events; heart events for modded NPCs are listed below. | Nothing to change: G-Core has no event list or event skipper today (it only marks two vanilla events seen when unlocking places). Any future event feature should read Data/Events, not a fixed list. |')
w('| Shops | ' + str(len(shops) - len(shop_by['Vanilla'])) + ' modded shops. | To check: any "open shop" or price feature should use Data/Shops ids. |')
w('| Weather (Weather Wonders, Cloudy Skies) | Adds 14 weathers (Mist, Heatwave, Hailstorm, Blood Moon and more) through Cloudy Skies. | Done: Time > Weather reads them from Cloudy Skies, for tomorrow and the weekly plan; tested overnight with Mist. |')
w('| Night events (More Nightly Events) | Adds random night events. | To check: G-Core sleep/skip-night features. |')
w('| Teleport into Central Station, Ridgeside cable car, Aquarium boat | These are normal locations; travel menus still work. | Nothing needed. |')
w('')

for m in MODS:
    if m == 'Vanilla': continue
    if not (loc_by[m] or npc_by[m] or shop_by[m]): continue
    w(f'## {m}')
    w('')
    if npc_by[m]:
        w(f'### NPCs ({len(npc_by[m])})')
        w('')
        w('| Id | Name | Romance | Social | Home | Birthday | Heart events |')
        w('|---|---|---|---|---|---|---:|')
        for n in sorted(npc_by[m], key=lambda x: x['Name'].lower()):
            h = len(hearts.get(n['Name'], []))
            w(f"| {cell(n['Name'])} | {cell(n['Display'])} | {'yes' if n['CanBeRomanced'] else ''} | {cell(n['Social'])} | {cell(n['Home'])} | {cell(n['Birthday'])} | {h or ''} |")
        w('')
    if loc_by[m]:
        w(f'### Locations ({len(loc_by[m])})')
        w('')
        w('| Id | Shown as | Size | Outdoors | Events | Teleport |')
        w('|---|---|---|---|---:|---|')
        for l in sorted(loc_by[m], key=lambda x: x['Name'].lower()):
            ok = 'listed' if l.get('InTeleportList', l.get('ArrivalOk')) else ('left out (behind the scenes)' if l.get('Backstage') else 'left out (cutscene map)')
            w(f"| {cell(l['Name'])} | {cell(l.get('Shown', l.get('Display','')))} | {l.get('Width',0)}x{l.get('Height',0)} | {'yes' if l.get('IsOutdoors') else ''} | {len(ev_by_loc[l['Name']]) or ''} | {ok} |")
        w('')
    if shop_by[m]:
        w(f'### Shops ({len(shop_by[m])})')
        w('')
        w('| Id | Owner | Items |')
        w('|---|---|---:|')
        for s in shop_by[m]:
            w(f"| {cell(s['Id'])} | {cell(', '.join(sorted(set(s['Owners']))))} | {s['Items']} |")
        w('')
    # heart events of this mod's NPCs
    rows = [(n['Name'], hh) for n in npc_by[m] for hh in hearts.get(n['Name'], [])]
    if rows:
        w('### Heart events')
        w('')
        w('| NPC | Hearts | Location | Event id |')
        w('|---|---:|---|---|')
        for name, (hh, loc, eid) in sorted(rows, key=lambda r: (r[0].lower(), r[1][0])):
            w(f"| {cell(display.get(name, name))} | {hh} | {cell(loc)} | {cell(eid)} |")
        w('')

w('## Events by location')
w('')
w('Every place with at least one event, with the event ids. Ids that are plain numbers are mostly vanilla.')
w('')
w('| Location | From | Events | Ids |')
w('|---|---|---:|---|')
for loc in sorted(ev_by_loc, key=lambda x: (-len(ev_by_loc[x]), x)):
    ids = ', '.join(e['Id'] for e in ev_by_loc[loc])
    w(f"| {cell(loc)} | {loc_owner(loc)} | {len(ev_by_loc[loc])} | {cell(ids)} |")
w('')
w('## Vanilla NPCs and shops')
w('')
w('Vanilla NPCs: ' + ', '.join(sorted(n['Name'] for n in npc_by['Vanilla'])) + '.')
w('')
w('Vanilla shops: ' + ', '.join(s['Id'] for s in shop_by['Vanilla']) + '.')
w('')
open(out, 'w', encoding='utf-8', newline='\n').write('\n'.join(L))
print('written', len(L), 'lines;', {m: len(npc_by[m]) for m in MODS})
