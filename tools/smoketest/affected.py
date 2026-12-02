#!/usr/bin/env python3
# The smoke scripts a change needs (tools/smoketest/affected.sh is the command; this is its code). See affected.sh's
# header for the usage. How a changed file becomes scripts:
#   1. comments or blank lines only (C#, C, shell, Python): no game run;
#   2. tools/smoketest/affected.map, the first matching line: a script, "none", an offline check, or a rule
#      (@self, @named, @mod, @workstest);
#   3. src/Runtime/*.cs also (in addition to 2): the public types and members whose code the changed lines are in,
#      looked up in build/test-map.txt (which smoke scripts' runs reach them; written by ./build.sh through
#      tools/apicheck/ApiUse.cs); "works.*" console commands in the changed lines; a Harmony patch changed:
#      passthrough.sh;
#   4. nothing matched: smoke.sh, said as a gap (fill affected.map).
import fnmatch, os, re, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
EMPTY_TREE = "4b825dc642cb6eb9a060e54bf8d69288fbee4904"
HELPERS = {"gamecopy.sh", "affected.sh"}
# The release gate's fixed core (docs in .claude/skills/works-test/SKILL.md, "The release gate"):
CORE = {
    "smoke.sh": "release core: the API areas mods use most, every example and test mod loading, save data through a save and load",
    "nomods.sh": "release core: the release zip as a new player installs it (copied, no mods): the first start builds the cache",
    "passthrough.sh": "release core: with no mods the game computes what the stock game does (API-RULES.md, before a release)",
    "examples.sh": "release core: every example and released mod loads against this Works and its main feature works (mod authors try dev builds against the examples; dev builds run it too)",
    "drawing.sh": "release core: Wall Vision's own test (a released mod: its drawing API and its effects)",
    "msnet.sh": "release core: what Windows runs on .NET Framework (start file, Steam helper) and the saves Works writes, on Microsoft's .NET + XNA in Wine: Proton's Wine Mono is more lenient and doesn't read underrail.exe.config (needs the prefix: msnet.sh --setup)",
}
CORE_CHECKS = {
    "tools/check-release.sh": "release core: copy install, first cache build, game update, uninstall by deleting, byte for byte (no game)",
    "tools/savecheck/check-saves.sh": "release core: every save the build writes loads in the stock game (hard rule 2)",
}
STEAM = {"steam.sh"}


def git(*args, check=True):
    r = subprocess.run(["git", "-C", REPO] + list(args), capture_output=True, text=True)
    if check and r.returncode != 0:
        sys.exit("affected: git %s: %s" % (" ".join(args), r.stderr.strip()))
    return r.stdout


def usage(code=2):
    with open(os.path.join(HERE, "affected.sh")) as f:
        for line in f.read().splitlines()[1:]:
            if not line.startswith("#"):
                break
            print(line[2:])
    sys.exit(code)


# --- Arguments -------------------------------------------------------------------------------------------------------
args = sys.argv[1:]
names_only = release = since_release = members_only = False
spec = None
base_from = None
i = 0
while i < len(args):
    a = args[i]
    if a in ("-h", "--help"): usage(0)
    elif a == "--names": names_only = True
    elif a == "--members": members_only = True
    elif a == "--release": release = True
    elif a == "--since-release": since_release = True
    elif a == "--from": i += 1; base_from = args[i]
    elif a.startswith("-"): usage()
    elif spec is None: spec = a
    else: usage()
    i += 1

notes = []
if release or since_release:
    if spec: usage()
    if base_from:
        base = base_from
    else:
        tags = [t for t in git("tag", "--list", "v[0-9]*", "--merged", "HEAD", "--sort=-creatordate").split() if "-dev" not in t]
        base = tags[0] if tags else None
        if base is None:
            notes.append("no release tag (v*) yet: everything since the first commit")
            base = EMPTY_TREE
    # A release is made from a clean tree: what is committed. --since-release also takes the working tree.
    diff_args, new_rev = ([base, "HEAD"], "HEAD") if release else ([base], None)
    what = "since " + (base[:12] if base != EMPTY_TREE else "the first commit")
elif spec is None:
    diff_args, new_rev, what = ["HEAD"], None, "working tree and staged changes against HEAD"
