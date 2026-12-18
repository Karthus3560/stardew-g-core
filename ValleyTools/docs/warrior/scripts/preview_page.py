"""preview.html: the animation, the portraits, the sounds and the lines on one page.   python preview_page.py FOLDER"""
import base64, json, os, sys
d = sys.argv[1]
b64 = lambda p, mime: f"data:{mime};base64," + base64.b64encode(open(os.path.join(d, p), "rb").read()).decode()
snd = json.load(open(os.path.join(d, "sounds", "sounds.json")))["files"]
lines = json.load(open(os.path.join(d, "lines.json"), encoding="utf-8"))
buttons = "".join(f'<button onclick="new Audio(\'{b64("sounds/" + v["file"], "audio/ogg")}\').play()">{k}</button> <small>{v["for"]}</small><br>' for k, v in snd.items())
sets = "".join(f"<h3>{k}</h3><ul>" + "".join(f"<li>{t}</li>" for t in v) + "</ul>" for k, v in lines.items())
html = f"""<!DOCTYPE html><html><head><meta charset="utf-8"><title>Sir Shallot</title><style>
body{{background:#2a1c15;color:#f0d696;font:15px system-ui,sans-serif;max-width:900px;margin:20px auto;padding:0 16px}}
img{{image-rendering:pixelated}}button{{font:inherit;padding:5px 12px;margin:3px 6px 3px 0;min-width:80px}}small{{color:#c9ad7a}}
.p{{background:#e2b478;display:inline-block;padding:6px;border-radius:6px}}</style></head><body>
<h1>Sir Shallot</h1><p>The warrior Onionling who guards the Skull Cavern. Every pose in turn:</p>
<img src="{b64('preview.gif', 'image/gif')}" width="464">
<h2>Portraits</h2><p>neutral, laughing, unimpressed, proud</p><div class="p"><img src="{b64('portraits.png', 'image/png')}" width="768"></div>
<h2>Rune circle</h2><p>Drawn on the ground under him while he casts: appears, turns, fades.</p><img src="{b64('magic.png', 'image/png')}" width="864">
<h2>Sounds</h2>{buttons}<h2>Lines</h2>{sets}</body></html>"""
open(os.path.join(d, "preview.html"), "w", encoding="utf-8", newline="\n").write(html)
print("preview.html", len(html) // 1024, "KB")
