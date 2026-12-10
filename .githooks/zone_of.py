"""Highest zone among the paths a commit touches, read from the AGENTS.md zone table. The longest table
path that matches a file decides its zone; a file under sim.tests/ takes the zone of sim/; files the
table does not name claim no zone. Prints "<zone> <path>" for the highest, or nothing.
Usage: python3 -I zone_of.py <repo> [--amend | <path>...]   (no paths: the staged diff against HEAD, or HEAD^ for an amend)
"""
import fnmatch, os, re, subprocess, sys

repo, args = sys.argv[1], sys.argv[2:]
git = lambda *a: subprocess.run(["git", "-C", repo, *a], capture_output=True, text=True).stdout


def expand(token):
    m = re.search(r"\{([^{}]*)\}", token)
    if not m:
        return [token]
    return [t for alt in m.group(1).split(",") for t in expand(token.replace(m.group(0), alt, 1))]


table = []
for row in open(os.path.join(repo, "AGENTS.md"), encoding="utf8"):
    m = re.match(r"\| \*\*(\d) ", row)
    if m:
        cell = row.split("|")[2]
        for token in re.findall(r"`([^`]+)`", cell):
            for p in expand(token):
                table.append((p, int(m.group(1))))


def zone(path):
    path = re.sub(r"^sim\.tests/", "sim/", path)
    hits = [(len(p), z) for p, z in table if (path.startswith(p) if p.endswith("/") else fnmatch.fnmatch(path, p))]
    return max(hits)[1] if hits else 0


paths = [a for a in args if a != "--amend"] or git("diff", "--cached", "--name-only", "HEAD^" if "--amend" in args else "HEAD").split("\n")
top = max(((zone(p), p) for p in paths if p), default=(0, ""))
if top[0]:
    print(*top)
