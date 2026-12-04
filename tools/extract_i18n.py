"""Collects the English menu text from the C# source into ValleyTools/i18n/default.json.

Stardew G-Core looks translations up by the English text itself, so the keys are the English
strings and default.json maps each one to itself. To translate, copy default.json to e.g.
fr.json and change only the values.

python tools/extract_i18n.py
"""
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent / "ValleyTools"
LITERAL = re.compile(r'(?<![$@\w])"((?:[^"\\\n]|\\.)*)"')
SKIP_LINE = re.compile(r'Monitor\.|LogOnce|\.Log\(|Keywords\s*=|playSound|changeMusicTrack|ModData|modData|GetApi|Helper\.Data|LoadString|\[Obsolete')
ID_LIKE = re.compile(r'^[\w.\-:/()\[\]]+$')


def wanted(text: str) -> bool:
    if len(text) < 2 or not re.search(r'[A-Za-z]', text):
        return False
    if text.startswith(('(O)', '(W)', '(T)', '(BC)', '(F)', 'assets/', 'Data/', 'Maps/', 'portrait:', 'item:', 'K4rthus')):
        return False
    if ' ' not in text:
        # single words: only capitalised plain words (button and choice names), not ids
        return bool(re.fullmatch(r"[A-Z][a-z]+[!?.]?|[A-Z][a-z]+'s|x\d+", text))
    if ID_LIKE.match(text):
        return False
    if re.fullmatch(r'[a-z0-9 ]+', text) and text.count(' ') >= 3:
        return False  # search keywords
    if '{' in text or '#$' in text:
        return False
    return True


def main():
    found = {}
    seen = set()
    for file in sorted(list(ROOT.glob('Features/*.cs')) + list(ROOT.glob('Framework/*.cs')) + [ROOT / 'ModEntry.cs']):
        for line in file.read_text(encoding='utf-8').splitlines():
            stripped = line.strip()
            if stripped.startswith('//') or stripped.startswith('///') or SKIP_LINE.search(line):
                continue
            for m in LITERAL.finditer(line):
                text = bytes(m.group(1), 'utf-8').decode('unicode_escape') if '\\' in m.group(1) else m.group(1)
                # SMAPI translation keys are case-insensitive: keep the first spelling only
                if wanted(text) and text.lower() not in seen:
                    seen.add(text.lower())
                    found[text] = text
    out = ROOT / 'i18n'
    out.mkdir(exist_ok=True)
    data = {k: found[k] for k in sorted(found, key=str.lower)}
    (out / 'default.json').write_text(json.dumps(data, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(len(data), 'strings ->', out / 'default.json')


if __name__ == '__main__':
    main()
