// The patched game keeps the stock game's metadata tokens: every TypeDef, Field and MethodDef has the same token (row
// number) in UnderRail.Game.exe as in the stock underrail.exe. Mods written for the stock game (VaultVox) recognise
// the game version by MethodBase.MetadataToken of game methods; under Works those must be the stock values.
//
// Why it needs work (measured Nov 30 2026, Cecil 0.11.1): Cecil numbers types depth first, each type followed by its
// nested types (MetadataBuilder.AttachTokens / AddTypes), and a type's fields and methods are numbered with it. The
// stock exe (Dotfuscator'd) has its 1,239 nested types spread among the top-level ones, so a plain Cecil write moved
// 8,242 of 8,757 types, 18,095 fields and 50,496 methods. Works' own patches add no type, field or method to the game.
//
// How: for the write, Cecil's type list is every type in stock row order (nested ones too, with no nested types of
// their own), so it numbers them as the stock exe did. Nesting is metadata (the NestedClass table, written by Cecil only
// for types inside NestedTypes): one placeholder type with one nested placeholder per real nested type makes Cecil
// write a NestedClass table of the right size, whose rows are then overwritten in place with the real pairs (and the
// placeholders' nested visibility flag cleared, as they are no longer nested). The placeholders are empty abstract
// sealed classes at the end (<UnderRailWorks>NestedClassRow*), after every stock row, so they move nothing.
// Anything unexpected (a NestedClass table that isn't as written) falls back to a plain write: the game still runs,
// only with other tokens. Tokens that moved anyway (a mod's patcher added members to the game's own types) are listed
// in TokenReport.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BindingFlags = System.Reflection.BindingFlags;
using Mono.Cecil;

static partial class Patcher
{
    // What the last WriteKeepingTokens did: null when every stock token was kept, else which moved and why (the
    // launcher logs it).
    internal static string TokenReport;

    // Every type, field and method of the stock game with its stock token, read before anything is patched.
    static Dictionary<IMetadataTokenProvider, uint> StockTokens(ModuleDefinition module)
    {
        var tokens = new Dictionary<IMetadataTokenProvider, uint>();
        foreach (var t in module.GetTypes())
        {
            tokens[t] = t.MetadataToken.ToUInt32();
            foreach (var f in t.Fields) tokens[f] = f.MetadataToken.ToUInt32();
            foreach (var m in t.Methods) tokens[m] = m.MetadataToken.ToUInt32();
        }
        return tokens;
    }

    // The stock members whose token differs after a write (Cecil sets each definition's token as it writes it).
    static List<string> MovedTokens(Dictionary<IMetadataTokenProvider, uint> stock)
    {
        var moved = new List<string>();
        foreach (var e in stock)
            if (e.Key.MetadataToken.ToUInt32() != e.Value)
                moved.Add(e.Key + " " + e.Value.ToString("X8") + " -> " + e.Key.MetadataToken.ToUInt32().ToString("X8"));
        return moved;
    }

    static byte[] WriteKeepingTokens(AssemblyDefinition asm, Dictionary<IMetadataTokenProvider, uint> stock)
    {
        TokenReport = null;
        byte[] image = null;
        string problem = null;
        try { image = TryKeepingTokens(asm, stock, out problem); }
        catch (Exception ex) { problem = "couldn't keep the stock order: " + ex.Message; }
        if (image == null)
        {
            var ms = new MemoryStream();
            asm.Write(ms);
            image = ms.ToArray();
        }
        // Cecil sets each definition's token as it writes it. Moved ones: a patcher changed the game's own types (or the
        // fallback write above).
        var moved = MovedTokens(stock);
        if (moved.Count > 0) TokenReport = (problem != null ? problem + "; " : "") + moved.Count + " stock tokens differ, e.g. " + moved[0];
        else if (problem != null) TokenReport = problem;
        return image;
    }