elif spec.endswith("^!"):
    c = spec[:-2]; diff_args, new_rev, what = [c + "^", c], c, "commit " + c
elif "..." in spec:
    a, b = spec.split("...", 1); b = b or "HEAD"
    diff_args, new_rev, what = [git("merge-base", a or "HEAD", b).strip(), b], b, spec
elif ".." in spec:
    a, b = spec.split("..", 1); b = b or "HEAD"
    diff_args, new_rev, what = [a or "HEAD", b], b, spec
else:
    diff_args, new_rev, what = [spec], None, "since " + spec + " (and the working tree)"
old_rev = diff_args[0]


# --- The diff --------------------------------------------------------------------------------------------------------
class Change:
    def __init__(self, path):
        self.path = path; self.hunks = []; self.deleted = False   # hunks: (new start, new count, removed, added)


def read_diff():
    out = git("diff", "-U0", "--no-renames", "--no-color", "--no-ext-diff", *diff_args)
    changes = {}; cur = None
    for line in out.splitlines():
        if line.startswith("diff --git "):
            cur = None
        elif line.startswith("--- "):
            pass
        elif line.startswith("+++ "):
            p = line[4:]
            if p == "/dev/null":
                cur = pending; cur.deleted = True
            else:
                cur = changes.setdefault(p[2:], Change(p[2:]))
            changes[cur.path] = cur
        elif line.startswith("@@"):
            m = re.match(r"@@ -\d+(?:,\d+)? \+(\d+)(?:,(\d+))? @@", line)
            cur.hunks.append([int(m.group(1)), int(m.group(2) or 1), [], []])
        elif cur is not None and cur.hunks and line[:1] in ("+", "-"):
            cur.hunks[-1][3 if line[0] == "+" else 2].append(line[1:])
        if line.startswith("diff --git "):
            m = re.match(r"diff --git a/(.*) b/(.*)$", line)
            pending = Change(m.group(2))
    for p in git("diff", "--name-only", "--no-renames", *diff_args).splitlines():     # binary files, mode changes
        changes.setdefault(p, Change(p))
    if new_rev is None:     # the working tree: untracked files too
        for p in git("ls-files", "--others", "--exclude-standard").splitlines():
            try:
                with open(os.path.join(REPO, p), errors="replace") as f: text = f.read().splitlines()
            except OSError:
                text = []
            c = Change(p); c.hunks.append([1, len(text), [], text]); changes[p] = c
    return changes


def new_text(path):
    if new_rev is None:
        try:
            with open(os.path.join(REPO, path), errors="replace") as f: return f.read()
        except OSError:
            return None
    r = subprocess.run(["git", "-C", REPO, "show", "%s:%s" % (new_rev, path)], capture_output=True, text=True, errors="replace")
    return r.stdout if r.returncode == 0 else None


def old_text(path):
    if old_rev == EMPTY_TREE: return None
    r = subprocess.run(["git", "-C", REPO, "show", "%s:%s" % (old_rev, path)], capture_output=True, text=True, errors="replace")
    return r.stdout if r.returncode == 0 else None


COMMENT = {
    ".cs": re.compile(r"^\s*(//|/\*|\*|\*/|$)"), ".c": re.compile(r"^\s*(//|/\*|\*|\*/|$)"),
    ".h": re.compile(r"^\s*(//|/\*|\*|\*/|$)"), ".def": re.compile(r"^\s*(;|$)"),
    ".sh": re.compile(r"^\s*(#(?!!)|$)"), ".py": re.compile(r"^\s*(#(?!!)|$)"),
}


def comments_only(c):
    rx = COMMENT.get(os.path.splitext(c.path)[1])
    if rx is None or c.deleted or not c.hunks: return False
    return all(rx.match(l) for h in c.hunks for l in h[2] + h[3])


# --- Scripts and the maps --------------------------------------------------------------------------------------------
SCRIPTS = sorted(f for f in os.listdir(HERE) if f.endswith(".sh") and f not in HELPERS)
TEXT = {}
for s in SCRIPTS:
    with open(os.path.join(HERE, s), errors="replace") as f: TEXT[s] = f.read()


def word(text, w):
    return re.search(r"(?<![\w.-])" + re.escape(w) + r"(?![\w-])", text) is not None


