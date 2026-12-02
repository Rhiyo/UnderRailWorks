#!/usr/bin/env python3
# trim-runtime.py <dotnet folder>: removes WPF from the bundled Windows .NET runtime (Microsoft.WindowsDesktop.App),
# and the debugging pieces from Microsoft.NETCore.App (DEBUG below).
# The game (UnderRail.Game.exe), Works and Harmony use WinForms (System.Windows.Forms, System.Design, System.Drawing)
# but nothing of WPF: measured by following every assembly reference from them through both frameworks
# (Mono.Cecil): about 49 MB of WindowsDesktop.App is never reached, nearly all of it WPF. Only the WPF family and its
# native libraries go; smaller unreached pieces WinForms might still load by name at run time stay (resource
# extensions, designer editors, VisualBasic, crypto, directory services). The framework's .deps.json lists every file
# and the host checks them, so the removed ones are taken out of it too.
import json, os, re, sys, glob

WPF = re.compile(r'^(Presentation(Core|Framework.*|UI)|ReachFramework|System\.Printing|System\.Windows\.Controls\.Ribbon|'
                 r'System\.Windows\.Input\.Manipulations|System\.Windows\.Presentation|System\.Xaml|UIAutomation.*|WindowsBase|'
                 r'WindowsFormsIntegration|DirectWriteForwarder|wpfgfx_cor3|PenImc_cor3|PresentationNative_cor3|'
                 r'D3DCompiler_47_cor3|vcruntime140_cor3)(\.resources)?\.dll$', re.I)

# The runtime's debugging and crash-dump pieces (about 6.4 MB): createdump.exe (writes a dump when
# DOTNET_DbgEnableMiniDump is set; Works never sets it, and its crash report is managed code: Launcher.Crashed),
# mscordbi.dll and mscordaccore*.dll (what a debugger such as Visual Studio or dotnet-dump attaches through; nothing
# loads them in a normal run) and Microsoft.DiaSymReader.Native.amd64.dll (writes Windows PDBs: the only user would be
# Harmony/MonoMod's debug dump of patched methods with Windows symbols, an author's tool; stack traces read portable
# PDBs with managed code). Someone debugging the game process gets them back from Microsoft's runtime zip of the same
# version (build.sh: DOTNET_VER).
DEBUG = re.compile(r'^(createdump\.exe|mscordbi\.dll|mscordaccore(_[a-z0-9_.]+)?\.dll|Microsoft\.DiaSymReader\.Native\.[a-z0-9]+\.dll)$', re.I)

def trim(dotnet, framework, pattern, what):
    roots = glob.glob(os.path.join(dotnet, 'shared', framework, '*'))
    if not roots: sys.exit('no ' + framework + ' in ' + dotnet)
    root = roots[0]
    removed, size = set(), 0
    for dirpath, _, files in os.walk(root):
        for f in files:
            if pattern.match(f):
                p = os.path.join(dirpath, f)
                size += os.path.getsize(p); os.remove(p)
                removed.add(os.path.relpath(p, root).replace(os.sep, '/'))
    deps_path = glob.glob(os.path.join(root, '*.deps.json'))[0]
    deps = json.load(open(deps_path, encoding='utf-8-sig'))
    for target in deps.get('targets', {}).values():
        for lib in target.values():
            for kind in ('runtime', 'native', 'resources'):
                entries = lib.get(kind)
                if entries:
                    for k in [k for k in entries if k.replace('\\', '/') in removed]:
                        del entries[k]
    json.dump(deps, open(deps_path, 'w', encoding='utf-8'), indent=2)
    print('runtime: removed %d %s files (%.1f MB)' % (len(removed), what, size / 1048576.0))
    return len(removed)

trim(sys.argv[1], 'Microsoft.WindowsDesktop.App', WPF, 'WPF')
if trim(sys.argv[1], 'Microsoft.NETCore.App', DEBUG, 'debugging') != 5:
    sys.exit('trim-runtime.py: expected 5 debugging files in Microsoft.NETCore.App (createdump, mscordbi, 2 mscordaccore, DiaSymReader): the runtime changed, check DEBUG')
