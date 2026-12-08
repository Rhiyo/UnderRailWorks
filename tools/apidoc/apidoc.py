#!/usr/bin/env python3
# Writes docs/API.md: every public type and member of namespace UnderRailWorks (not .Internal).
# - What exists comes from the compiled DLL (build/api-docs.txt: tools/apicheck/ApiSurface.cs --docs), so the list is
#   exactly the public API, stable parts marked ([Stable]; the rest is experimental), nested types and attributes included.
# - What it says comes from the source: the // comment lines just above a declaration (or, without them, a // comment
#   at the end of its line), matched by type and member name. src/Runtime/*.cs is read with a tracker of which type
#   each line is in, so members of internal classes never land on a public one.
# - With --xml <path> it also writes the same descriptions as an XML documentation file (UnderRailWorks.xml beside the
#   DLL: hover text and completion help in Visual Studio, Rider and VS Code), keyed by the documentation IDs ApiSurface
#   writes into build/api-docs.txt.ids.
import os
import re
import glob
import sys

root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
surface_path = os.path.join(root, 'build', 'api-docs.txt')
if not os.path.exists(surface_path):
    sys.exit('apidoc: no build/api-docs.txt (build.sh writes it with ApiSurface --docs)')

# --- What exists: the DLL ------------------------------------------------------------------------------------------
ids = {}    # surface line -> XML documentation ID (T:, M:, P:, F:, E:)
if os.path.exists(surface_path + '.ids'):
    for line in open(surface_path + '.ids', encoding='utf-8'):
        k, _, v = line.rstrip('\n').rpartition('\t')
        ids[k] = v
TYPE_KINDS = re.compile(r'^(static class|abstract class|sealed class|class|struct|enum|interface)\b')
types = {}  # full name (UnderRailWorks.X.Y<T>) -> {kind, base, stable, members: [text], stables: [since or None], values}
for line in open(surface_path, encoding='utf-8'):
    if ' :: ' not in line:
        continue
    line_id = ids.get(line.rstrip('\n'))
    tname, rest = line.rstrip('\n').split(' :: ', 1)
    if not tname.startswith('UnderRailWorks.') or tname.startswith('UnderRailWorks.Internal.'):
        continue
    t = types.setdefault(tname, {'kind': None, 'base': '', 'stable': None, 'members': [], 'values': []})
    m = TYPE_KINDS.match(rest)
    if m:
        t['kind'] = m.group(1)
        st = re.search(r' \[stable ([^\]]+)\]$', rest)
        t['stable'] = st.group(1) if st else None
        b = re.search(r' : ([^(\[]+)', rest)
        t['base'] = b.group(1).strip() if b else ''
        t['id'] = line_id
        continue
    obsolete = re.match(r'^\[obsolete "(.*?)"\] ', rest)
    if obsolete:
        rest = rest[obsolete.end():]
    stable = re.match(r'^\[stable ([^\]]+)\] ', rest)
    if stable:
        rest = rest[stable.end():]
    v = re.match(r'^(\w+) = (-?\d+)$', rest)
    if v:
        t['values'].append((int(v.group(2)), v.group(1)))
        continue
    if obsolete:      # old names: listed apart, with what replaced them
        t.setdefault('obsolete', []).append((rest, obsolete.group(1)))
        continue
    t['members'].append(rest)
    t.setdefault('stables', []).append(stable.group(1) if stable else None)
    t.setdefault('ids', []).append(line_id)


def short(s):
    s = re.sub(r'\b(?:System\.Collections\.Generic|System|Microsoft\.Xna\.Framework(?:\.\w+)?|UnderRailWorks)\.', '', s)
    for k, v in {'Void': 'void', 'Boolean': 'bool', 'Int32': 'int', 'Int64': 'long', 'Single': 'float', 'Double': 'double',
                 'String': 'string', 'Object': 'object', 'Byte': 'byte'}.items():
        s = re.sub(r'\b' + k + r'\b', v, s)
    prev = None
    while prev != s:
        prev = s
        s = re.sub(r'Nullable<([\w.]+)>', r'\1?', s)
    s = re.sub(r'= True\b', '= true', s)
    return re.sub(r'= False\b', '= false', s)