def scripts_naming(w):
    return [s for s in SCRIPTS if word(TEXT[s], w)]


def read_table():
    rows = []
    with open(os.path.join(HERE, "affected.map")) as f:
        for n, line in enumerate(f, 1):
            if not line.strip() or line.lstrip().startswith("#"): continue
            parts = [p.strip() for p in line.split("|")]
            if len(parts) < 2: sys.exit("affected.map:%d: <glob> | <what> | <why>" % n)
            rows.append((parts[0], parts[1].split(), parts[2] if len(parts) > 2 else ""))
    return rows


TABLE = read_table()
for _, items, _ in TABLE:
    for it in items:
        if it.endswith(".sh") and not it.startswith("check:") and it not in SCRIPTS and it not in HELPERS:
            sys.exit("affected.map names %s, which isn't a script in tools/smoketest" % it)

MAP_PATH = os.path.join(REPO, "build", "test-map.txt")
TESTMAP = {}       # member key -> set of scripts ("(all)" too)
if os.path.exists(MAP_PATH):
    with open(MAP_PATH) as f:
        for line in f:
            if line.startswith("#") or " " not in line: continue
            s, k = line.split(" ", 1); TESTMAP.setdefault(k.strip(), set()).add(s)
else:
    notes.append("build/test-map.txt missing (run ./build.sh): src/Runtime files fall back to smoke.sh")

EXAMPLES = set()
for p in (os.path.join(REPO, "build", "example-mods.txt"),):
    if os.path.exists(p):
        with open(p) as f: EXAMPLES.update(f.read().split())
EXAMPLES.update(d for d in os.listdir(os.path.join(REPO, "examples")) if os.path.isdir(os.path.join(REPO, "examples", d)))
with open(os.path.join(HERE, "gamecopy.sh")) as f:
    m = re.search(r'MODSET:-\}" = all \] && extra="[^"]*\)([^"]*)"', f.read())
    MODSET_ALL = set(m.group(1).split()) if m else set()
MODSET_SCRIPTS = [s for s in SCRIPTS if "MODSET=all" in TEXT[s]]

# Hooks whose handler in a test mod logs a line a script checks: "Locks.Attempted.Add(this, a => Log.Info("lock
# attempt " ...))" and coop-objects.sh's "lock attempt (opened|failed)". WorksTest adds most handlers at its start, so
# every run reaches them ("(all)" in the API map, smoke.sh's), but only the scripts that check the line test them.
HOOK_ADD = re.compile(r"\b([A-Z]\w*)\.([A-Z]\w*)\.Add\(\s*this\s*,")
LOG_LIT = re.compile(r'\b(?:Log|ModLog)\.(?:Info|Write|Warn|Error|Debug)\(\s*"((?:[^"\\]|\\.)*)"')


def call_args(text, i):
    """The text of the call whose '(' is just before text[i], up to its closing ')' (strings and chars skipped)."""
    depth, j, n = 1, i, len(text)
    while j < n and depth:
        ch = text[j]
        if ch in "\"'":
            q = ch; j += 1
            while j < n and text[j] != q: j += 2 if text[j] == "\\" else 1
        elif ch == "(": depth += 1
        elif ch == ")": depth -= 1
        j += 1
    return text[i:j - 1]


def log_key(lit):
    """The fixed start of a log line, as a script's pattern would hold it: letters, digits, spaces, ':', '-', '_'."""
    m = re.match(r"[A-Za-z0-9 _:-]*", lit.replace("\\\"", ""))
    k = m.group(0).strip(" :-")
    return k if len(k) >= 8 and " " in k else None     # a phrase: one word ("reloaded") is in too many scripts


def checks_line(script, k):
    """The script checks for a log line starting with k (a check / never / waitfor / grep line holds it)."""
    rx = re.compile(r"(?<![\w])" + re.escape(k) + r"(?![\w])")
    return any(rx.search(l) and re.search(r"\b(check|never|waitfor|waitmore|grep|count)\b", l) for l in TEXT[script].splitlines())


