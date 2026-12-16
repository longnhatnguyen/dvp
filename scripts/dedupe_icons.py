"""Bỏ icon một dòng bị khai báo trùng tên trong icon.ts (giữ bản đầu). In tên đã bỏ."""
import sys, pathlib, re
p = pathlib.Path(sys.argv[1]); raw = p.read_bytes().decode('utf-8'); eol = '\r\n' if '\r\n' in raw else '\n'
seen, out, removed = set(), [], []
for ln in raw.replace('\r\n', '\n').split('\n'):
    one = re.match(r"^  ('?[\w-]+'?): \[.*\],\s*$", ln)
    multi = re.match(r"^  ('?[\w-]+'?): \[\s*$", ln)
    if one:
        k = one.group(1).strip("'")
        if k in seen: removed.append(k); continue
        seen.add(k)
    elif multi:
        seen.add(multi.group(1).strip("'"))
    out.append(ln)
if removed:
    p.write_bytes('\n'.join(out).replace('\n', eol).encode('utf-8'))
print(' '.join(removed))