def display(tname):
    return tname[len('UnderRailWorks.'):]


def member(text, owner):
    """(kind, name, C#-like signature) from a surface line."""
    st = ''
    for w in ('static ', 'abstract ', 'virtual '):
        if text.startswith(w):
            st += w
            text = text[len(w):]
    m = re.match(r'^ctor\((.*)\)$', text)
    if m:
        own = display(owner).split('.')[-1].split('<')[0]
        return 'ctor', own, own + '(' + short(m.group(1)) + ')'
    m = re.match(r'^const field (.+) (\w+) = (.*)$', text)       # a constant: the surface gives its value
    if m:
        return 'field', m.group(2), 'const ' + short(m.group(1)) + ' ' + m.group(2) + ' = "' + m.group(3) + '"' if m.group(1) == 'System.String' and m.group(3) != 'null' \
            else 'const ' + short(m.group(1)) + ' ' + m.group(2) + ' = ' + m.group(3)
    m = re.match(r'^((?:readonly )?)field (.+) (\w+)$', text)
    if m:
        return 'field', m.group(3), st + m.group(1) + short(m.group(2)) + ' ' + m.group(3)
    m = re.match(r'^property (.+) (\w+)(\[[^\]]*\])? \{ (.*) \}$', text)
    if m:
        name = m.group(2)
        return 'property', name, st + short(m.group(1)) + ' ' + (('this' + short(m.group(3))) if m.group(3) else name) + ' { ' + m.group(4) + ' }'
    m = re.match(r'^event (.+) (\w+)$', text)
    if m:
        return 'event', m.group(2), st + 'event ' + short(m.group(1)) + ' ' + m.group(2)
    m = re.match(r'^method (.+?) (\w+)(<[^()]*>)?\((.*)\)$', text)
    if m:
        name = m.group(2)
        if name.startswith('op_'):
            ops = {'op_Equality': '==', 'op_Inequality': '!=', 'op_Implicit': 'implicit', 'op_Explicit': 'explicit'}
            return 'operator', name, st + 'operator ' + ops.get(name, name[3:]) + '(' + short(m.group(4)) + ')'
        return 'method', name, st + short(m.group(1)) + ' ' + name + (m.group(3) or '') + '(' + short(m.group(4)) + ')'
    return 'other', text, short(text)


# --- What it says: the source ------------------------------------------------------------------------------------
docs = {}       # (type short name path, member name) -> [comment, ...] in source order (overloads)
doc_params = {} # (type short name path, member name) -> {parameter names: comment}: overloads matched by parameters
doc_typed = {}  # the same by "type name" pairs, for overloads whose parameter names are the same (Slider(int...) / Slider(double...))
doc_dup = set() # (key, parameter names) that more than one overload has
type_docs = {}  # type short name path -> comment
type_file = {}  # type short name path -> file
DECL = re.compile(r'\b(class|struct|enum|interface)\s+(\w+)|\bdelegate\s+[\w<>\[\],. ?]+?\s+(\w+)\s*[<(]')


def strip_strings(line):
    line = re.sub(r'@"(?:[^"]|"")*"', '""', line)
    line = re.sub(r'"(?:\\.|[^"\\])*"', '""', line)
    return re.sub(r"'(?:\\.|[^'\\])'", "''", line)


def split_top(text):
    """Splits at commas outside <>, () and []."""
    parts, depth, cur = [], 0, ''
    for ch in text:
        if ch in '<([':
            depth += 1
        elif ch in '>)]':
            depth -= 1
        if ch == ',' and depth == 0:
            parts.append(cur)
            cur = ''
        else:
            cur += ch
    parts.append(cur)
    return parts


