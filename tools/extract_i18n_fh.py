"""Collects the player-visible English text of Fear and Hunger into FearAndHunger/i18n/default.json.

Fear and Hunger looks translations up by the English text itself (see FearAndHunger/Tr.cs), so the keys
are the English strings and default.json maps each one to itself. Every string literal passed to
Tr.T("...") or Tr.N("...") is collected; nothing else is. To translate, copy default.json to e.g.
fr.json and change only the values (keep {{tokens}} and the @ player-name placeholder).

python tools/extract_i18n_fh.py
"""
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent / "FearAndHunger"
# Tr.T("...") / Tr.N("..."), with or without a tokens argument after the literal
CALL = re.compile(r'\bTr\.[TN]\(\s*"((?:[^"\\\n]|\\.)*)"')
ESCAPES = {'n': '\n', 't': '\t', '"': '"', '\\': '\\', "'": "'", '0': '\0'}


def unescape(text: str) -> str:
    return re.sub(r'\\(.)', lambda m: ESCAPES.get(m.group(1), m.group(0)), text)


def main():
    found = {}
    by_lower = {}
    clashes = []
    for file in sorted(p for p in ROOT.glob('*.cs')):
        for line in file.read_text(encoding='utf-8').splitlines():
            if line.strip().startswith('//'):
                continue
            for m in CALL.finditer(line):
                text = unescape(m.group(1))
                low = text.lower()
                if low in by_lower and by_lower[low] != text:
                    clashes.append((by_lower[low], text, file.name))
                    continue
                by_lower[low] = text
                found[text] = text
    if clashes:
        # SMAPI translation keys are case-insensitive: two keys differing only by case would share one translation
        for a, b, f in clashes:
            print(f'Case clash: "{a}" vs "{b}" ({f}). Reword one of them.', file=sys.stderr)
        sys.exit(1)
    out = ROOT / 'i18n'
    out.mkdir(exist_ok=True)
    data = {k: found[k] for k in sorted(found, key=lambda k: (k.lower(), k))}
    (out / 'default.json').write_text(json.dumps(data, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(len(data), 'strings ->', out / 'default.json')


if __name__ == '__main__':
    main()
