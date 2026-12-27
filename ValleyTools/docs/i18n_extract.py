"""Writes i18n/default.json: everything tools/extract_i18n.py finds, plus the text built from parts.

Text built from parts goes through Tr.F($"Ready in {days} days") and is translated with numbered gaps instead of the
values: "Ready in {0} days". This adds those keys, and the words written inside the gaps. Existing keys never change.

python ValleyTools/docs/i18n_extract.py
"""
import json
import re
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT.parent / 'tools'))
import extract_i18n  # noqa: E402

CODE_LINE = re.compile(r'Monitor|LogOnce|Log\(|TryPatch|playSound|localSound|[mM]odData|LoadString|GetApi|Helper\.|throw |Console|GetMethod|AccessTools|Regex|'
                       r'nameof|\.Data|StartsWith|EndsWith|Contains\(|== "|IndexOf|Guard\(|Split\(|Replace\(')
OPEN = re.compile(r'(\$@|@\$|\$|@)?"')


def literals(s):
    """Every string literal as (start, interpolated, parts); parts are text, or (end format) tuples for the gaps."""
    out, n = [], len(s)

    def code(i, in_gap):
        depth = 0
        while i < n:
            if s.startswith('//', i):
                i = s.find('\n', i)
                if i < 0:
                    return n, ''
                continue
            if s.startswith('/*', i):
                i = s.index('*/', i) + 2
                continue
            c = s[i]
            if c == "'":
                i += 1
                while s[i] != "'":
                    i += 2 if s[i] == '\\' else 1
                i += 1
                continue
            m = OPEN.match(s, i)
            if m:
                i = string(i, m.group(1) or '')
                continue
            if in_gap:
                if c in '([{':
                    depth += 1
                elif c in ')]':
                    depth -= 1
                elif c == '}':
                    if depth == 0:
                        return i, ''
                    depth -= 1
                elif c == ':' and depth == 0 and s[i - 1] != ':' and s[i + 1] != ':':
                    end = s.index('}', i)
                    return end, s[i:end]
            i += 1
        return i, ''

    def string(start, prefix):
        i, verbatim, gaps = start + len(prefix) + 1, '@' in prefix, '$' in prefix
        parts, text = [], ''
        while True:
            c = s[i]
            if c == '"':
                if verbatim and s[i + 1] == '"':
                    text += '"'
                    i += 2
                    continue
                break
            if c == '\\' and not verbatim:
                text += {'n': '\n', 't': '\t', '"': '"', '\\': '\\'}.get(s[i + 1], s[i:i + 2])
                i += 2
                continue
            if gaps and c == '{' and s[i + 1] != '{':
                parts.append(text)
                text = ''
                i, fmt = code(i + 1, True)
                parts.append((fmt,))
                i += 1
                continue
            if gaps and c in '{}':
                text += c * 2
                i += 2
                continue
            text += c
            i += 1
        parts.append(text)
        out.append((start, i + 1, gaps, parts))
        return i + 1

    code(0, False)
    return out


def main():
    extract_i18n.main()
    path = ROOT / 'i18n' / 'default.json'
    data = json.loads(path.read_text(encoding='utf-8'))
    files = {f: f.read_text(encoding='utf-8-sig') for f in sorted([*ROOT.glob('Features/*.cs'), *ROOT.glob('Framework/*.cs'), ROOT / 'ModEntry.cs'])}
    files = {f: (s, literals(s)) for f, s in files.items()}
    # the line-by-line search above also catches bits of code between two texts on one line: keep only real texts
    real = {parts[0] for _, found in files.values() for _, _, gaps, parts in found if not gaps}
    data = {k: v for k, v in data.items() if k in real}
    seen = {k.lower() for k in data}
    uses = Counter(parts[0] for _, found in files.values() for _, _, gaps, parts in found if not gaps)

    def add(text):
        if text.strip() and text.lower() not in seen:
            seen.add(text.lower())
            data[text] = text

    for s, found in files.values():
        spans = []
        for start, end, gaps, parts in found:
            before = s[max(0, start - 6):start]
            if gaps and before.endswith('Tr.F('):
                number, key = 0, ''
                for part in parts:
                    if isinstance(part, tuple):
                        key += '{%d%s}' % (number, part[0])
                        number += 1
                    else:
                        key += part
                add(key)
                spans.append((start, end))
            elif not gaps and before.endswith('Tr.T('):
                add(parts[0])
        for start, end, gaps, parts in found:  # plain words inside the gaps, such as "day" or "days"
            if not gaps and any(a < start and end < b for a, b in spans) and re.search('[A-Za-z]{2}', parts[0]) \
                    and not re.search(r'(==|!=|\bis|\()\s*$', s[max(0, start - 12):start]) and not re.fullmatch(r'[\w]+[._(][\w.()]*', parts[0]):
                add(parts[0])
    for s, found in files.values():
        # names and descriptions the line-by-line search skips: it leaves out every line that also has search words on it,
        # and every one-word name with a hyphen ("Auto-mine")
        for start, end, gaps, parts in found:
            text = parts[0]
            line = s[s.rfind('\n', 0, start) + 1:(s.find('\n', end) + 1 or len(s)) - 1].strip()
            if gaps or line.startswith('//') or CODE_LINE.search(line) or re.search(r'Keywords\s*=\s*$', s[max(0, start - 14):start]):
                continue
            if re.fullmatch(r'[A-Z][a-z]+-[a-z]+', text) or ' ' in text.strip() and re.search('[A-Z]', text) and re.search('[a-z]{2}', text):
                add(text)
        # a long text written as "one part " + "and another" is one text to the game: list it whole, not in bits
        i = 0
        while i < len(found):
            j = i
            while j + 1 < len(found) and not found[j][2] and not found[j + 1][2] and re.fullmatch(r'\s*\+\s*', s[found[j][1]:found[j + 1][0]]):
                j += 1
            line = s[s.rfind('\n', 0, found[i][0]) + 1:found[i][0]]
            if j > i and not CODE_LINE.search(line):
                bits = [f[3][0] for f in found[i:j + 1]]
                whole = ''.join(bits)
                if any(b.lower() in seen for b in bits):
                    for b in bits:
                        if uses[b] == 1:
                            data.pop(b, None)
                    add(whole)
            i = j + 1
    path.write_text(json.dumps({k: data[k] for k in sorted(data, key=str.lower)}, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(len(data), 'strings with the ones built from parts')


if __name__ == '__main__':
    main()