def param_names(decl, typed=False):
    """A method declaration's parameter names, in order (None: not a method); typed: "type name" for each."""
    d = re.sub(r'^(\s*\[[^\]]*\]\s*)+', '', decl)
    i = d.find('(')
    if i < 0:
        return None
    depth, j = 0, i
    for j in range(i, len(d)):
        depth += {'(': 1, ')': -1}.get(d[j], 0)
        if depth == 0:
            break
    inner = d[i + 1:j].strip()
    if not inner:
        return ()
    names = []
    for part in split_top(inner):
        part = re.sub(r'\[[^\]]*\]', '', part.split('=')[0]).strip()
        if typed:
            names.append(re.sub(r'\s+', ' ', part))
            continue
        m = re.search(r'(\w+)\s*$', part)
        names.append(m.group(1) if m else '?')
    return tuple(names)


def declared_names(decl):
    """The names a field or event declaration declares (several in "public event Action Opened, Closed;")."""
    d = re.sub(r'^(\s*\[[^\]]*\]\s*)+', '', decl)
    if '(' in d.split('=')[0]:
        return []
    head = re.split(r'[=;{]', d)[0]
    parts = split_top(head)
    if len(parts) < 2:
        return []
    return [m.group(1) for m in (re.search(r'(\w+)\s*$', x) for x in parts) if m]


def member_name(decl):
    d = re.sub(r'^(\s*\[[^\]]*\]\s*)+', '', decl)                 # attributes in front
    d = re.sub(r'\s*=>.*$', '', d)
    m = re.search(r'\boperator\s*([=!<>+\-*/]+|\w+)', d)
    if m:
        return {'==': 'op_Equality', '!=': 'op_Inequality'}.get(m.group(1), 'op_' + m.group(1))
    if re.search(r'\bthis\s*\[', d):
        return 'Item'                                             # an indexer
    # Whichever comes first: '(' a method or constructor; '{' a property; '=' or ';' a field.
    first = min((i for i in (d.find('('), d.find('{'), d.find('='), d.find(';')) if i >= 0), default=-1)
    if first >= 0 and d[first] == '(':
        m = re.search(r'(\w+)\s*(?:<[^()=]*>)?\s*$', d[:first])
        if m:
            return m.group(1)
    if first >= 0:
        m = re.search(r'(\w+)\s*$', d[:first])
        if m:
            return m.group(1)
    m = re.search(r'\bthis\s*\[', d)
    if m:
        return 'Item'
    d = d.split('=')[0].split('{')[0].rstrip(' ;')
    m = re.search(r'(\w+)\s*$', d)
    return m.group(1) if m else None