HOOK_CHECKS = {}   # API key ("UnderRailWorks.Locks.Attempted") -> {script: log line start}
for root, _, files in os.walk(os.path.join(REPO, "tools", "testmods")):
    for fn in files:
        if not fn.endswith(".cs"): continue
        with open(os.path.join(root, fn), errors="replace") as f: src = f.read()
        for m in HOOK_ADD.finditer(src):
            body = call_args(src, m.end() - len(m.group(0)) + m.group(0).index("(") + 1)
            for lit in LOG_LIT.findall(body):
                k = log_key(lit)
                if not k: continue
                for s in SCRIPTS:
                    if checks_line(s, k):
                        HOOK_CHECKS.setdefault("UnderRailWorks.%s.%s" % m.groups(), {}).setdefault(s, k)

COOP_TEXT = ""
for root, _, files in os.walk(os.path.join(REPO, "mods", "Coop")):
    for fn in files:
        if fn.endswith(".cs"):
            with open(os.path.join(root, fn), errors="replace") as f: COOP_TEXT += f.read()


# --- C# declarations: which public members a changed line serves --------------------------------------------------------
TYPE_RX = re.compile(r"^(\s*)((?:(?:public|internal|private|protected|static|sealed|abstract|partial|readonly|unsafe|new|ref)\s+)*)(class|struct|interface|enum|record|delegate)\s+(?:[\w<>\[\],.?\s]+\s+)?(\w+)\s*(<[^>]*>)?")
NS_RX = re.compile(r"^\s*namespace\s+([\w.]+)")
MEMBER_RX = re.compile(r"^((?:\[[^\]]*\]\s*)*)((?:(?:public|internal|private|protected|static|sealed|abstract|virtual|override|readonly|const|unsafe|new|extern|async|event|implicit|explicit|operator|volatile)\s+)*)(.*)$")
COMMON = 6     # a member more scripts than this reach is infrastructure (World.Player, WorksMod.Log): smoke.sh covers it


class TypeDecl:
    def __init__(self, line, indent, name, public):
        self.line = line; self.indent = indent; self.name = name; self.public = public; self.end = None
        self.members = []     # [start, end, name, public, is_type]


def parse_cs(text):
    """The top-level types (their line ranges) and their members one level in."""
    lines = text.splitlines()
    ns = None; tops = []; type_indent = None
    for n, line in enumerate(lines, 1):
        m = NS_RX.match(line)
        if m: ns = m.group(1); continue
        m = TYPE_RX.match(line)
        if m and ns is not None:
            indent = len(m.group(1).expandtabs(4))
            if type_indent is None or indent < type_indent: type_indent = indent
            if indent == type_indent:
                tops.append(TypeDecl(n, indent, m.group(4), "public" in m.group(2).split() and ns == "UnderRailWorks"))
    for x, y in zip(tops, tops[1:] + [None]):
        x.end = (y.line - 1) if y else len(lines)
    for t in tops:
        want = t.indent + 4
        for n in range(t.line + 1, t.end + 1):
            line = lines[n - 1]
            if not line.strip() or len(line) - len(line.lstrip(" ")) != want: continue
            body = line.strip()
            if body.startswith(("//", "{", "}", "#", "/*", "*")): continue
            mt = TYPE_RX.match(line)
            if mt:
                t.members.append([n, None, mt.group(4), "public" in mt.group(2).split(), True]); continue
            mm = MEMBER_RX.match(body)
            mods = mm.group(2).split(); rest = mm.group(3)
            name = None
            if re.match(re.escape(t.name) + r"\s*\(", rest): name = "new"
            else:
                mo = re.match(r"(?:[\w<>\[\],.?]+(?:\s*<[^>]*>)?\s+)+?(\w+)\s*(?:<[^>]*>)?\s*(\(|\{|=>|=|;)", rest)
                if mo: name = mo.group(1)
                elif "this[" in rest: name = "Item"
            if name and (mods or re.match(r"[\w<>\[\],.?]+\s+\w+", rest)):
                t.members.append([n, None, name, "public" in mods or "protected" in mods, False])
        for x, y in zip(t.members, t.members[1:] + [None]):
            x[1] = (y[0] - 1) if y else t.end
    return tops, lines


_PREFIX = {}
def keys_with_prefix(prefix):
    if not _PREFIX:
        for k in TESTMAP:
            parts = k.split(".")
            for n in range(2, len(parts)): _PREFIX.setdefault(".".join(parts[:n]), []).append(k)
    return _PREFIX.get(prefix, [])


