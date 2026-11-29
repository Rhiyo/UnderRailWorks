# MkDocs hook for the documentation site (mkdocs.yml, .github/workflows/docs.yml).
# At build time, in memory (nothing is written into docs/ or committed):
# - docs/API.md is split into one page per type (api/<Type>.md) plus api/index.md (the "which to use" table and every
#   type grouped by area, from tools/site/areas.txt); the API reference nav has a section per area. API.md itself isn't
#   published. A type in no area, or an area naming a type that doesn't exist, is a warning (an error with --strict, as
#   the Docs workflow builds): new API gets filed.
# - UI.md (repo root) is published as UI.md.
# - Links to API.md and ../UI.md in the other pages are pointed at those pages.
import logging
import os
import re

from mkdocs.structure.files import File

log = logging.getLogger('mkdocs.plugins.underrailworks')

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
HEADING = re.compile(r'^## (.+?)(?:  _\((\w+), ([^)]+)\)_)?(  \*\*Preview\*\*.*)?$')

_pages = {}  # src_uri -> markdown
_types = []  # (name, kind, file, preview, summary, src_uri)
_areas = []  # (title, description, [type names]) from tools/site/areas.txt, in its order


def _read_areas():
    # tools/site/areas.txt: "[Area title] One-line description." then the area's types, comma-separated, on the lines
    # below; "#" starts a comment.
    _areas.clear()
    path = os.path.join(ROOT, 'tools', 'site', 'areas.txt')
    if not os.path.exists(path):
        return
    for raw in open(path, encoding='utf-8'):
        line = raw.split('#', 1)[0].strip()
        if not line:
            continue
        m = re.match(r'^\[(.+?)\]\s*(.*)$', line)
        if m:
            _areas.append((m.group(1).strip(), m.group(2).strip(), []))
        elif _areas:
            _areas[-1][2].extend(t.strip() for t in line.split(',') if t.strip())


def _file_name(name):
    return re.sub(r'[^A-Za-z0-9_]+', '-', name).strip('-')


def _html(name):
    return name.replace('<', '&lt;').replace('>', '&gt;')


_groups = []  # (title, description, [type tuples]) as shown


def _anchor(title):
    return re.sub(r'[^a-z0-9]+', '-', title.lower()).strip('-')


def _summary(text):
    text = ' '.join(text.split())
    m = re.match(r'(.+?[.:;])(\s|$)', text)
    s = m.group(1) if m else text
    return (s[:157] + '...') if len(s) > 160 else s


def _split_api():
    _pages.clear()
    _types.clear()
    lines = open(os.path.join(ROOT, 'docs', 'API.md'), encoding='utf-8').read().split('\n')
    intro, sections, cur = [], [], None
    for line in lines:
        m = HEADING.match(line)
        if m:
            cur = [m, []]
            sections.append(cur)
        elif cur is None:
            if not line.startswith('# '):
                intro.append(line)
        else:
            cur[1].append(line)
    extra = []  # sections that aren't types ("Interface: which to use") go on the index
    for m, body in sections:
        name, kind, src, preview = m.group(1), m.group(2), m.group(3), m.group(4)
        if not kind:
            extra += ['## ' + name] + body
            continue
        uri = 'api/' + _file_name(name) + '.md'
        doc = next((l for l in body if l.strip() and not l.startswith('- ') and not l.startswith('Values:')), '')
        _types.append((name, kind, src, bool(preview), _summary(doc), uri))
        head = ['# ' + _html(name), '', '_' + kind + ', `' + src + '`_' + (preview or '')]
        page = head + body + ['', '[All types](index.md)', '']
        _pages[uri] = '\n'.join(page)
    intro_text = '\n'.join(intro).strip().replace('docs/Versioning.md', '[Versioning](../Versioning.md)')
    _read_areas()
    by_name = {t[0]: t for t in _types}
    filed = set()
    for title, _, names in _areas:
        for n in names:
            if n not in by_name:
                log.warning('tools/site/areas.txt: [%s] names %s, which is not a type in docs/API.md', title, n)
            filed.add(n)
    unfiled = sorted((n for n in by_name if n not in filed), key=str.lower)
    for n in unfiled:
        log.warning('API type %s is in no area of tools/site/areas.txt: add it to one', n)
    groups = [(t, d, [by_name[n] for n in names if n in by_name]) for t, d, names in _areas]
    if unfiled:
        groups.append(('Other', 'Not filed under an area yet.', [by_name[n] for n in unfiled]))
    _groups[:] = groups
    out = ['# API reference', '', intro_text, ''] + extra + ['## By area', '']
    out.append(' · '.join('[' + t + '](#' + _anchor(t) + ')' for t, _, _ in groups))
    out.append('')
    for title, desc, types in groups:
        out += ['### ' + title, '']
        if desc:
            out += [desc, '']
        out += ['| Type | Kind | |', '|---|---|---|']
        for name, kind, src, preview, summary, uri in types:
            note = ('**Preview** ' if preview else '') + summary.replace('|', '\\|')
            out.append('| [' + _html(name) + '](' + uri[4:] + ') | ' + kind + ' | ' + note + ' |')
        out.append('')
    _pages['api/index.md'] = '\n'.join(out)
    _pages['UI.md'] = open(os.path.join(ROOT, 'UI.md'), encoding='utf-8').read()


def on_config(config, **kwargs):
    _split_api()
    nav = config['nav'] or []
    for i, item in enumerate(nav):
        if isinstance(item, dict) and list(item.values()) == ['api/index.md']:
            title = list(item.keys())[0]
            children = ['api/index.md'] + [{t: [{n: uri} for n, _, _, _, _, uri in types]} for t, _, types in _groups]
            nav[i] = {title: children}
    return config


def on_files(files, config, **kwargs):
    api = files.get_file_from_path('API.md')
    if api:
        files.remove(api)
    for uri, content in _pages.items():
        files.append(File.generated(config, uri, content=content))
    return files


def on_page_markdown(markdown, page, config, files, **kwargs):
    markdown = re.sub(r'\]\(API\.md(#[^)]*)?\)', lambda m: '](api/index.md' + (m.group(1) or '') + ')', markdown)
    return markdown.replace('](../UI.md)', '](UI.md)')
