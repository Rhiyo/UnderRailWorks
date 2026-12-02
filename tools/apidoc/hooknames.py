#!/usr/bin/env python3
"""Every public hook's name string is the public Class.Member it is assigned to ("Hud.PartAdded").

Hook names appear in Works' logs ("handler of X failed", "switched off"): a name that differs from the API name
sends a modder looking for a member that doesn't exist. Checks every `public ... Hook<...> Member = new ...Hook<...>("Name")`
in src/Runtime; the name must be `<enclosing class>.<member>`. Hooks made per instance (a property with " (" + Id in the name,
or a name built at run time) are checked by their prefix `<class>.<member>`. Exit 1 on a mismatch.
Usage: hooknames.py [src dir]   (build.sh runs it)"""
import re, sys, os, glob

if "--selftest" in sys.argv:     # the check itself: a mismatch must fail it, a match must pass (build.sh runs this first)
    import tempfile, subprocess
    for text, ok in (('public static class Hud { public static readonly Hook<Action<A>> PartAdded = new Hook<Action<A>>("HudPartAdded"); }', 1),
                     ('public static class Hud { public static readonly Hook<Action<A>> PartAdded = new Hook<Action<A>>("Hud.PartAdded"); }', 0)):
        with tempfile.TemporaryDirectory() as d:
            open(os.path.join(d, "X.cs"), "w").write(text)
            r = subprocess.run([sys.executable, __file__, d], capture_output=True).returncode
            if r != ok: print("hooknames selftest failed"); sys.exit(2)
    sys.exit(0)
src = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "src", "Runtime")
decl = re.compile(r'public\s+(?:static\s+)?(?:readonly\s+)?\w*Hook<[^;]*?>\s+(\w+)\s*(?:=|\{)[^;]*?new\s+\w*Hook<[^(]*>\s*\(\s*(?:[A-Za-z.]+\s*,\s*)?"([^"]*)"', re.S)
bad = []; n = 0
for f in sorted(glob.glob(os.path.join(src, "*.cs"))):
    text = open(f, encoding="utf-8-sig").read()
    # the owner: the nearest public type declared above (private nested helper classes don't count)
    classes = [(m.start(), m.group(1)) for m in re.finditer(r'^[ \t]*public\s+(?:static\s+|sealed\s+|abstract\s+|partial\s+)*(?:class|struct)\s+(\w+)', text, re.M)]
    for m in decl.finditer(text):
        owner = [c for p, c in classes if p < m.start()]
        if not owner: continue
        member, name = m.group(1), m.group(2)
        n += 1
        want = owner[-1] + "." + member
        got = name.split(" (")[0]
        if got != want: bad.append("%s: %s declares hook \"%s\", the API name is %s" % (os.path.basename(f), want, name, want))
if bad:
    print("hook names that differ from their API names (%d of %d):" % (len(bad), n)); print("\n".join(bad)); sys.exit(1)
print("hook names: %d hooks, each named after its API member" % n)