for path in sorted(glob.glob(os.path.join(root, 'src', 'Runtime', '*.cs'))):
    fname = os.path.basename(path)
    lines = open(path, encoding='utf-8').read().split('\n')
    ns = None
    depth = 0
    stack = []      # [(name, depth inside its body, public?, interface?)]
    comment = []
    in_block = False
    pending = None  # a type declaration waiting for its '{'
    for raw in lines:
        s = raw.strip()
        if in_block:
            if '*/' in s:
                in_block = False
            continue
        if s.startswith('/*'):
            if '*/' not in s:
                in_block = True
            continue
        if s.startswith('//'):
            comment.append(s[2:].strip())
            continue
        if not s:
            comment = []
            continue
        if re.match(r'^\[[^\]]*\]$', s):     # an attribute on its own line: the comment above is the next declaration's
            continue
        code = strip_strings(raw)
        trailing = ''
        if '//' in code:
            trailing = code[code.index('//') + 2:].strip()
            code = code[:code.index('//')]
        m = re.match(r'\s*namespace\s+([\w.]+)', code)
        if m:
            ns = m.group(1)
        in_api = ns == 'UnderRailWorks'
        cur = stack[-1] if stack else None
        direct = cur is not None and depth == cur[1]
        dm = DECL.search(code)
        is_type = dm and not re.search(r'\bnew\b|\bwhere\b', code[:dm.start()]) and re.match(r'^[\w\s\[\]\(\)",.=<>:|]*$', code[:dm.start()])
        delegate = bool(is_type and dm.group(3))
        if is_type and (cur is None or direct):
            name = dm.group(2) or dm.group(3)
            public = in_api and bool(re.search(r'\b(public|protected)\b', code[:dm.start()]) or (cur is not None and cur[3])) and (cur is None or cur[2])
            path_name = '.'.join([x[0] for x in stack] + [name])
            if public:
                type_file.setdefault(path_name, fname)
                doc = ' '.join(comment) or (trailing if trailing else '')
                if doc and path_name not in type_docs:
                    type_docs[path_name] = doc
                # An enum's values on the same line or the lines below are taken from the DLL; nothing to read here.
            pending = None if delegate else (name, public, dm.group(1) == 'interface')
        # A member: public or protected (what mods see), or any member of an interface.
        elif in_api and direct and cur[2] and (cur[3] or re.search(r'\b(public|protected)\b', code)):
            n = member_name(code.strip())
            if n:
                key = ('.'.join(x[0] for x in stack), n)
                doc = ' '.join(comment) or trailing
                docs.setdefault(key, []).append(doc)
                ps = param_names(code.strip())
                if ps is not None and doc:
                    if ps in doc_params.setdefault(key, {}):
                        doc_dup.add((key, ps))
                    doc_params[key][ps] = doc
                    doc_typed.setdefault(key, {})[param_names(code.strip(), True)] = doc
                for other in declared_names(code.strip()):      # "Opened, Closed": the comment is for each
                    if other != n:
                        docs.setdefault((key[0], other), []).append(doc)
                # A one-line type: its members on its own line ("{ public Character Who { get; } }").
        if is_type and not delegate and '{' in code:
            inner = code[code.index('{') + 1:]
            for mm in re.finditer(r'public\s+[^;{}]*?(\w+)\s*\{\s*get', inner):
                docs.setdefault(('.'.join([x[0] for x in stack] + [dm.group(2)]), mm.group(1)), []).append('')
        comment = []
        for ch in code:
            if ch == '{':
                depth += 1
                if pending:
                    stack.append((pending[0], depth, pending[1], pending[2]))
                    pending = None
            elif ch == '}':
                if stack and depth == stack[-1][1]:
                    stack.pop()
                depth -= 1
        if pending and code.rstrip().endswith(';'):
            pending = None


def doc_for(tname, name, index, params=None, typed=None):
    path = display(tname).replace('<T>', '')
    path = re.sub(r'<[^>]*>', '', path)
    if params is not None and ((path, name), params) in doc_dup and typed in doc_typed.get((path, name), {}):
        return doc_typed[(path, name)][typed]
    if params is not None and params in doc_params.get((path, name), {}):
        return doc_params[(path, name)][params]
    found = docs.get((path, name), [])
    if index < len(found) and found[index]:
        return found[index]
    return next((d for d in found if d), '')


# --- Output --------------------------------------------------------------------------------------------------------
BOILER = {'Equals', 'GetHashCode', 'op_Equality', 'op_Inequality'}
out = ['# UnderRailWorks API reference', '',
       'Generated by `tools/apidoc/apidoc.py` from the compiled API and the source comments (namespace `UnderRailWorks`). '
       '**Everything here is experimental unless it is marked stable**: an experimental type or member may be renamed, '
       'changed or removed in any release, and each such change is listed in CHANGELOG.md; Works refuses a mod that uses '
       'something it no longer has, by name, instead of crashing. A part marked **Stable** (since the release named) '
       'keeps working: when it changes, the old form stays, marked obsolete (docs/Versioning.md). '
       + ('Nothing is stable yet.' if not any(t['stable'] or any(t.get('stables', [])) for t in types.values()) else ''), '',
       '## Interface: which to use', '',
       'Use the game\'s own windows where one fits: they are right at every resolution and interface size. Rules: the Interface rules page (docs/UI.md).', '',
       '| You want | Use | The game\'s window |',
       '|---|---|---|',
       '| a line of text (a name) | `Ui.Ask` | the save-name popup |',
       '| a number in a range (how many) | `Ui.AskNumber` | the split-stack popup |',
       '| yes or no | `Ui.Confirm` | the message box |',
       '| one of a few answers | `Ui.Choose` | the message box |',
       '| a choice in a conversation | `Dialogs.Add` / `Dialogs.Patch` | the dialog window |',
       '| a short message over a character | `Notify.Over` / `Notify.OverPlayer` | floating text |',
       '| a panel that stays open (a list, a ledger) | `Ui.Window` + `UiRows`, `Ui.List`... | (Works\' own; fixed title bar: check other sizes) |',
       '| a line of text on the HUD | `HudText` | (Works\' own) |',
       '']
