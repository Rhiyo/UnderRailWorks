// Build step: XNA 4.0 facades for mods that look XNA up by name at run time (a mod for the stock game iterating
// AppDomain.GetAssemblies() for "Microsoft.Xna.Framework.Game", or Type.GetType("..., Microsoft.Xna.Framework,
// Version=4.0.0.0, ..., PublicKeyToken=842cf8be1de50553")). One assembly per section of xna-types.txt, with XNA 4.0's
// identity (name, 4.0.0.0, neutral, XNA's public key, so its token is 842cf8be1de50553) and nothing in it but a type
// forward per name to FNA: no code, no Microsoft binary, no signature (.NET 10 never checks strong-name signatures).
// Works loads them at its start (XnaFacades in src/Runtime/ModLoader.cs).
// Usage: mono XnaFacades.exe <xna-types.txt> <FNA.dll> <out folder> [<public key file>]
// (the public key file: XNA's public key alone, for a test stand-in delay-signed with it: tools/testmods/XnaMod)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;

static class XnaFacades
{
    // XNA 4.0's public key (public: every XNA 4.0 assembly carries it; its token is 842cf8be1de50553).
    const string XnaPublicKey = "0024000004800000140100000602000000240000525341310008000001000100c7835d93a2bf56c5649c2a0b9af5806803b7a4d0845e70c70f4b57d0d98d308301707d61625955bf0aa34590999324f362aedb9875ec9535a507399cf7dcaf41ab3672a6f2d2de1654fd3bda94c2ac80f7ebf73641c4d57f853a792ba33b442ae010895109171903d1b628caf31d1370fdd8774b3ce58fb2809fbfdb0cfddc7c0fe6ca9ee904c1c001db280b9d583ce3f586a6d7f412104a06a7f183a0c263bb0d9a5984e3c76d2052ad01e0f743ae4b5e19fcc1b2d6c9692de99699b0f7972f4b466f0a53e0ca18de547be55adf43a36564165bfc28de25f8a7b43038b22c07fe211d33cb24ad93fef0de4d67b28236bee129b08b943b1dbf702a6a305a6ab6";

    static int Main(string[] args)
    {
        var sections = new List<KeyValuePair<string, List<string>>>();
        foreach (var raw in File.ReadAllLines(args[0]))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            if (line.StartsWith("[")) { sections.Add(new KeyValuePair<string, List<string>>(line.Trim('[', ']'), new List<string>())); continue; }
            sections[sections.Count - 1].Value.Add(line);
        }
        var fnaModule = ModuleDefinition.ReadModule(args[1]);
        var fnaTypes = new HashSet<string>(fnaModule.Types.Where(t => t.IsPublic).SelectMany(t => new[] { t }.Concat(t.NestedTypes.Where(n => n.IsNestedPublic))).Select(t => t.FullName));
        var fna = fnaModule.Assembly.Name;
        var key = Enumerable.Range(0, XnaPublicKey.Length / 2).Select(i => Convert.ToByte(XnaPublicKey.Substring(i * 2, 2), 16)).ToArray();
        Directory.CreateDirectory(args[2]);
        if (args.Length > 3) File.WriteAllBytes(args[3], key);
        int bad = 0;
        foreach (var s in sections)
        {
            var missing = s.Value.Where(n => !fnaTypes.Contains(n)).ToList();
            foreach (var m in missing) Console.Error.WriteLine("XnaFacades: " + s.Key + ": " + m + " isn't a public type of FNA");
            bad += missing.Count;
            var name = new AssemblyNameDefinition(s.Key, new Version(4, 0, 0, 0)) { PublicKey = key, HashAlgorithm = AssemblyHashAlgorithm.SHA1 };
            var asm = AssemblyDefinition.CreateAssembly(name, s.Key + ".dll", new ModuleParameters { Kind = ModuleKind.Dll, Runtime = TargetRuntime.Net_4_0 });
            var module = asm.MainModule;
            module.Attributes = ModuleAttributes.ILOnly;     // not StrongNameSigned: there is no signature
            var target = new AssemblyNameReference(fna.Name, fna.Version) { PublicKeyToken = fna.PublicKeyToken, Culture = fna.Culture };
            module.AssemblyReferences.Add(target);
            var outer = new Dictionary<string, ExportedType>();
            foreach (var full in s.Value.Where(n => !n.Contains('/')))
            {
                int dot = full.LastIndexOf('.');
                var e = new ExportedType(full.Substring(0, dot), full.Substring(dot + 1), module, target) { Attributes = TypeAttributes.Forwarder };
                module.ExportedTypes.Add(e);
                outer[full] = e;
            }
            foreach (var full in s.Value.Where(n => n.Contains('/')))
            {
                var parts = full.Split('/');
                ExportedType decl;
                if (!outer.TryGetValue(parts[0], out decl)) { Console.Error.WriteLine("XnaFacades: " + s.Key + ": " + full + ": its outer type isn't listed"); bad++; continue; }
                module.ExportedTypes.Add(new ExportedType("", parts[1], module, target) { DeclaringType = decl, Attributes = TypeAttributes.NestedPublic });     // as C# compilers write a forwarded type's nested ones
            }
            asm.Write(Path.Combine(args[2], s.Key + ".dll"), new WriterParameters { DeterministicMvid = true });
            Console.WriteLine(s.Key + ".dll: " + s.Value.Count + " types forwarded to " + fna.Name);
        }
        return bad == 0 ? 0 : 1;
    }
}