def runtime_targets(c):
    """The public API keys the changed lines of a src/Runtime C# file serve, and how each was found."""
    text = new_text(c.path)
    if text is None or c.deleted: text = old_text(c.path) or ""
    tops, lines = parse_cs(text)
    public_members = [(t, m) for t in tops if t.public for m in t.members if m[3]]
    def key(t, m): return "UnderRailWorks.%s.%s" % (t.name, m[2])
    def body(lo, hi): return "\n".join(lines[lo - 1:hi])
    hit = {}                                       # key or "prefix*" -> how
    def add(k, how): hit.setdefault(k, how)
    def served_by(name, t_private, seen):
        """Public members in this file whose code uses a private member or internal type (callers, a few levels)."""
        out = set()
        if name in seen or len(seen) > 6: return out
        seen.add(name)
        rx = re.compile(r"(?<![\w])" + re.escape(name) + r"\b")
        for t in tops:
            for m in t.members:
                if m[2] == name and t is t_private: continue
                if not rx.search(body(m[0], m[1])): continue
                if t.public and m[3]: out.add(key(t, m) + ("*" if m[4] else ""))
                else: out |= served_by(m[2], t, seen)
        return out
    def api_named_in(code):
        """API keys the code names as Type.Member (an internal hook raising Containers.Opened)."""
        found = set()
        for tn, mn in re.findall(r"\b([A-Z]\w*)\.([A-Z]\w*)\b", code):
            k = "UnderRailWorks.%s.%s" % (tn, mn)
            if k in TESTMAP: found.add(k)
        return found
    done = set()
    for start, count, removed, added in c.hunks:
        lo = start if count > 0 else max(start, 1)
        hi = start + count - 1 if count > 0 else start
        for ln in range(lo, hi + 1) if not c.deleted else range(1, len(lines) + 1):
            t = next((t for t in tops if t.line <= ln <= t.end), None)
            if t is None: continue                 # usings, the header: nothing that runs
            m = next((m for m in t.members if m[0] <= ln <= m[1]), None)
            if t.public and m is not None and m[3]:
                add(key(t, m) + ("*" if m[4] else ""), "member"); continue
            if t.public and m is None and ln == t.line:
                add("UnderRailWorks.%s*" % t.name, "type"); continue
            if m is None or id(m) in done: continue    # between members: attributes, fields' comments
            done.add(id(m))
            served = served_by(m[2], t, set()) if (t.public or m[2] != t.name) else set()
            if not t.public: served |= served_by(t.name, None, set())
            named = api_named_in(body(m[0], m[1]))
            for k in served: add(k, "via " + m[2])
            for k in named: add(k, "named in " + t.name + "." + m[2])
            if not served and not named:
                if t.public:
                    for tt, mm in public_members:
                        if tt is t: add(key(tt, mm) + ("*" if mm[4] else ""), "the type's members in this file")
                else:
                    for tt, mm in public_members: add(key(tt, mm) + ("*" if mm[4] else ""), "the file's public members")
    return hit


def scripts_for(k):
    """(scripts that reach it, scripts that name it, how many scripts reach it) for one API key (or 'prefix*')."""
    keys = keys_with_prefix(k[:-1]) if k.endswith("*") else ([k] if k in TESTMAP else [])
    reach, named, every = set(), set(), False
    for kk in keys:
        for s in TESTMAP[kk]:
            if s == "(all)": every = True
            elif s.endswith(" named"): named.add(s[:-6])
            else: reach.add(s)
    return reach, named, every


# --- Selection -------------------------------------------------------------------------------------------------------
chosen = {}        # script -> list of (file, detail, coop_ok)
checks = {}        # check command -> list of files
none_files = []    # (file, why)
gaps = []


def choose(script, path, detail, coop_ok=False):
    chosen.setdefault(script, []).append((path, detail, coop_ok))


def coop_uses(key_or_prefix):
    parts = key_or_prefix.split(".")
    return len(parts) > 1 and re.search(r"\b" + re.escape(parts[1]) + r"\b", COOP_TEXT) is not None