count_members = 0
undocumented = []   # types and members without a description (the API rules' check below)
events = []         # (type, member, its handler's type, its description) of every hook
mentions = []       # (type, member, kind, signature) of every member: where each type is used in the API
xml_docs = []       # (documentation ID, description, stable since) for UnderRailWorks.xml
for tname in sorted(types, key=lambda n: display(n).lower()):
    t = types[tname]
    if not t['kind']:
        continue
    name = display(tname)
    path = re.sub(r'<[^>]*>', '', name)
    kind = {'static class': 'class', 'abstract class': 'class', 'sealed class': 'class'}.get(t['kind'], t['kind'])
    if t['base'].endswith('MulticastDelegate'):
        kind = 'delegate'
    src = type_file.get(path, '?')
    out.append('## ' + name + '  _(' + kind + ', ' + src + ')_' + ('  **Stable** since ' + t['stable'] if t['stable'] else ''))
    doc = type_docs.get(path, '')
    if doc and t.get('id'):
        xml_docs.append((t['id'], doc, t['stable']))
    if doc:
        out += ['', doc]
    out.append('')
    if t['values']:
        out.append('Values: `' + ', '.join(n for _, n in sorted(t['values'])) + '`')
        out.append('')
        continue
    if not doc:
        undocumented.append(path)
    if kind == 'delegate':      # its signature: the handler a mod writes
        inv = next((member(x, tname) for x in t['members'] if re.match(r'^(virtual )?method .* Invoke\(', x)), None)
        if inv:
            out += ['Signature: `' + inv[2].replace(' Invoke(', ' ' + name.split('.')[-1] + '(', 1) + '`', '']
    seen = {}
    rows = []
    boiler = False
    for text, since, mid in zip(t['members'], t.get('stables', []), t.get('ids', [])):
        mk, mname, sig = member(text, tname)
        if t['base'].endswith('MulticastDelegate') and mname in ('Invoke', 'BeginInvoke', 'EndInvoke') or (t['base'].endswith('MulticastDelegate') and mk == 'ctor'):
            continue        # a delegate's compiler-made members: its type line says how it's called
        if mname in BOILER and (mname != 'Equals' or re.search(r'\bEquals\([^,]*\)$', sig)):      # not Condition.Equals(a, b)
            boiler = True
            continue
        i = seen.get(mname, 0)
        seen[mname] = i + 1
        ps = None
        pm = re.search(r'\((.*)\)$', sig) if mk in ('method', 'ctor') else None
        if pm:
            ps = tuple(m.group(1) for m in (re.search(r'(\w+)\s*$', x.split('=')[0].strip()) for x in split_top(pm.group(1))) if m) if pm.group(1).strip() else ()
        typed = tuple(re.sub(r'\s+', ' ', x.split('=')[0].strip()) for x in split_top(pm.group(1))) if pm and pm.group(1).strip() else ()
        d = doc_for(tname, mname, i, ps, typed)
        if mname == 'ToString' and not d:
            continue
        if not d and mk != 'ctor':
            undocumented.append(path + '.' + mname)
        ev = re.match(r'^(?:static )?(?:readonly )?(?:Hook|ReplaceHook)<(.*)> \w+(?: \{ .* \})?$', sig)
        if ev and mk in ('field', 'property'):
            events.append((path, mname, ev.group(1), d or ''))
        mentions.append((path, mname, mk, sig))
        if d and mid:
            xml_docs.append((mid, d, since))
        order = {'ctor': 0, 'field': 1, 'property': 2, 'event': 3, 'method': 4, 'operator': 5}.get(mk, 6)
        rows.append((order, mname.lower(), '- `' + sig + '`' + (' **(stable since ' + since + ')**' if since else '') + ((' — ' + d) if d else '')))
    for _, _, r in sorted(rows, key=lambda r: (r[0], r[1])):
        out.append(r)
    if boiler:
        out.append('- `==`, `!=`, `Equals`: two handles of the same game thing are equal (Works makes a new handle each time you ask).')
    if t.get('obsolete'):
        olds = sorted((member(text, tname)[1], why) for text, why in t['obsolete'])
        out += ['', '_Old names, still working for mods built with them (the compiler warns):_ ' + '; '.join('`' + n + '` (' + w + ')' for n, w in olds) + '.']
    count_members += len(rows)
    out.append('')
