"""Collects the English text of Outfit Perks into OutfitPerks/i18n/default.json.

Outfit Perks looks translations up by the English text itself, so the keys are the English
strings and default.json maps each one to itself. Only the string literals passed to Tr.T("...")
(text shown as is) and Tr.N("...") (names stored as data, such as set names, translated later)
are collected. Text with {{tokens}} is a template: keep the tokens as they are in a translation.
To translate, copy default.json to e.g. fr.json and change only the values.

python tools/extract_i18n_op.py
"""
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent / "OutfitPerks"
CALL = re.compile(r'\bTr\.[TN]\(\s*"((?:[^"\\\n]|\\.)*)"')


def main():
    found = {}
    seen = {}
    for file in sorted(ROOT.glob('*.cs')):
        for line in file.read_text(encoding='utf-8').splitlines():
            if line.strip().startswith('//'):
                continue
            for m in CALL.finditer(line):
                text = json.loads('"' + m.group(1) + '"')
                key = text.lower()
                # SMAPI translation keys are case-insensitive: two spellings of one key would clash
                if key in seen and seen[key] != text:
                    sys.exit(f'Keys differ only by case: "{seen[key]}" and "{text}"')
                seen[key] = text
                found[text] = text
    out = ROOT / 'i18n'
    out.mkdir(exist_ok=True)
    data = {k: found[k] for k in sorted(found, key=lambda k: (k.lower(), k))}
    (out / 'default.json').write_text(json.dumps(data, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(len(data), 'strings ->', out / 'default.json')


if __name__ == '__main__':
    main()
