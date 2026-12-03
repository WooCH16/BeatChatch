#!/usr/bin/env python3
"""Scenario cache: run only the checks whose inputs changed since they last passed.

A scenario is one check: an EditMode test class (found automatically) or a Play-mode check (listed in scenarios.json,
its harness kept under Tools/scenarios/play). Each one watches a set of files. When a scenario passes, the hash of every
file it watches is stored; on the next `status` it is "fresh" (skip it) if none of them changed, "stale" if one did, and
"new" if it never passed.

  python Tools/scenarios/scenarios.py status            what is stale or new (and which files changed), plus the
                                                        EditMode test names to pass to the test runner
  python Tools/scenarios/scenarios.py show <id>         a Play harness with its parameters filled in
  python Tools/scenarios/scenarios.py verify <id> TEXT  mark <id> passed if the console TEXT matches its `expect`
  python Tools/scenarios/scenarios.py mark <id>...      mark scenarios passed (after a run you have read)
  python Tools/scenarios/scenarios.py forget <id>...|--all   make them run again

EditMode watches: the test file, every script it reaches by type name (followed to the end), the "Assets/..." paths named
in those files, and, when the test opens scenes or loads assets, the asset folders in ASSET_ROOTS. Play scenarios watch
exactly the globs listed in the manifest plus their harness. Marking hashes the files at that moment, so mark right after
the run. A file touched without changing its bytes stays fresh. Deleting the cache only makes everything run again.
"""
import argparse
import hashlib
import json
import re
import sys
from pathlib import Path

SCRIPT_ROOTS = ["Assets/_Project/Scripts", "Assets/_Project/Editor"]
TEST_ROOT = "Assets/_Project/Tests"
ASSET_ROOTS = ["Assets/_Project/Data", "Assets/_Project/Animations", "Assets/_Project/Scenes",
               "Assets/_Project/Art/Animals", "Assets/_Project/Art/Player", "Assets/_Project/Art/Map"]
ASSET_API = re.compile(r"AssetDatabase|OpenScene|LoadAssetAtPath|FindAssets")
TOKEN = re.compile(r"[A-Za-z_]\w*")
ASSET_LITERAL = re.compile(r'"(Assets/[^"]+)"')
# Comments and string/char literals; strings come first in the alternation so a // inside a string is not a comment.
NOT_CODE = re.compile(r'"(?:\\.|[^"\\\n])*"|\'(?:\\.|[^\'\\\n])*\'|//[^\n]*|/\*.*?\*/', re.S)
CLASS = re.compile(r"\bclass\s+(\w+)")
DECLARED = re.compile(r"\b(?:class|struct|enum|interface|record)\s+(\w+)")
NAMESPACE = re.compile(r"\bnamespace\s+([\w.]+)")
ROOT = Path(__file__).resolve().parents[2]
MANIFEST = Path(__file__).resolve().parent / "scenarios.json"
CACHE = ROOT / ".superpowers" / "sdd" / "scenario-cache.json"


def rel(root, p):
    return p.relative_to(root).as_posix()


def read(p):
    return p.read_text(encoding="utf-8", errors="replace")


def expand(root, spec):
    """Files a watch entry stands for: a file, a folder (all its files) or a glob; script .meta files never count."""
    found = []
    if any(c in spec for c in "*?["):
        found = [p for p in root.glob(spec) if p.is_file()]
    else:
        p = root / spec
        if p.is_dir():
            found = [q for q in p.rglob("*") if q.is_file()]
        elif p.is_file():
            found = [p]
    # A script's .meta is only Unity bookkeeping; an asset's .meta holds its import settings, so it counts (and an asset
    # named directly brings its own .meta along).
    found += [p.with_name(p.name + ".meta") for p in found if (p.with_name(p.name + ".meta")).is_file()]
    return [p for p in dict.fromkeys(found) if not p.name.endswith(".cs.meta")]