os.makedirs(os.path.join(root, 'docs'), exist_ok=True)
open(os.path.join(root, 'docs', 'API.md'), 'w', encoding='utf-8').write('\n'.join(out))
if '--xml' in sys.argv:
    def xml_text(text):
        text = text.replace('&', '&amp;').replace('<', '&lt;').replace('>', '&gt;')
        return re.sub(r'`([^`]+)`', r'<c>\1</c>', text)
    xml = ['<?xml version="1.0" encoding="utf-8"?>',
           '<!-- UnderRailWorks API descriptions for IntelliSense, written by tools/apidoc/apidoc.py from the source comments',
           '     (the same text as the API reference, https://rhiyo.github.io/UnderRailWorks/api/). Everything is experimental',
           '     unless its remarks say it is stable (docs/Versioning.md). -->',
           '<doc>', '  <assembly><name>UnderRailWorks</name></assembly>', '  <members>']
    for mid, d, since in sorted(xml_docs):
        xml.append('    <member name="' + mid.replace('&', '&amp;').replace('"', '&quot;').replace('<', '&lt;') + '"><summary>' + xml_text(d) + '</summary>'
                   + ('<remarks>Stable since ' + since + '.</remarks>' if since else '') + '</member>')
    xml += ['  </members>', '</doc>', '']
    open(sys.argv[sys.argv.index('--xml') + 1], 'w', encoding='utf-8').write('\n'.join(xml))
print('docs/API.md:', sum(1 for t in types.values() if t['kind']), 'types,', count_members, 'members')


# --- docs/Console.md: Works' console commands, from their own help texts (Commands.Add in src/Runtime) -------------
commands = {}
for path in glob.glob(os.path.join(root, 'src', 'Runtime', '*.cs')):
    text = open(path, encoding='utf-8').read()
    for m in re.finditer(r'Add\("UnderRailWorks", "(works(?:\.[a-z.]+)?)", "((?:[^"\\]|\\.)*)"', text):
        commands[m.group(1)] = m.group(2).encode('utf-8').decode('unicode_escape')
def command_rows(tests):
    rows = []
    for name in sorted(commands):
        help_text = commands[name]
        if ('(tests)' in help_text or '(testing)' in help_text or 'debugging' in help_text) != tests:
            continue
        usage, _, what = help_text.partition(': ')
        hidden = ' *(test runs only)*' if '(tests)' in help_text else ''
        rows.append('| `' + usage.replace('|', '\\|') + '` | ' + what.replace('|', '\\|').replace('(tests) ', '').replace(' (tests)', '') + hidden + ' |')
    return rows
