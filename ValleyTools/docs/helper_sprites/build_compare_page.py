"""Build compare.html: every helper sprite source animated side by side.

    python build_compare_page.py OUT_HTML [FLOW_SHEET_PNG]

Sheets are embedded as base64 so the page is one file. The colour picker shifts only the
green (hood/leaf) pixels, like the crew's colour setting; the tools switch draws the game's
axe and a rod on frames whose hands are empty.
"""
import base64, io, json, sys, os
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, "..", "..", "assets")
TOOLS = r"E:/PC/06-Games/Modding/Stardew Valley/Reference/game-sprites/Misc/tools.png"

def b64(im):
    buf = io.BytesIO(); im.save(buf, "PNG")
    return "data:image/png;base64," + base64.b64encode(buf.getvalue()).decode()

def chatgpt_native():
    im = Image.open(os.path.join(HERE, "ai", "chatgpt_8x.png")).convert("RGBA").resize((192, 144), Image.NEAREST)
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            if sum(px[x, y][:3]) > 735:
                px[x, y] = (0, 0, 0, 0)
    return im

def r(cell, *idx):
    return [[i % 8 * cell, i // 8 * cell] for i in idx]

sources = [
    {"name": "Claude, first version", "note": "The one you picked. Drawn by code, 24×24, 12 frames.",
     "img": b64(Image.open(os.path.join(HERE, "sprout_sheet.png")).convert("RGBA")), "cell": 24, "scale": 4,
     "anims": [
         {"label": "idle", "f": r(24, 0, 1), "ms": 400},
         {"label": "run →", "f": r(24, 4, 5, 6, 7), "ms": 130},
         {"label": "run ←", "f": r(24, 4, 5, 6, 7), "ms": 130, "flip": True},
         {"label": "back", "f": r(24, 3), "ms": 400},
         {"label": "fish", "f": r(24, 8, 9, 10, 11), "ms": 300},
         {"label": "cheer", "f": r(24, 2, 0), "ms": 350},
     ]},
    {"name": "ChatGPT", "note": "True 24×24 sheet, tools painted in. Jagged outlines, muddled face.",
     "img": b64(chatgpt_native()), "cell": 24, "scale": 4,
     "anims": [
         {"label": "idle", "f": r(24, 0, 1), "ms": 400},
         {"label": "run →", "f": r(24, 16, 17, 18, 19), "ms": 130},
         {"label": "back", "f": r(24, 8, 9), "ms": 400},
         {"label": "fish", "f": r(24, 24, 25, 26, 27), "ms": 300},
         {"label": "axe", "f": r(24, 32, 33, 34), "ms": 180},
         {"label": "cheer", "f": r(24, 40, 0), "ms": 350},
     ]},
]

meta = json.load(open(os.path.join(HERE, "clean", "gemini_sheet.json"), encoding="utf-8"))
P = meta["poses"]
def g(pose, d):
    return r(40, *P[pose][d])
gem_anims = [
    {"label": "idle", "f": g("idle", "down"), "ms": 420},
    {"label": "walk ↓", "f": g("walk", "down"), "ms": 150},
    {"label": "walk →", "f": g("walk", "side"), "ms": 150},
    {"label": "walk ←", "f": g("walk", "side"), "ms": 150, "flip": True},
    {"label": "walk ↑", "f": g("walk", "up"), "ms": 150},
    {"label": "chop →", "f": g("swing", "side"), "ms": 190, "tool": "axe",
     "hands": [[9, 12, 150], [33, 24, -15], [30, 31, -70]]},
    {"label": "chop ↓", "f": g("swing", "down"), "ms": 190, "tool": "axe",
     "hands": [[20, 8, 95], [20, 30, -90], [20, 33, -110]]},
    {"label": "fish →", "f": g("fish", "side"), "ms": 320, "tool": "rod",
     "hands": [[24, 16, 120], [32, 22, 25], [31, 24, 35], [31, 23, 45]]},
    {"label": "sweep →", "f": g("sweep", "side"), "ms": 220},
    {"label": "water →", "f": g("pour", "side"), "ms": 300},
    {"label": "pick up", "f": g("bend", "down"), "ms": 320},
    {"label": "carry ↓", "f": g("carry", "down"), "ms": 150},
    {"label": "carry →", "f": g("carry", "side"), "ms": 150},
]
sources.append({"name": "Gemini (cleaned)", "note": "Nano Banana 3 in Gemini, cleaned to a 40×40 grid. 72 frames, 3 directions, empty hands.",
                "img": b64(Image.open(os.path.join(HERE, "clean", "gemini_sheet.png")).convert("RGBA")), "cell": 40, "scale": 3,
                "anims": gem_anims})

if len(sys.argv) > 2 and os.path.exists(sys.argv[2]):
    fl = Image.open(sys.argv[2]).convert("RGBA")
    cols = fl.width // 40
    n = cols * (fl.height // 40)
    fr = [i for i in range(n) if fl.crop((i % cols * 40, i // cols * 40, i % cols * 40 + 40, i // cols * 40 + 40)).getbbox()]
    sources.append({"name": "Google Flow (cleaned)", "note": "Same request in Flow (also Nano Banana 3), cleaned like Gemini's. Tools painted in; one sheet, mostly facing you or right.",
                    "img": b64(fl), "cell": 40, "scale": 3, "cols": cols,
                    "anims": [{"label": lab, "f": [[i % cols * 40, i // cols * 40] for i in idx], "ms": ms, **({"flip": True} if fl_ else {})}
                              for lab, idx, ms, fl_ in [
                                  ("idle", [0, 1], 420, False), ("walk ↓", [2, 3, 4, 5], 150, False), ("cheer", [6, 7], 300, False),
                                  ("run →", [8, 9, 10, 11], 140, False), ("run ←", [8, 9, 10, 11], 140, True),
                                  ("axe →", [12, 13, 14], 190, False), ("pick up", [15, 0], 380, False), ("back", [16, 17], 420, False),
                                  ("fish →", [18, 19, 20, 21], 320, False), ("carry", [22, 23], 220, False)]]})

# the new version goes first
mine = json.load(open(os.path.join(ASSETS, "sprites", "onionlings.json"), encoding="utf-8"))
CW, CH = mine["cell"]
names = {"idle": "idle", "walk": "walk", "carry": "carry", "chop": "chop", "mine": "mine", "till": "till", "cut": "cut weeds",
         "water": "water", "fish": "fish", "pickup": "pick up", "sow": "sow", "cheer": "cheer"}
groups = []
for title, d in (("Facing you", "down"), ("Facing right (flipped for left)", "side"), ("Facing away", "up")):
    an = []
    for pose, dirs in mine["poses"].items():
        e = dirs[d]
        a = {"label": names[pose], "f": [[x["frame"] % mine["columns"] * CW, x["frame"] // mine["columns"] * CH] for x in e],
             "t": [x["ms"] for x in e]}
        if pose == "fish":
            a["tip"] = [x["tip"] for x in e]
            a["dir"] = d
        an.append(a)
    groups.append({"title": title, "anims": an})
sources.insert(0, {"name": "Claude, new version", "winner": True, "cell": CW, "cellH": CH, "scale": 3, "groups": groups,
                   "note": f"Same look, more detail, all drawn by code: {sum(len(x) for q in mine['poses'].values() for x in q.values())} frames, 12 jobs, 3 directions and their own tools.",
                   "img": b64(Image.open(os.path.join(ASSETS, "sprites", "onionlings.png"))),
                   "img2": b64(Image.open(os.path.join(HERE, "clean", "claude_empty_hands.png")))})

tools = Image.open(TOOLS).convert("RGBA")
axe = b64(tools.crop((80, 160, 96, 176)))

HTML = """<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>G-Core helper sprites: compare</title>
<meta name="claude:search" content="A side-by-side comparison of five pixel-art sprite sheets for a small leafy forest-spirit helper in a farming game. Each source plays its animations on grass: walking, chopping, fishing, carrying. Viewers can shift the hood colour, toggle tools in the hands, and change speed and size.">
<style>
:root{--bg:#f4efe3;--ink:#2d2418;--muted:#6f6352;--card:#fffaf0;--line:#e2d6bf;--grass:#5f8a4a;--accent:#7a9a2e}
@media (prefers-color-scheme:dark){:root{--bg:#1c1a15;--ink:#efe6d4;--muted:#a99c86;--card:#26231c;--line:#3a352a;--grass:#4a6e3a;--accent:#b5cc5a}}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--ink);font:15px/1.5 system-ui,-apple-system,"Segoe UI",sans-serif}
header{padding:28px 32px 8px;max-width:1300px;margin:auto}h1{margin:0 0 4px;font-size:24px}header p{margin:0;color:var(--muted)}
.bar{position:sticky;top:0;z-index:5;background:var(--bg);border-bottom:1px solid var(--line);padding:12px 32px;display:flex;gap:22px;flex-wrap:wrap;align-items:center;max-width:1300px;margin:auto}
.bar label{display:flex;gap:8px;align-items:center;color:var(--muted);font-size:14px}
.sw{display:flex;gap:6px}.sw button{width:26px;height:26px;border-radius:50%;border:2px solid transparent;cursor:pointer}
.sw button.on{border-color:var(--ink)}
main{max-width:1300px;margin:auto;padding:18px 32px 60px;display:grid;gap:22px}
.card{background:var(--card);border:1px solid var(--line);border-radius:14px;padding:16px 18px}
.card h2{margin:0;font-size:18px;display:flex;gap:10px;align-items:center}.card .note{color:var(--muted);margin:2px 0 12px;font-size:14px}
.tag{font-size:12px;background:var(--accent);color:#fff;border-radius:99px;padding:1px 9px}
.card h3{font-size:14px;margin:14px 0 6px;color:var(--muted);font-weight:600}
.grid{display:flex;flex-wrap:wrap;gap:10px}
.cell{background:var(--grass);border-radius:10px;padding:6px 6px 4px;display:flex;flex-direction:column;align-items:center}
.cell span{color:#f3f0e0;font-size:12px}
canvas{image-rendering:pixelated;display:block}
</style></head><body>
<header><h1>G-Core helper sprites: which one fits?</h1>
<p>Every source animated on grass at game-like size. Colour and tools apply live. The new version is at the top, with its own small tools.</p></header>
<div class="bar">
 <label>Colour <span class="sw" id="sw"></span></label>
 <label><input type="checkbox" id="tools" checked> Tools in hands</label>
 <label>Speed <input type="range" id="speed" min="0.4" max="2" step="0.1" value="1"></label>
 <label>Size <input type="range" id="size" min="2" max="6" step="1" value="3"></label>
</div>
<main id="main"></main>
<script>
const SOURCES=__SOURCES__;const AXE="__AXE__";
const COLORS=[["Leaf",0],["Mint",55],["Sky",130],["Lilac",185],["Peach",-65],["Honey",-28],["Rainbow","r"]];
let hue=0,rainbow=false,speed=1,size=3,tools=true;
const sw=document.getElementById('sw');
COLORS.forEach(([n,h],i)=>{const b=document.createElement('button');b.title=n;
 b.style.background=h==='r'?'conic-gradient(red,orange,yellow,lime,cyan,blue,violet,red)':`hsl(${82+h},55%,55%)`;
 if(!i)b.classList.add('on');b.onclick=()=>{sw.querySelectorAll('button').forEach(x=>x.classList.remove('on'));b.classList.add('on');rainbow=h==='r';hue=rainbow?0:h;recolorAll();};sw.appendChild(b);});
document.getElementById('tools').onchange=e=>tools=e.target.checked;
document.getElementById('speed').oninput=e=>speed=+e.target.value;
document.getElementById('size').oninput=e=>{size=+e.target.value;build();};
function rgb2hsl(r,g,b){r/=255;g/=255;b/=255;const M=Math.max(r,g,b),m=Math.min(r,g,b);let h=0,s=0,l=(M+m)/2;
 if(M!==m){const d=M-m;s=l>.5?d/(2-M-m):d/(M+m);h=M===r?(g-b)/d+(g<b?6:0):M===g?(b-r)/d+2:(r-g)/d+4;h*=60;}return[h,s,l];}
function hsl2rgb(h,s,l){h=((h%360)+360)%360/360;const f=(p,q,t)=>{t=(t+1)%1;return t<1/6?p+(q-p)*6*t:t<.5?q:t<2/3?p+(q-p)*(2/3-t)*6:p};
 if(!s)return[l*255,l*255,l*255];const q=l<.5?l*(1+s):l+s-l*s,p=2*l-q;return[f(p,q,h+1/3)*255,f(p,q,h)*255,f(p,q,h-1/3)*255];}
const imgs={},tinted={},imgs2={},tinted2={};const axe=new Image();axe.src=AXE;
function recolor(src,shift){const c=document.createElement('canvas');c.width=src.width;c.height=src.height;const x=c.getContext('2d');x.drawImage(src,0,0);
 if(!shift)return c;const d=x.getImageData(0,0,c.width,c.height),a=d.data;
 for(let i=0;i<a.length;i+=4){if(!a[i+3])continue;const[h,s,l]=rgb2hsl(a[i],a[i+1],a[i+2]);
  if(h>=48&&h<=150&&s>.22&&l>.18&&l<.92){const[r,g,b]=hsl2rgb(h+shift,s,l);a[i]=r;a[i+1]=g;a[i+2]=b;}}x.putImageData(d,0,0);return c;}
function recolorAll(){SOURCES.forEach((s,k)=>{if(imgs[k])tinted[k]=recolor(imgs[k],hue);if(imgs2[k])tinted2[k]=recolor(imgs2[k],hue);});}
let cells=[];
function build(){const main=document.getElementById('main');main.innerHTML='';cells=[];
 SOURCES.forEach((s,k)=>{const card=document.createElement('section');card.className='card';
  card.innerHTML=`<h2>${s.name}${s.winner?'<span class="tag">current pick</span>':''}</h2><p class="note">${s.note}</p>`;
  main.appendChild(card);
  const sc=Math.max(1,Math.round(size*(s.cell===24?1.4:1)));
  (s.groups||[{anims:s.anims}]).forEach(g=>{if(g.title){const h=document.createElement('h3');h.textContent=g.title;card.appendChild(h);}
  const grid=document.createElement('div');grid.className='grid';card.appendChild(grid);
  g.anims.forEach(a=>{a.total=a.t?a.t.reduce((p,q)=>p+q,0):0;const cell=document.createElement('div');cell.className='cell';const cv=document.createElement('canvas');
   cv.width=s.cell*sc;cv.height=(s.cellH||s.cell)*sc;cell.appendChild(cv);const lb=document.createElement('span');lb.textContent=a.label;cell.appendChild(lb);grid.appendChild(cell);
   cells.push({k,s,a,cv,sc,ctx:cv.getContext('2d')});});});});}
SOURCES.forEach((s,k)=>{const im=new Image();im.onload=()=>{imgs[k]=im;tinted[k]=recolor(im,hue);};im.src=s.img;if(s.img2){const j=new Image();j.onload=()=>{imgs2[k]=j;tinted2[k]=recolor(j,hue);};j.src=s.img2;}});
// fishing line and bobber, the part the mod draws itself
function line(ctx,a,i,sc,t){const[x,y]=a.tip[i],up=a.dir==='up',by=up?Math.max(3,y-3):Math.min(37,y+[0,9,13,12,6][i]),bx=Math.min(45,x+(up?3:2));
 ctx.fillStyle='rgba(245,240,225,.85)';const n=Math.max(Math.abs(bx-x),Math.abs(by-y));
 for(let q=0;q<=n;q++)ctx.fillRect(Math.round(x+(bx-x)*q/n)*sc,Math.round(y+(by-y)*q/n)*sc,Math.max(1,sc/2),sc);
 const b=Math.round(by+(i===2?Math.sin(t/260)*.6:0));ctx.fillStyle='#3e1626';ctx.fillRect((bx-1)*sc,(b-1)*sc,3*sc,3*sc);ctx.fillStyle='#e8524e';ctx.fillRect(bx*sc,b*sc,sc,sc);}
let t0=performance.now();
function tick(now){const t=(now-t0)*speed;if(rainbow){hue=(t/25)%360;if(Math.floor(t/120)!==tick.last){tick.last=Math.floor(t/120);recolorAll();}}
 for(const c of cells){const{s,a,cv,ctx,sc,k}=c;ctx.clearRect(0,0,cv.width,cv.height);ctx.imageSmoothingEnabled=false;const src=!tools&&tinted2[k]?tinted2[k]:tinted[k];if(!src)continue;
  let i;if(a.t){let q=t%a.total;i=0;while(q>=a.t[i]){q-=a.t[i];i++;}}else i=Math.floor(t/a.ms)%a.f.length;const[fx,fy]=a.f[i];ctx.save();if(a.flip){ctx.translate(cv.width,0);ctx.scale(-1,1);}
  const hand=tools&&a.tool&&a.hands?a.hands[i%a.hands.length]:null;
  const drawTool=()=>{const[hx,hy,ang]=hand;ctx.save();ctx.translate(hx*sc,hy*sc);
   if(a.tool==='axe'){ctx.rotate(-(ang-45)*Math.PI/180);const k2=sc*0.75;ctx.drawImage(axe,-1.5*k2,-14.5*k2,16*k2,16*k2);}
   else{ctx.rotate(-ang*Math.PI/180);ctx.fillStyle='#7a4a24';ctx.fillRect(0,-sc*0.5,sc*16,sc);ctx.fillStyle='#e8e0c8';ctx.fillRect(sc*16,-sc*0.25,sc*0.5,sc*0.5);}
   ctx.restore();};
  const behind=hand&&a.tool==='axe'&&i===0;
  if(hand&&behind)drawTool();
  const ch=s.cellH||s.cell;
  if(a.tip&&tools&&i>0)line(ctx,a,i,sc,t);
  ctx.drawImage(src,fx,fy,s.cell,ch,0,0,s.cell*sc,ch*sc);
  if(hand&&!behind)drawTool();
  ctx.restore();}
 requestAnimationFrame(tick);}
build();requestAnimationFrame(tick);
</script></body></html>"""

out = HTML.replace("__SOURCES__", json.dumps(sources)).replace("__AXE__", axe)
open(sys.argv[1], "w", encoding="utf-8", newline="\n").write(out)
print("wrote", sys.argv[1], len(out) // 1024, "KB,", len(sources), "sources")
