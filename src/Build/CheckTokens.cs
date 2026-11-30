// tools/check-release.sh: the patched game keeps every stock TypeDef, Field and MethodDef token (src/Installer/Tokens.cs).
// CheckTokens <stock underrail.exe> <patched UnderRail.Game.exe>: matches each stock type by its full name (nested
// ones as Outer/Inner) and its fields and methods by position and name; prints the first differences and exits 1
// on any.
using System;
using System.Linq;
using Mono.Cecil;

static class CheckTokens
{
    static int Main(string[] args)
    {
        var stock = ModuleDefinition.ReadModule(args[0]);
        var patched = ModuleDefinition.ReadModule(args[1]);
        var byName = patched.GetTypes().ToDictionary(t => t.FullName);
        int checkedCount = 0, wrong = 0;
        Action<string> bad = what => { if (wrong++ < 10) Console.WriteLine(what); };
        foreach (var t in stock.GetTypes())
        {
            TypeDefinition p;
            if (!byName.TryGetValue(t.FullName, out p)) { bad("missing type " + t.FullName); continue; }
            checkedCount++;
            if (p.MetadataToken != t.MetadataToken) bad("type " + t.FullName + " " + t.MetadataToken.ToUInt32().ToString("X8") + " -> " + p.MetadataToken.ToUInt32().ToString("X8"));
            for (int i = 0; i < t.Fields.Count; i++, checkedCount++)
                if (i >= p.Fields.Count || p.Fields[i].Name != t.Fields[i].Name || p.Fields[i].MetadataToken != t.Fields[i].MetadataToken) bad("field " + t.Fields[i].FullName);
            for (int i = 0; i < t.Methods.Count; i++, checkedCount++)
                if (i >= p.Methods.Count || p.Methods[i].Name != t.Methods[i].Name || p.Methods[i].MetadataToken != t.Methods[i].MetadataToken) bad("method " + t.Methods[i].FullName);
        }
        Console.WriteLine(checkedCount + " stock tokens checked, " + wrong + " differ");
        return wrong == 0 ? 0 : 1;
    }
}
