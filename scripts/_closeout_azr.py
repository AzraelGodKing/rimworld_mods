import json
import re
from pathlib import Path

prs = json.loads(Path("prs-nov.json").read_text(encoding="utf-8"))
ids = set()
for p in prs:
    if (p.get("mergedAt") or "") < "2026-11-01":
        continue
    text = (p.get("title") or "") + "\n" + (p.get("body") or "")
    ids.update(re.findall(r"AZR-\d+", text))
out = Path("azr-from-prs.txt")
out.write_text("\n".join(sorted(ids, key=lambda x: int(x.split("-")[1]))), encoding="utf-8")
print(len(ids), "ids ->", out)