    static byte[] TryKeepingTokens(AssemblyDefinition asm, Dictionary<IMetadataTokenProvider, uint> stock, out string problem)
    {
        problem = null;
        var module = asm.MainModule;
        var all = module.GetTypes().ToList();
        // Stock types in their stock order, then types a patch added (in Cecil's order).
        var order = all.Where(t => stock.ContainsKey(t)).OrderBy(t => stock[t])
            .Concat(all.Where(t => !stock.ContainsKey(t))).ToList();
        var nested = order.Where(t => t.DeclaringType != null).ToList();

        var holder = new TypeDefinition("", "<UnderRailWorks>NestedClassRows", TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed, module.TypeSystem.Object);
        var rows = new List<TypeDefinition>();
        for (int i = 0; i < nested.Count; i++)
        {
            var row = new TypeDefinition("", "<UnderRailWorks>NestedClassRow" + i, TypeAttributes.NestedPrivate | TypeAttributes.Abstract | TypeAttributes.Sealed, module.TypeSystem.Object);
            holder.NestedTypes.Add(row);
            rows.Add(row);
        }
        module.Types.Add(holder);

        // Cecil's collections, set directly (Collection<T>.items / size), so nothing is detached or re-parented.
        var itemsField = typeof(Mono.Collections.Generic.Collection<TypeDefinition>).GetField("items", BindingFlags.Instance | BindingFlags.NonPublic);
        var sizeField = typeof(Mono.Collections.Generic.Collection<TypeDefinition>).GetField("size", BindingFlags.Instance | BindingFlags.NonPublic);
        if (itemsField == null || sizeField == null) { module.Types.Remove(holder); problem = "this Mono.Cecil has no Collection items/size"; return null; }
        var saved = new List<Tuple<object, object, object>>();
        Action<object, TypeDefinition[]> set = (collection, items) =>
        {
            saved.Add(Tuple.Create(collection, itemsField.GetValue(collection), sizeField.GetValue(collection)));
            itemsField.SetValue(collection, items);
            sizeField.SetValue(collection, items.Length);
        };
        byte[] image;
        try
        {
            set(module.Types, order.Concat(new[] { holder }).ToArray());
            foreach (var t in order.Where(t => t.HasNestedTypes)) set(t.NestedTypes, new TypeDefinition[0]);
            var ms = new MemoryStream();
            asm.Write(ms);
            image = ms.ToArray();
        }
        finally
        {
            for (int i = saved.Count - 1; i >= 0; i--) { itemsField.SetValue(saved[i].Item1, saved[i].Item2); sizeField.SetValue(saved[i].Item1, saved[i].Item3); }
            module.Types.Remove(holder);
        }

        // The NestedClass table as Cecil wrote it: one row per placeholder, sorted by nested type.
        var tables = new MetadataTables(image);
        if (tables.Rows[0x29] != nested.Count) { problem = "NestedClass has " + tables.Rows[0x29] + " rows, expected " + nested.Count; return null; }
        for (int i = 0; i < nested.Count; i++)
            if (tables.Read(0x29, i, 0) != rows[i].MetadataToken.RID || tables.Read(0x29, i, 1) != holder.MetadataToken.RID)
            { problem = "NestedClass row " + i + " isn't the placeholder Cecil should have written"; return null; }
        var pairs = nested.Select(t => new[] { t.MetadataToken.RID, t.DeclaringType.MetadataToken.RID }).OrderBy(p => p[0]).ToList();
        for (int i = 0; i < pairs.Count; i++) { tables.Write(0x29, i, 0, pairs[i][0]); tables.Write(0x29, i, 1, pairs[i][1]); }
        // The placeholders are top-level now: no nested visibility (TypeDef column 0, Flags).
        foreach (var row in rows)
        {
            int r = (int)row.MetadataToken.RID - 1;
            tables.Write(0x02, r, 0, tables.Read(0x02, r, 0) & ~(uint)TypeAttributes.VisibilityMask);
        }
        return image;
    }

    // The #~ stream of a .NET image: row counts and where each table's rows are, enough to read and overwrite
    // fixed-size columns in place (ECMA-335 II.24.2.6, tables 0x00-0x2C).
    sealed class MetadataTables
    {
        readonly byte[] pe;
        public readonly int[] Rows = new int[64];
        readonly int[] start = new int[64];
        readonly int[][] columns = new int[64][];