console_md = ['# Console commands', '',
              'The game\'s console opens with the `` ` `` key (the one left of 1). Works adds these commands; mods add their own with '
              '`Commands.Add` (see the [Cookbook](Cookbook.md)). `works` in the console lists every command Works and the mods added, with its help. Generated from the commands\' own '
              'help texts by `tools/apidoc/apidoc.py`.', '',
              '## For players and modders', '', '| Command | What it does |', '|---|---|'] + command_rows(False) + \
             ['', '## For testing and debugging', '', 'Used by Works\' own tests, or to look into a problem. The ones marked *test runs only* exist only in a '
              'test run (`UNDERRAILWORKS_TEST=1`): otherwise the console doesn\'t know them and `works` '
              'doesn\'t list them.', '',
              '| Command | What it does |', '|---|---|'] + command_rows(True) + ['']
open(os.path.join(root, 'docs', 'Console.md'), 'w', encoding='utf-8').write('\n'.join(console_md))


# --- The API rules (API-RULES.md), checked on every build -----------------------------------------------------------
# Things that were already there before a rule are listed in tools/apidoc/exceptions.txt; anything new must keep to it,
# so build.sh fails (exit 3) on a new break. Fixing an old one: take it off the list (the check says which are fixed).
GAME_WIDE = {'Update', 'GameTimeAdvanced', 'NewGame', 'GameLoaded', 'GameStarted', 'ZoneLoaded', 'ZoneSettled',
             'Saving', 'Saved', 'ExpansionsChanged', 'GameEnding'}
public_classes = {re.sub(r'<[^>]*>', '', display(n)) for n, t in types.items()
                  if t['kind'] and 'class' in t['kind'] and not t['base'].endswith('MulticastDelegate')}
found = {'undocumented': set(undocumented), 'loose-events': set(), 'func-hooks': set(), 'entity-args': set(), 'gameevents': set()}
# A hook's handler is Action<T>, or Func<T, R> when the hook's description says what the handler returns; never a
# delegate type of its own (its parameters, ref/out values and return could never change). T is an argument class:
# a Works class made for events.
arg_of = {}         # argument class -> the hooks that take it
cancellables = {re.sub(r'<[^>]*>', '', display(n)) for n, t in types.items() if t['base'].endswith('UnderRailWorks.Cancellable')}
found['cancel-after'] = set()
for path, name, handler, doc in events:
    hook = path + '.' + name
    m = re.match(r'^(Action|Func)<(.*)>$', handler)
    args = [a.strip() for a in split_top(m.group(2))] if m else []
    if not m or len(args) != (1 if m.group(1) == 'Action' else 2) or args[0] not in public_classes:
        found['loose-events'].add(hook)
        continue
    if m.group(1) == 'Func' and 'return' not in doc.lower():
        found['func-hooks'].add(hook)
    arg_of.setdefault(args[0], []).append(hook)
    if path == 'GameEvents' and name not in GAME_WIDE:
        found['gameevents'].add(hook)
    # Only a before-event (named -ing, or Modify...) can be vetoed: an after-event's argument can't be a Cancellable (Cancel would
    # compile, run and do nothing).
    if not name.endswith('ing') and not name.startswith('Modify') and args[0] in cancellables:
        found['cancel-after'].add(hook)
# An argument class is used only as a handler's argument: in Action<T> / Func<T, ...> (a hook's or a callback's), and
# as a member's type in another argument class. A class the API also hands out or takes elsewhere (Character, Item,
# UiElement, OpenWindow, a widget, a config...) is an entity, not made for the event: it can't gain fields about it.
for T, hooks in arg_of.items():
    for owner, mname, mk, sig in mentions:
        if owner != T and owner in arg_of:
            continue
        rest = sig
        if mk == 'property':
            rest = re.sub(r'\b' + re.escape(mname) + r'(?= \{)', '', rest, count=1)
        elif mk == 'field':
            rest = re.sub(r'\b' + re.escape(mname) + r'$', '', rest)
        elif mk in ('method', 'ctor'):
            rest = re.sub(r'\b' + re.escape(mname) + r'(?=(<[^()]*>)?\()', '', rest, count=1)
        rest = re.sub(r'\b(Action|Func)<' + re.escape(T) + r'\b', r'\1<', rest)
        if re.search(r'(?<![\w.])' + re.escape(T) + r'\b', rest):
            for hook in hooks:
                found['entity-args'].add(hook)
            print('API rules: ' + T + ' (the argument of ' + ', '.join(hooks) + ') is also used by ' + owner + '.' + mname
                  + ': `' + sig + '`', file=sys.stderr)
            break