class Sources:
    """The scripts of the project by type name, and what each one mentions."""

    def __init__(self, root):
        self.root = root
        self.types = {}
        self._tokens = {}
        for r in SCRIPT_ROOTS:
            for p in sorted((root / r).rglob("*.cs")):
                # A type is found by its file name (partial classes: BeatX.Part.cs is BeatX) and by every type the file
                # declares (BeatCommandRunner.cs also declares CommandKind and BeatTiming).
                names = {p.name.split(".")[0], *DECLARED.findall(NOT_CODE.sub(" ", read(p)))}
                for n in names:
                    self.types.setdefault(n, []).append(p)

    def tokens(self, p):
        """Identifiers the code uses; comments and string contents do not count (a type named only there is no dependency)."""
        if p not in self._tokens:
            self._tokens[p] = set(TOKEN.findall(NOT_CODE.sub(" ", read(p))))
        return self._tokens[p]

    def closure(self, start_files):
        seen, queue, files = set(), list(start_files), []
        while queue:
            p = queue.pop()
            for name in self.tokens(p):
                if name in self.types and name not in seen:
                    seen.add(name)
                    for q in self.types[name]:
                        files.append(q)
                        queue.append(q)
        return files


def test_scenarios(root, sources):
    out = []
    for p in sorted((root / TEST_ROOT).rglob("*.cs")):
        text = read(p)
        if "[Test" not in text and "[UnityTest" not in text:
            continue
        m = CLASS.search(text)
        if not m:
            continue
        ns = NAMESPACE.search(text)
        reach = sources.closure([p])
        watched = {p, *reach}
        for f in [p, *reach]:
            for lit in ASSET_LITERAL.findall(read(f)):
                watched.update(expand(root, lit))
        if ASSET_API.search(text):
            for r in ASSET_ROOTS:
                watched.update(expand(root, r))
        out.append({"id": "edit:" + m.group(1), "kind": "edit", "full_name": (ns.group(1) + "." if ns else "") + m.group(1),
                    "watches": sorted(rel(root, f) for f in watched)})
    return out


def fill(value, entry):
    """Replaces {key} with the entry's value (keeping its type when the whole string is the key); other braces, such as
    a regex's {2}, stay as they are."""
    if isinstance(value, str):
        whole = re.fullmatch(r"\{(\w+)\}", value)
        if whole and whole.group(1) in entry:
            return entry[whole.group(1)]
        return re.sub(r"\{(\w+)\}", lambda m: str(entry[m.group(1)]) if m.group(1) in entry else m.group(0), value)
    if isinstance(value, list):
        return [fill(v, entry) for v in value]
    if isinstance(value, dict):
        return {k: fill(v, entry) for k, v in value.items()}
    return value


def play_scenarios(root, manifest):
    out = []
    for spec in manifest.get("play", []):
        entries = spec.get("each") or [{}]
        for entry in entries:
            s = {k: fill(v, entry) for k, v in spec.items() if k != "each"}
            files = set(expand(root, s["harness"]))
            for w in [*manifest.get("common_watches", []), *s.get("watches", [])]:
                files.update(expand(root, w))
            out.append({"id": s["id"], "kind": "play", "harness": s["harness"], "params": s.get("params", {}),
                        "expect": s.get("expect", ""), "log_tag": s.get("log_tag", ""), "notes": s.get("notes", ""),
                        "watches": sorted(rel(root, f) for f in files)})
    return out


def discover(root, manifest):
    return test_scenarios(root, Sources(root)) + play_scenarios(root, manifest)