        public MetadataTables(byte[] image)
        {
            pe = image;
            int h = BitConverter.ToInt32(pe, 0x3C);
            int dirs = h + 24 + (BitConverter.ToUInt16(pe, h + 24) == 0x10b ? 96 : 112);
            int cli = Offset(BitConverter.ToInt32(pe, dirs + 14 * 8));
            int root = Offset(BitConverter.ToInt32(pe, cli + 8));
            if (BitConverter.ToUInt32(pe, root) != 0x424A5342) throw new Exception("no metadata root");
            int p = root + 16 + BitConverter.ToInt32(pe, root + 12) + 2;
            int streams = BitConverter.ToUInt16(pe, p); p += 2;
            int tables = -1;
            for (int i = 0; i < streams; i++)
            {
                int off = BitConverter.ToInt32(pe, p); p += 8;
                int nameStart = p;
                while (pe[p] != 0) p++;
                string name = System.Text.Encoding.ASCII.GetString(pe, nameStart, p - nameStart);
                p = nameStart + ((p - nameStart + 4) & ~3);
                if (name == "#~") tables = root + off;
            }
            if (tables < 0) throw new Exception("no #~ stream");
            int heaps = pe[tables + 6];
            ulong valid = BitConverter.ToUInt64(pe, tables + 8);
            p = tables + 24;
            for (int t = 0; t < 64; t++) if ((valid >> t & 1) != 0) { Rows[t] = BitConverter.ToInt32(pe, p); p += 4; }
            if ((heaps & 0x40) != 0) p += 4;
            int str = (heaps & 1) != 0 ? 4 : 2, guid = (heaps & 2) != 0 ? 4 : 2, blob = (heaps & 4) != 0 ? 4 : 2;
            Func<int, int> idx = t => Rows[t] < 0x10000 ? 2 : 4;
            Func<int, int[], int> coded = (bits, ts) => ts.Max(t => t < 0 ? 0 : Rows[t]) < (1 << (16 - bits)) ? 2 : 4;
            int typeDefOrRef = coded(2, new[] { 0x02, 0x01, 0x1B });
            int hasConstant = coded(2, new[] { 0x04, 0x08, 0x17 });
            int hasCustomAttribute = coded(5, new[] { 0x06, 0x04, 0x01, 0x02, 0x08, 0x09, 0x0A, 0x00, 0x0E, 0x17, 0x14, 0x11, 0x1A, 0x1B, 0x20, 0x23, 0x26, 0x27, 0x28, 0x2A, 0x2C, 0x2B });
            int hasFieldMarshal = coded(1, new[] { 0x04, 0x08 });
            int hasDeclSecurity = coded(2, new[] { 0x02, 0x06, 0x20 });
            int memberRefParent = coded(3, new[] { 0x02, 0x01, 0x1A, 0x06, 0x1B });
            int hasSemantics = coded(1, new[] { 0x14, 0x17 });
            int methodDefOrRef = coded(1, new[] { 0x06, 0x0A });
            int memberForwarded = coded(1, new[] { 0x04, 0x06 });
            int implementation = coded(2, new[] { 0x26, 0x23, 0x27 });
            int customAttributeType = coded(3, new[] { -1, -1, 0x06, 0x0A, -1 });
            int resolutionScope = coded(2, new[] { 0x00, 0x1A, 0x23, 0x01 });
            int typeOrMethodDef = coded(1, new[] { 0x02, 0x06 });
            columns[0x00] = new[] { 2, str, guid, guid, guid };
            columns[0x01] = new[] { resolutionScope, str, str };
            columns[0x02] = new[] { 4, str, str, typeDefOrRef, idx(0x04), idx(0x06) };
            columns[0x03] = new[] { idx(0x04) };
            columns[0x04] = new[] { 2, str, blob };
            columns[0x05] = new[] { idx(0x06) };
            columns[0x06] = new[] { 4, 2, 2, str, blob, idx(0x08) };
            columns[0x07] = new[] { idx(0x08) };
            columns[0x08] = new[] { 2, 2, str };
            columns[0x09] = new[] { idx(0x02), typeDefOrRef };
            columns[0x0A] = new[] { memberRefParent, str, blob };
            columns[0x0B] = new[] { 2, hasConstant, blob };
            columns[0x0C] = new[] { hasCustomAttribute, customAttributeType, blob };
            columns[0x0D] = new[] { hasFieldMarshal, blob };
            columns[0x0E] = new[] { 2, hasDeclSecurity, blob };
            columns[0x0F] = new[] { 2, 4, idx(0x02) };
            columns[0x10] = new[] { 4, idx(0x04) };
            columns[0x11] = new[] { blob };
            columns[0x12] = new[] { idx(0x02), idx(0x14) };
            columns[0x13] = new[] { idx(0x14) };
            columns[0x14] = new[] { 2, str, typeDefOrRef };
            columns[0x15] = new[] { idx(0x02), idx(0x17) };
            columns[0x16] = new[] { idx(0x17) };
            columns[0x17] = new[] { 2, str, blob };
            columns[0x18] = new[] { 2, idx(0x06), hasSemantics };
            columns[0x19] = new[] { idx(0x02), methodDefOrRef, methodDefOrRef };
            columns[0x1A] = new[] { str };
            columns[0x1B] = new[] { blob };
            columns[0x1C] = new[] { 2, memberForwarded, str, idx(0x1A) };
            columns[0x1D] = new[] { 4, idx(0x04) };
            columns[0x1E] = new[] { 4, 4 };
            columns[0x1F] = new[] { 4 };
            columns[0x20] = new[] { 4, 2, 2, 2, 2, 4, blob, str, str };
            columns[0x21] = new[] { 4 };
            columns[0x22] = new[] { 4, 4, 4 };
            columns[0x23] = new[] { 2, 2, 2, 2, 4, blob, str, str, blob };
            columns[0x24] = new[] { 4, idx(0x23) };
            columns[0x25] = new[] { 4, 4, 4, idx(0x23) };
            columns[0x26] = new[] { 4, str, blob };
            columns[0x27] = new[] { 4, 4, str, str, implementation };
            columns[0x28] = new[] { 4, 4, str, implementation };
            columns[0x29] = new[] { idx(0x02), idx(0x02) };
            columns[0x2A] = new[] { 2, 2, typeOrMethodDef, str };
            columns[0x2B] = new[] { methodDefOrRef, blob };
            columns[0x2C] = new[] { idx(0x2A), typeDefOrRef };
            for (int t = 0; t < 64; t++)
            {
                if (Rows[t] == 0) continue;
                if (columns[t] == null) throw new Exception("unknown metadata table 0x" + t.ToString("X2"));
                start[t] = p;
                p += Rows[t] * columns[t].Sum();
            }
        }