# Every type is filed in one area of the reference (tools/site/areas.txt).
areas_path = os.path.join(root, 'tools', 'site', 'areas.txt')
filed = set()
for line in open(areas_path, encoding='utf-8'):
    if line.strip() and not line.startswith(('#', '[')):
        filed |= {x.strip() for x in line.split(',') if x.strip()}
found['unfiled'] = {display(n) for n, t in types.items() if t['kind']} - filed
# Every member of a public enum has its number written out: a mod compiles the number in, so inserting a member
# without one would renumber the rest under every built mod. Enums are append-only (API-RULES.md).
found['implicit-enums'] = set()
for fpath in sorted(glob.glob(os.path.join(root, 'src', 'Runtime', '*.cs'))):
    text = open(fpath, encoding='utf-8').read()
    for em in re.finditer(r'public enum (\w+)\s*(?::\s*\w+\s*)?\{([^}]*)\}', text):
        body = re.sub(r'//[^\n]*', '', em.group(2))
        body = re.sub(r'\[[^\]]*\]', '', body)
        for part in body.split(','):
            part = part.strip()
            if part and '=' not in part:
                found['implicit-enums'].add(em.group(1) + '.' + part)
exc_path = os.path.join(root, 'tools', 'apidoc', 'exceptions.txt')
known = {k: set() for k in found}
section = None
if os.path.exists(exc_path):
    for line in open(exc_path, encoding='utf-8'):
        line = line.strip()
        if not line or line.startswith('#'):
            continue
        if line.startswith('['):
            section = line.strip('[]')
            continue
        known.setdefault(section, set()).add(line)
if '--write-exceptions' in sys.argv:
    with open(exc_path, 'w', encoding='utf-8') as f:
        f.write('# Parts of the public API from before a rule of API-RULES.md (checked by apidoc.py on\n'
                '# every build). Nothing gets added here: new parts keep to the rules. Take a line off when it\'s fixed.\n')
        for k in found:
            if k == 'unfiled':
                continue
            f.write('\n[' + k + ']\n' + ''.join(x + '\n' for x in sorted(found[k])))
    sys.exit(0)
WHY = {'undocumented': 'no description (a // comment above it, saying what it is and when to use it)',
       'loose-events': 'a hook whose handler isn\'t Action<T> or Func<T, R> with T one class of Works\' (an argument object can gain fields later; loose values, a delegate type of its own, ref/out values can\'t)',
       'func-hooks': 'a hook whose handler returns a value (Func) without its description saying what it returns',
       'entity-args': 'a hook whose argument is a class the API also uses elsewhere (an entity such as Character, Item, UiElement: it can\'t gain fields about the event; give the event an argument class of its own)',
       'gameevents': 'in GameEvents but not game-wide (put it in its area\'s class: Items.Using, Trade.Opened...)',
       'unfiled': 'a type in no area of the reference (add it to tools/site/areas.txt)',
       'cancel-after': 'a hook not named -ing or Modify... (after the fact) whose argument is a Cancellable: Cancel() would do nothing there (give the after-event an argument class of its own, as LockAttempt / LockResult)',
       'implicit-enums': 'a public enum member without its number written out (`Name = 3`; enums are append-only, never renumbered)'}
bad = False
for k in found:
    new_ones = sorted(found[k] - known.get(k, set()))
    gone = sorted(known.get(k, set()) - found[k]) if k != 'unfiled' else []
    if new_ones:
        bad = True
        print('API rules: ' + WHY[k] + ':', file=sys.stderr)
        for x in new_ones:
            print('  ' + x, file=sys.stderr)
    if gone:
        print('API rules: fixed, take off tools/apidoc/exceptions.txt [' + k + ']: ' + ', '.join(gone), file=sys.stderr)
if bad:
    sys.exit(3)