def mod_name(path):
    parts = path.split("/")
    if parts[0] == "examples": return parts[1] if len(parts) > 2 else None
    return parts[2] if len(parts) > 3 else None


def workstest(c):
    text = new_text(c.path) or old_text(c.path) or ""
    lines = text.splitlines()
    adds = [(n, m.group(1)) for n, l in enumerate(lines, 1) for m in [re.search(r'Commands\.Add\([^"]*"(wt\.[\w.-]+)"', l)] if m]
    cmds = set()
    if c.deleted or len(adds) <= 12:
        cmds = {a for _, a in adds}
    else:
        for start, count, removed, added in c.hunks:
            hi = start + max(count, 1) - 1
            before = [a for n, a in adds if n <= hi and n >= start]
            prev = [a for n, a in adds if n < start]
            cmds.update(before)
            if prev and not before: cmds.add(prev[-1])
            for l in removed: cmds.update(re.findall(r'"(wt\.[\w.-]+)"', l))
    hits = False
    for cmd in sorted(cmds):
        for s in scripts_naming(cmd):
            choose(s, c.path, cmd); hits = True
    if not hits:
        if cmds:
            none_files.append((c.path, "WorksTest commands no script runs (%s)" % ", ".join(sorted(cmds))))
        else:
            choose("smoke.sh", c.path, "WorksTest's start code (in every run)")


# --members (examples.sh --since): the public API members the changed src/Runtime lines serve, "member <key>" lines
# (a "Type.*" key: a type's members), and every changed file, "file <path>"; nothing else.
if members_only:
    for c in sorted(read_diff().values(), key=lambda c: c.path):
        if comments_only(c): continue
        print("file " + c.path)
        if c.path.startswith("src/Runtime/") and c.path.endswith(".cs"):
            for k in sorted(runtime_targets(c)): print("member " + k)
    sys.exit(0)

for c in sorted(read_diff().values(), key=lambda c: c.path):
    p = c.path
    if comments_only(c):
        none_files.append((p, "comments only")); continue
    row = next(((g, items, why) for g, items, why in TABLE if fnmatch.fnmatch(p, g)), None)
    runtime = p.startswith("src/Runtime/") and p.endswith(".cs")
    matched = False
    if row:
        g, items, why = row
        if items == ["none"]:
            none_files.append((p, why)); continue
        for it in items:
            if it == "none": continue
            if it.startswith("check:"):
                checks.setdefault(it[6:], []).append(p); matched = True
            elif it == "@self":
                s = os.path.basename(p)
                if s in SCRIPTS: choose(s, p, "the script itself"); matched = True
            elif it == "@named":
                for s in scripts_naming(os.path.basename(p)):
                    choose(s, p, "names " + os.path.basename(p)); matched = True
            elif it == "@mod":
                mod = mod_name(p)
                for s in scripts_naming(mod) if mod else []:
                    choose(s, p, "loads " + mod); matched = True
                if mod and (mod in EXAMPLES or p.startswith("mods/")) and "examples.sh" in SCRIPTS and not any(f == p for f, _, _ in chosen.get("examples.sh", [])):
                    choose("examples.sh", p, mod + " (examples.sh loads every example and released mod and checks its main feature)"); matched = True
                if mod and (mod in EXAMPLES or mod in MODSET_ALL) and not matched:
                    choose("smoke.sh", p, mod + " (MODSET=all: smoke.sh checks every example loads)"); matched = True
                if mod and not matched:
                    none_files.append((p, "no script loads " + mod)); matched = True
            elif it == "@workstest":
                workstest(c); matched = True
            else:
                choose(it, p, why, coop_ok=p.startswith("src/")); matched = True
    if runtime:
        if not TESTMAP:
            choose("smoke.sh", p, "no build/test-map.txt"); continue
        hit = runtime_targets(c)
        found = False; common = []; every = []; unreached = []
        for k, how in sorted(hit.items()):
            reach, named, all_ = scripts_for(k)
            short = k[len("UnderRailWorks."):].rstrip("*")
            for s in named:
                choose(s, p, short + " (named in the script)", coop_ok=coop_uses(k)); found = True
            # examples.sh loads every example and released mod: an API member one of them uses needs it whoever else
            # reaches the member (the mods break first when a member changes), and it doesn't count toward COMMON.
            if "examples.sh" in reach:
                reach = reach - {"examples.sh"}
                choose("examples.sh", p, short + " (used by an example or a released mod)", coop_ok=coop_uses(k)); found = True
            if len(reach) > COMMON:
                common.append(short)
            else:
                for s in reach:
                    choose(s, p, short, coop_ok=coop_uses(k)); found = True
            checked = {}
            for kk in (keys_with_prefix(k[:-1]) if k.endswith("*") else [k]):
                for s, line in HOOK_CHECKS.get(kk, {}).items(): checked.setdefault(s, (kk, line))
            for s, (kk, line) in sorted(checked.items()):
                choose(s, p, "%s (its test handler's line \"%s\" is checked)" % (kk[len("UnderRailWorks."):], line), coop_ok=coop_uses(k)); found = True
            if all_: every.append(short)
            if not reach and not named and not all_ and not checked: unreached.append(short)
        if common or (every and not found):
            choose("smoke.sh", p, "used by most scripts or WorksTest's start: " + ", ".join(sorted(set(common + every))[:3])); found = True
        added = "\n".join(l for h in c.hunks for l in h[2] + h[3])
        for cmd in sorted(set(re.findall(r'"(works\.[\w.-]+)"', added))):
            for s in scripts_naming(cmd):
                choose(s, p, cmd); found = True
        if re.search(r"HarmonyPatch|\bHarmony\b|\.Patch\(|\bPrefix\b|\bPostfix\b|Transpiler|HarmonyMethod", added):
            choose("passthrough.sh", p, "a Harmony patch's code changed"); found = True
        if not found and not matched:
            if unreached:
                gaps.append((p, "API no script reaches: " + ", ".join(sorted(unreached)[:4])))
            else:
                gaps.append((p, "no public API in the changed lines, not in affected.map"))
            choose("smoke.sh", p, "fallback: not mapped (fill affected.map)")
        continue
    if not row:
        gaps.append((p, "not in affected.map"))
        choose("smoke.sh", p, "fallback: not mapped (fill affected.map)")