def load_cache(path):
    try:
        return json.loads(Path(path).read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return {"files": {}, "passed": {}}


def save_cache(path, cache):
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    Path(path).write_text(json.dumps(cache, indent=1, sort_keys=True), encoding="utf-8")


def file_hash(root, relpath, memo):
    """sha1 of a file's bytes; (size, mtime) lets an unchanged file skip the read."""
    p = root / relpath
    try:
        stat = p.stat()
    except OSError:
        return "missing"
    key = [stat.st_size, stat.st_mtime_ns]
    m = memo.get(relpath)
    if m and m["key"] == key:
        return m["sha1"]
    sha = hashlib.sha1(p.read_bytes()).hexdigest()
    memo[relpath] = {"key": key, "sha1": sha}
    return sha


def fingerprint(root, watches, memo):
    return {w: file_hash(root, w, memo) for w in watches}


def status(root, found, cache):
    memo = cache.setdefault("files", {})
    result = []
    for s in found:
        now = fingerprint(root, s["watches"], memo)
        before = cache.get("passed", {}).get(s["id"])
        if before is None:
            result.append((s, "new", []))
            continue
        # A file the scenario no longer watches cannot have changed its result (dropping a reference changes the file
        # that held it); one it newly watches is unknown, so it counts.
        # A file that was watched and is gone from disk did change (deleted); the watch list itself shrinking does not.
        changed = sorted({f for f in now if now[f] != before.get(f)} |
                         {f for f in before if f not in now and not (root / f).exists()})
        result.append((s, "stale" if changed else "fresh", changed))
    return result


def mark(root, manifest, cache_path, ids):
    cache = load_cache(cache_path)
    found = {s["id"]: s for s in discover(root, manifest)}
    unknown = [i for i in ids if i not in found]
    if unknown:
        raise SystemExit("unknown scenario(s): " + ", ".join(unknown))
    memo = cache.setdefault("files", {})
    passed = cache.setdefault("passed", {})
    for i in ids:
        passed[i] = fingerprint(root, found[i]["watches"], memo)
    save_cache(cache_path, cache)


def verify(root, manifest, cache_path, sid, text):
    found = {s["id"]: s for s in discover(root, manifest)}
    if sid not in found:
        raise SystemExit("unknown scenario: " + sid)
    expect = found[sid].get("expect") or ""
    if not expect or not re.search(expect, text, re.DOTALL):
        return False
    mark(root, manifest, cache_path, [sid])
    return True


def show(root, manifest, sid):
    found = {s["id"]: s for s in discover(root, manifest)}
    s = found[sid]
    code = read(root / s["harness"])
    for k, v in s["params"].items():
        code = code.replace("@@%s@@" % k, str(v))
    return code


def forget(cache_path, ids):
    cache = load_cache(cache_path)
    if ids == ["--all"]:
        cache["passed"] = {}
    else:
        for i in ids:
            cache.get("passed", {}).pop(i, None)
    save_cache(cache_path, cache)


def load_manifest(path=MANIFEST):
    return json.loads(Path(path).read_text(encoding="utf-8")) if Path(path).exists() else {}


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--root", default=str(ROOT))
    ap.add_argument("--cache", default=None)
    ap.add_argument("--manifest", default=str(MANIFEST))
    sub = ap.add_subparsers(dest="cmd", required=True)
    st = sub.add_parser("status")
    st.add_argument("--kind", choices=["edit", "play"])
    st.add_argument("--verbose", action="store_true", help="list fresh scenarios and every changed file")
    sh = sub.add_parser("show"); sh.add_argument("id")
    ve = sub.add_parser("verify"); ve.add_argument("id"); ve.add_argument("text")
    ma = sub.add_parser("mark"); ma.add_argument("ids", nargs="+")
    fo = sub.add_parser("forget"); fo.add_argument("ids", nargs="+")
    a = ap.parse_args(argv)
    root = Path(a.root)
    cache_path = Path(a.cache) if a.cache else root / ".superpowers" / "sdd" / "scenario-cache.json"
    manifest = load_manifest(a.manifest)
    if a.cmd == "status":
        cache = load_cache(cache_path)
        rows = status(root, discover(root, manifest), cache)
        save_cache(cache_path, cache)   # keeps the hash memo, not the passes
        todo_edit = []
        for s, state, changed in rows:
            if a.kind and s["kind"] != a.kind:
                continue
            if state == "fresh" and not a.verbose:
                continue
            detail = ""
            if state == "stale":
                detail = "  <- " + ", ".join(Path(c).name for c in changed[:4]) + (" ..." if len(changed) > 4 else "")
            print("%-5s %-8s %s%s" % (s["kind"], state.upper(), s["id"], detail))
            if a.verbose and state == "stale":
                for c in changed:
                    print("        " + c)
        for s, state, _ in rows:
            if s["kind"] == "edit" and state != "fresh":
                todo_edit.append(s["full_name"])
        fresh = sum(1 for _, state, _ in rows if state == "fresh")
        print("fresh (skipped): %d of %d" % (fresh, len(rows)))
        print("RUN-EDIT: " + json.dumps(todo_edit))
    elif a.cmd == "show":
        print(show(root, manifest, a.id))
    elif a.cmd == "verify":
        ok = verify(root, manifest, cache_path, a.id, a.text)
        print(("PASS marked " if ok else "NOT matched, not marked ") + a.id)
        return 0 if ok else 1
    elif a.cmd == "mark":
        mark(root, manifest, cache_path, a.ids)
        print("marked " + ", ".join(a.ids))
    elif a.cmd == "forget":
        forget(cache_path, a.ids)
        print("forgot " + ", ".join(a.ids))
    return 0


if __name__ == "__main__":
    sys.exit(main())
