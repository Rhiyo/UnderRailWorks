#!/usr/bin/env python3
# Writes docs/API.md: every public type and member of namespace UnderRailWorks (not .Internal).
# - What exists comes from the compiled DLL (build/api-docs.txt: tools/apicheck/ApiSurface.cs --docs), so the list is
#   exactly the public API, Preview parts marked, nested types and attributes included.
# - What it says comes from the source: the // comment lines just above a declaration (or, without them, a // comment
#   at the end of its line), matched by type and member name. src/Runtime/*.cs is read with a tracker of which type
#   each line is in, so members of internal classes never land on a public one.
import os
import re
import glob
import sys

root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
surface_path = os.path.join(root, 'build', 'api-docs.txt')
if not os.path.exists(surface_path):
    sys.exit('apidoc: no build/api-docs.txt (build.sh writes it with ApiSurface --docs)')

# --- What exists: the DLL ------------------------------------------------------------------------------------------
TYPE_KINDS = re.compile(r'^(static class|abstract class|sealed class|class|struct|enum|interface)\b')
types = {}  # full name (UnderRailWorks.X.Y<T>) -> {kind, base, preview, members: [(kind, preview, text, name)], values}
for line in open(surface_path, encoding='utf-8'):
    if ' :: ' not in line:
        continue
    tname, rest = line.rstrip('\n').split(' :: ', 1)
    if not tname.startswith('UnderRailWorks.') or tname.startswith('UnderRailWorks.Internal.'):
        continue
    t = types.setdefault(tname, {'kind': None, 'base': '', 'preview': False, 'members': [], 'values': []})
    m = TYPE_KINDS.match(rest)
    if m:
        t['kind'] = m.group(1)
        t['preview'] = rest.endswith('[preview]')
        b = re.search(r' : ([^(\[]+)', rest)
        t['base'] = b.group(1).strip() if b else ''
        continue
    preview = rest.startswith('[preview] ')
    if preview:
        rest = rest[len('[preview] '):]
    v = re.match(r'^(\w+) = (-?\d+)$', rest)
    if v:
        t['values'].append((int(v.group(2)), v.group(1)))
        continue
    t['members'].append(rest)
    t.setdefault('previews', []).append(preview)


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
    m = re.match(r'^((?:readonly |const )?)field (.+) (\w+)$', text)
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
type_docs = {}  # type short name path -> comment
type_file = {}  # type short name path -> file
DECL = re.compile(r'\b(class|struct|enum|interface)\s+(\w+)|\bdelegate\s+[\w<>\[\],. ?]+?\s+(\w+)\s*[<(]')


def strip_strings(line):
    line = re.sub(r'@"(?:[^"]|"")*"', '""', line)
    line = re.sub(r'"(?:\\.|[^"\\])*"', '""', line)
    return re.sub(r"'(?:\\.|[^'\\])'", "''", line)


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
    stack = []      # [(name, depth inside its body, public?)]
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
            public = in_api and bool(re.search(r'\bpublic\b', code[:dm.start()])) and (cur is None or cur[2])
            path_name = '.'.join([x[0] for x in stack] + [name])
            if public:
                type_file.setdefault(path_name, fname)
                doc = ' '.join(comment) or (trailing if trailing else '')
                if doc and path_name not in type_docs:
                    type_docs[path_name] = doc
                # An enum's values on the same line or the lines below are taken from the DLL; nothing to read here.
            pending = None if delegate else (name, public)
        elif in_api and direct and cur[2] and re.search(r'\bpublic\b', code):
            n = member_name(code.strip())
            if n:
                key = ('.'.join(x[0] for x in stack), n)
                doc = ' '.join(comment) or trailing
                docs.setdefault(key, []).append(doc)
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
                    stack.append((pending[0], depth, pending[1]))
                    pending = None
            elif ch == '}':
                if stack and depth == stack[-1][1]:
                    stack.pop()
                depth -= 1
        if pending and code.rstrip().endswith(';'):
            pending = None


def doc_for(tname, name, index):
    path = display(tname).replace('<T>', '')
    path = re.sub(r'<[^>]*>', '', path)
    found = docs.get((path, name), [])
    if index < len(found) and found[index]:
        return found[index]
    return next((d for d in found if d), '')


# --- Output --------------------------------------------------------------------------------------------------------
BOILER = {'Equals', 'GetHashCode', 'op_Equality', 'op_Inequality'}
out = ['# UnderRailWorks API reference', '',
       'Generated by `tools/apidoc/apidoc.py` from the compiled API and the source comments (namespace `UnderRailWorks`). '
       'Parts marked **Preview** aren\'t covered by the API version yet: they may change in any release (docs/Versioning.md).', '',
       '## Interface: which to use', '',
       'Use the game\'s own windows where one fits: they are right at every resolution and interface size. Rules: UI.md.', '',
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
for tname in sorted(types, key=lambda n: display(n).lower()):
    t = types[tname]
    if not t['kind']:
        continue
    name = display(tname)
    path = re.sub(r'<[^>]*>', '', name)
    kind = {'static class': 'class', 'abstract class': 'class', 'sealed class': 'class'}.get(t['kind'], t['kind'])
    src = type_file.get(path, '?')
    out.append('## ' + name + '  _(' + kind + ', ' + src + ')_' + ('  **Preview**: may change in any Works release' if t['preview'] else ''))
    doc = type_docs.get(path, '')
    if doc:
        out += ['', doc]
    out.append('')
    if t['values']:
        out.append('Values: `' + ', '.join(n for _, n in sorted(t['values'])) + '`')
        out.append('')
        continue
    seen = {}
    rows = []
    boiler = False
    for text, preview in zip(t['members'], t.get('previews', [])):
        mk, mname, sig = member(text, tname)
        if mname in BOILER:
            boiler = True
            continue
        i = seen.get(mname, 0)
        seen[mname] = i + 1
        d = doc_for(tname, mname, i)
        if mname == 'ToString' and not d:
            continue
        order = {'ctor': 0, 'field': 1, 'property': 2, 'event': 3, 'method': 4, 'operator': 5}.get(mk, 6)
        rows.append((order, mname.lower(), '- `' + sig + '`' + (' **(preview)**' if preview and not t['preview'] else '') + ((' — ' + d) if d else '')))
    for _, _, r in sorted(rows, key=lambda r: (r[0], r[1])):
        out.append(r)
    if boiler:
        out.append('- `==`, `!=`, `Equals`: two handles of the same game thing are equal (Works makes a new handle each time you ask).')
    count_members += len(rows)
    out.append('')
os.makedirs(os.path.join(root, 'docs'), exist_ok=True)
open(os.path.join(root, 'docs', 'API.md'), 'w', encoding='utf-8').write('\n'.join(out))
print('docs/API.md:', sum(1 for t in types.values() if t['kind']), 'types,', count_members, 'members')