        int Offset(int rva)
        {
            int h = BitConverter.ToInt32(pe, 0x3C);
            int sections = BitConverter.ToUInt16(pe, h + 6), table = h + 24 + BitConverter.ToUInt16(pe, h + 20);
            for (int i = 0; i < sections; i++)
            {
                int s = table + i * 40, va = BitConverter.ToInt32(pe, s + 12), size = Math.Max(BitConverter.ToInt32(pe, s + 8), BitConverter.ToInt32(pe, s + 16)), raw = BitConverter.ToInt32(pe, s + 20);
                if (rva >= va && rva < va + size) return rva - va + raw;
            }
            throw new Exception("RVA " + rva + " in no section");
        }

        int At(int table, int row, int column, out int size)
        {
            if (row < 0 || row >= Rows[table]) throw new Exception("no row " + row + " in table 0x" + table.ToString("X2"));
            size = columns[table][column];
            return start[table] + row * columns[table].Sum() + columns[table].Take(column).Sum();
        }

        public uint Read(int table, int row, int column)
        {
            int at = At(table, row, column, out int size);
            return size == 2 ? BitConverter.ToUInt16(pe, at) : BitConverter.ToUInt32(pe, at);
        }

        public void Write(int table, int row, int column, uint value)
        {
            int at = At(table, row, column, out int size);
            if (size == 2) { if (value > 0xFFFF) throw new Exception("value too large"); Array.Copy(BitConverter.GetBytes((ushort)value), 0, pe, at, 2); }
            else Array.Copy(BitConverter.GetBytes(value), 0, pe, at, 4);
        }
    }
}