# --- The release gate: the core; never Co-op's scripts while Co-op isn't released --------------------------------------
if release:
    for s in list(chosen):
        if s.startswith("coop"):
            notes.append("%s left out: Co-op isn't released, so it isn't part of Works' release gate (run it when working on Co-op)" % s)
            del chosen[s]
    for s, why in CORE.items(): choose(s, "(core)", why)
    for k, why in CORE_CHECKS.items(): checks.setdefault(k, []).insert(0, "(core: " + why[len("release core: "):] + ")")


# --- Output ----------------------------------------------------------------------------------------------------------
if names_only:
    for s in sorted(chosen): print(s)
    sys.exit(0)
print("# affected: %s" % what)
for n in notes: print("# " + n)
if not chosen:
    print("no game run needed")
w = max([len(s) for s in chosen] + [8])
for s in sorted(chosen):
    rs = chosen[s]
    files = []
    for f, _, _ in rs:
        if f not in files: files.append(f)
    first = files[0]
    details = []
    for f, d, _ in rs:
        if f == first and d and d not in details: details.append(d)
    det = ", ".join(details[:3]) + (" +%d" % (len(details) - 3) if len(details) > 3 else "")
    more = " (+%d more file%s)" % (len(files) - 1, "s" if len(files) > 2 else "") if len(files) > 1 else ""
    extra = "  [needs Steam running: WITH_STEAM=1]" if s in STEAM else ""
    print("%-*s  %s: %s%s%s" % (w, s, first, det, more, extra))
for k in sorted(checks):
    fs = list(dict.fromkeys(checks[k]))
    label = "(check, starts games) %s --play" % k if k.endswith("check-saves.sh") else "(check, no game) " + k
    print("%s  <- %s%s" % (label, fs[0], " (+%d more)" % (len(fs) - 1) if len(fs) > 1 else ""))
for p, why in gaps:
    print("# gap: %s: %s" % (p, why))
if none_files:
    print("# no game run for %d file%s (%s%s)" % (len(none_files), "s" if len(none_files) > 1 else "",
          "; ".join("%s: %s" % x for x in none_files[:4]), "; ..." if len(none_files) > 4 else ""))
