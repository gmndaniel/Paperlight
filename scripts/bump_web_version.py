"""Set the web edition to the next patch after origin/main."""

import re
import subprocess
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
INDEX = ROOT / "docs" / "index.html"
VERSION = rb'(<meta name="paperlight-web-version" content=")([0-9]+\.[0-9]+\.[0-9]+)(">)'


def version_in(html):
    matches = list(re.finditer(VERSION, html))
    if len(matches) != 1:
        raise SystemExit("Expected exactly one Paperlight web version in docs/index.html.")
    return matches[0].group(2)


published = subprocess.check_output(
    ["git", "show", "origin/main:docs/index.html"], cwd=ROOT
)
current = version_in(published)
major, minor, patch = current.decode("ascii").split(".")
next_version = f"{major}.{minor}.{int(patch) + 1}".encode("ascii")

html = INDEX.read_bytes()
if version_in(html) not in (current, next_version):
    raise SystemExit("Local web version differs from origin/main and its next patch.")

updated = re.sub(VERSION, lambda match: match[1] + next_version + match[3], html)
for asset in (b"style.css", b"app.mjs"):
    pattern = rb'("' + re.escape(asset) + rb'\?v=)[^"]+(")'
    updated, count = re.subn(pattern, lambda match: match[1] + next_version + match[2], updated)
    if count != 1:
        raise SystemExit(f"Expected exactly one cache key for {asset.decode('ascii')}.")

if updated != html:
    INDEX.write_bytes(updated)
print(f"Paperlight Web {next_version.decode('ascii')} is ready to publish.")
