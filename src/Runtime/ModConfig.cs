// UnderRailWorks: declarative mod settings, as tModLoader's ModConfig. A mod declares a class deriving from ModConfig
// with public fields; Works finds it, loads it from the mod's settings file (writing the file with comments and defaults
// the first time), builds its rows in Options -> Works, and writes changed values back on Accept. The mod writes no UI code.
//
//   public sealed class MyConfig : ModConfig
//   {
//       [Header("Visuals")]
//       [Label("Show the effect")] public bool ShowEffect = true;            // tick box
//       [Label("Strength"), Range(0, 100), Increment(5)] public int Strength = 75;   // slider
//       [Label("Style")] public Style Look = Style.Soft;                      // dropdown (enum; [Label] on members)
//       [Tooltip("Above its key in the settings file ([Hidden]: no row to hover).")] [Hidden] public bool Debug;   // ini only
//   }
//   ... in the mod: var config = GetConfig<MyConfig>();  config.Strength;  override OnChanged() to react.
//
// Field initialisers are the defaults ("Default settings" puts them back). Values are stored by field name: bool 1/0,
// int as a number, enum as its name in lower case (read in any case). Supported types: bool, int, float and double
// (as a slider in steps), enums, string (a text field); a public field of any other type makes the config fail to load
// (the mod fails with which field), as it could be written but never read back. A value in the file that doesn't read
// as its field's type is logged with its key, and the field keeps its value. The rows are built on SettingsPage, the
// low-level way to a settings page (a mod can have both: the config's rows come first).
using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// ModConfig: a heading above this setting's row (none in game on a [Hidden] field), and above its key in a newly
// written settings file.
[AttributeUsage(AttributeTargets.Field)] public sealed class HeaderAttribute : Attribute
{
    // The heading's text.
    public readonly string Text;
    public HeaderAttribute(string text) { Text = text; }
}
// ModConfig: the text shown for a setting (or an enum member) instead of its name.
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Class)] public sealed class LabelAttribute : Attribute
{
    // The text shown instead of the name.
    public readonly string Text;
    public LabelAttribute(string text) { Text = text; }
}
// ModConfig: a setting's description: its row's hover text in Options -> Works (SettingsPage.Tooltip), and written
// above its key when the settings file is first written (the only place for a [Hidden] one).
[AttributeUsage(AttributeTargets.Field)] public sealed class TooltipAttribute : Attribute
{
    // The description: hover text on the setting's row, and a comment in the settings file.
    public readonly string Text;
    public TooltipAttribute(string text) { Text = text; }
}
// ModConfig: a number setting's range, shown as a slider from Min to Max; values read from the settings file are kept
// inside it. Without it a slider goes 0-100 (int) or 0-1 (float).
[AttributeUsage(AttributeTargets.Field)] public sealed class RangeAttribute : Attribute
{
    // The slider's lowest value.
    public readonly float Min;
    // The slider's highest value.
    public readonly float Max;
    public RangeAttribute(float min, float max) { Min = min; Max = max; }
}
// ModConfig: the step a number setting's slider moves in (without it: 1 for int, 0.1 for float).
[AttributeUsage(AttributeTargets.Field)] public sealed class IncrementAttribute : Attribute
{
    // The slider's step.
    public readonly float Step;
    public IncrementAttribute(float step) { Step = step; }
}
// ModConfig: a change to this setting takes effect after the game is restarted, not when Options is accepted nor when
// the mod is reloaded (its row's label ends in "(after a restart)").
[AttributeUsage(AttributeTargets.Field)] public sealed class RestartRequiredAttribute : Attribute { }
// ModConfig: a setting kept in the settings file only, with no row in Options -> Works ("Default settings" leaves it).
[AttributeUsage(AttributeTargets.Field)] public sealed class HiddenAttribute : Attribute { }

// ModConfig: the row is greyed out unless another setting has a value. Settings that depend on others are applied
// live on the Options page while the player edits (before Accept).
// setting: a field of this config ("ShowEffect"), or another mod's setting ("OtherMod:Field"). value: what it must be:
// omitted = a tick box that's ticked; an enum's name, a number, "1"/"0"; "!x" = anything but x. Several attributes: all
// must hold.
//   [EnabledIf("ShowEffect")] public int Strength = 75;                 // greyed out while ShowEffect is off
//   [ShowIf("Style", "Custom")] public int CustomSize = 10;             // only shown while Style is Custom
//   [EnabledIfMod("Minimap")] public bool PinsOnMinimap = true;         // greyed out unless Minimap is loaded
//   [ShowIf("WallVision:ShowCovered")] public bool Outline = true;      // another mod's setting
[AttributeUsage(AttributeTargets.Field, AllowMultiple = true)] public sealed class EnabledIfAttribute : Attribute
{
    // The setting it depends on: a field of this config, or "OtherMod:Field".
    public readonly string Setting;
    // The value that setting must have (null: a ticked tick box; "!x": anything but x).
    public readonly string Value;
    public EnabledIfAttribute(string setting, string value = null) { Setting = setting; Value = value; }
}
// ModConfig: the row is shown only while another setting has a value (see the comment above EnabledIf).
[AttributeUsage(AttributeTargets.Field, AllowMultiple = true)] public sealed class ShowIfAttribute : Attribute
{
    // The setting it depends on: a field of this config, or "OtherMod:Field".
    public readonly string Setting;
    // The value that setting must have (null: a ticked tick box; "!x": anything but x).
    public readonly string Value;
    public ShowIfAttribute(string setting, string value = null) { Setting = setting; Value = value; }
}
// ModConfig: the row is greyed out unless the named mod is loaded.
[AttributeUsage(AttributeTargets.Field, AllowMultiple = true)] public sealed class EnabledIfModAttribute : Attribute
{
    // The id of the mod that must be loaded.
    public readonly string Mod;
    public EnabledIfModAttribute(string mod) { Mod = mod; }
}
// ModConfig: the row is shown only while the named mod is loaded.
[AttributeUsage(AttributeTargets.Field, AllowMultiple = true)] public sealed class ShowIfModAttribute : Attribute
{
    // The id of the mod that must be loaded.
    public readonly string Mod;
    public ShowIfModAttribute(string mod) { Mod = mod; }
}

// The Options page while the player edits it (ModConfig.OnEdit): read and change settings as the rows show them now,
// this mod's or another loaded mod's. Values in the settings file's form: "1"/"0", an enum's name, a number. Changes are
// shown at once and saved with Accept (Cancel drops them). Set returns false when there's no such row.
public sealed class SettingsEdit
{
    internal SettingsEdit(string mod) { Mod = mod; }
    internal readonly string Mod;
    // This mod's setting as its row shows it now (else as in the settings file); null when there's no such setting.
    public string Get(string field) { return ModOptions.Value(Mod, field); }
    // Another mod's setting as its row shows it now (else as in its settings file); null when that mod isn't loaded,
    // has no settings page, or no such setting.
    public string Get(string mod, string field) { return ModOptions.Value(mod, field); }
    // This mod's setting is on ("1", "true" or "on"); false when off or missing.
    public bool On(string field) { return ModOptions.Truthy(Get(field)); }
    // Another mod's setting is on ("1", "true" or "on"); false when off, missing, or the mod isn't loaded.
    public bool On(string mod, string field) { return ModOptions.Truthy(Get(mod, field)); }
    // Changes this mod's row to value (bool, enum, number or text, written as the settings file holds it); doesn't call
    // OnEdit. False when the Options page isn't open or there's no such row.
    public bool Set(string field, object value) { return ModOptions.SetValue(Mod, field, ModConfig.Format(value)); }
    // Changes another mod's row to value, as Set(field, value). False when the Options page isn't open, that mod has no
    // page on it, or there's no such row.
    public bool Set(string mod, string field, object value) { return ModOptions.SetValue(mod, field, ModConfig.Format(value)); }
}


// Arguments of ModConfig.Changed: the config whose values changed.
public sealed class ConfigChange
{
    internal ConfigChange() { }
    // The config, with its new values (cast it to your config class).
    public ModConfig Config { get; internal set; }
}

// A mod's settings declared as a class of public fields: Works loads and saves them in the settings file and builds their
// rows.
public abstract class ModConfig
{ protected ModConfig() { }
    // The mod this config belongs to (set when Works loads the config).
    public ModInfo Mod { get; internal set; }
    // Bumped whenever values change (load, Accept), so code reading settings per frame can keep its own copy.
    public int Changes { get; private set; }
    // After the values changed (Accept in Options -> Works, works.reload, works.config): for code that copies settings
    // elsewhere. ConfigChange.Config: this config. The hook belongs to the config's mod (it goes when that mod is
    // reloaded).
    public Hook<Action<ConfigChange>> Changed { get { return changed ?? (changed = new Hook<Action<ConfigChange>>("ModConfig.Changed (" + (Mod == null ? GetType().Name : Mod.Id) + ")", Mod == null ? null : Mod.Id, true)); } }
    Hook<Action<ConfigChange>> changed;

    // After the values were read again (Reload: Accept in Options -> Works, works.reload, works.config). Runs before
    // Changed.
    public virtual void OnChanged() { }

    // While the player edits the Options page, before Accept: field (a field of this config) was just changed. Change
    // other settings to match with edit.Set (this mod's, or another's: edit.Set("OtherMod", "Field", value)); a value set
    // here doesn't call OnEdit again. E.g. switching an effect on switches on what it needs:
    //   public override void OnEdit(string field, SettingsEdit edit) { if (field == "Fancy" && edit.On("Fancy")) edit.Set("Shadows", true); }
    public virtual void OnEdit(string field, SettingsEdit edit) { }


    ModSettings settings;
    ModConfig defaults;

    internal IEnumerable<FieldInfo> Fields()
    {
        return GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(f => f.MetadataToken);
    }

    internal void Load(ModInfo mod)
    {
        Mod = mod;
        var unsupported = Fields().FirstOrDefault(f => !Supported(f.FieldType));
        if (unsupported != null)
            throw new NotSupportedException(GetType().Name + "." + unsupported.Name + ": a " + unsupported.FieldType.Name + " field can't be a ModConfig setting (bool, int, float, double, string or an enum; keep other values out of the config's public fields)");
        defaults = (ModConfig)Activator.CreateInstance(GetType());
        settings = ModSettings.For(mod.Id, IniText());
        foreach (var f in Fields()) Read(f);
        Changes++;
    }

    static bool Supported(Type t) { return t == typeof(bool) || t == typeof(int) || t == typeof(float) || t == typeof(double) || t == typeof(string) || t.IsEnum; }

    // The field's value from the settings file; one that doesn't read as the field's type is logged with its key and
    // leaves the field as it is.
    void Read(FieldInfo f)
    {
        string v = settings.Get(f.Name);
        if (v == null) return;
        object parsed = Parse(f, v);
        if (parsed != null) f.SetValue(this, parsed);
        else Log.Warn("mods: " + Mod.Id + ": settings: " + f.Name + "=" + v + " isn't " + (f.FieldType.IsEnum ? "one of " + string.Join(", ", Enum.GetNames(f.FieldType).Select(n => n.ToLowerInvariant()).ToArray())
            : f.FieldType == typeof(bool) ? "1 or 0" : "a number") + " (" + Path.GetFileName(settings.Path) + "): " + Format(f.GetValue(this)) + " is used");
    }

    // The settings file written the first time: a header, then each field's tooltip and default.
    string IniText()
    {
        var b = new StringBuilder();
        b.Append("; ").Append(Mod.Name).Append(" settings (an UnderRailWorks mod). Options -> Works in game changes them.\n");
        foreach (var f in Fields())
        {
            var header = f.GetCustomAttribute<HeaderAttribute>();
            if (header != null) b.Append("\n; ").Append(header.Text).Append('\n');
            var tip = f.GetCustomAttribute<TooltipAttribute>();
            var label = f.GetCustomAttribute<LabelAttribute>();
            if (tip != null) foreach (var line in tip.Text.Split('\n')) b.Append("; ").Append(line).Append('\n');
            else if (label != null) b.Append("; ").Append(label.Text).Append(f.FieldType.IsEnum ? " (" + string.Join(", ", Enum.GetNames(f.FieldType).Select(n => n.ToLowerInvariant()).ToArray()) + ")" : "").Append('\n');
            b.Append(f.Name).Append('=').Append(Format(f.GetValue(this))).Append('\n');
        }
        return b.ToString();
    }

    internal static string Format(object v)
    {
        if (v is bool) return (bool)v ? "1" : "0";
        if (v is Enum) return v.ToString().ToLowerInvariant();
        if (v is float) return ((float)v).ToString("R", CultureInfo.InvariantCulture);
        if (v is double) return ((double)v).ToString("R", CultureInfo.InvariantCulture);
        return Convert.ToString(v, CultureInfo.InvariantCulture);
    }

    // A value as the field holds it, kept inside its [Range] (a hand-edited settings file can say anything).
    static object Parse(FieldInfo f, string v)
    {
        var o = Parse(f.FieldType, v);
        var r = f.GetCustomAttribute<RangeAttribute>();
        if (o == null || r == null) return o;
        if (o is int) return (int)Math.Max(Math.Ceiling(r.Min), Math.Min(Math.Floor(r.Max), (int)o));
        if (o is float) return Math.Max(r.Min, Math.Min(r.Max, (float)o));
        if (o is double) return Math.Max((double)r.Min, Math.Min((double)r.Max, (double)o));
        return o;
    }

    static object Parse(Type t, string v)
    {
        v = v.Trim();
        try
        {
            if (t == typeof(bool)) { var l = v.ToLowerInvariant(); return l == "1" || l == "true" || l == "on" ? true : l == "0" || l == "false" || l == "off" ? (object)false : null; }
            if (t.IsEnum) { var n = Enum.GetNames(t).FirstOrDefault(x => x.Equals(v, StringComparison.OrdinalIgnoreCase)); return n == null ? null : Enum.Parse(t, n); }
            if (t == typeof(int)) { int i; return int.TryParse(v.TrimEnd('%', ' '), NumberStyles.Integer, CultureInfo.InvariantCulture, out i) ? (object)i : null; }
            if (t == typeof(float) || t == typeof(double))
            {
                // "1.5"; also "1,5" as written where a comma is the decimal mark (never a thousands separator here).
                if (v.IndexOf('.') < 0 && v.Count(ch => ch == ',') == 1) v = v.Replace(',', '.');
                double d;
                if (!double.TryParse(v.TrimEnd('%', ' '), NumberStyles.Float, CultureInfo.InvariantCulture, out d) || double.IsNaN(d) || double.IsInfinity(d)) return null;
                return t == typeof(float) ? (object)(float)d : d;
            }
            if (t == typeof(string)) return v;
        }
        catch { }
        return null;
    }

    // The Works tab rows, built on SettingsPage (ModOptions builds the page; SettingsPage writes the settings file on Accept,
    // then Reload).
    internal void Build(SettingsPage page)
    {
        bool any = false;
        foreach (var f in Fields())
        {
            if (f.GetCustomAttribute<HiddenAttribute>() != null) continue;
            var header = f.GetCustomAttribute<HeaderAttribute>();
            if (header != null) page.Subsection(header.Text);
            string label = (f.GetCustomAttribute<LabelAttribute>()?.Text ?? Spaced(f.Name)) + (f.GetCustomAttribute<RestartRequiredAttribute>() != null ? " (after a restart)" : "");
            var range = f.GetCustomAttribute<RangeAttribute>();
            float step = f.GetCustomAttribute<IncrementAttribute>()?.Step ?? 1;
            object d = f.GetValue(defaults);
            if (f.FieldType == typeof(bool)) page.Toggle(f.Name, label, (bool)d);
            else if (f.FieldType.IsEnum)
            {
                var names = Enum.GetNames(f.FieldType);
                var texts = names.Select(n => f.FieldType.GetField(n).GetCustomAttribute<LabelAttribute>()?.Text ?? Spaced(n)).ToArray();
                page.Choice(f.Name, label, texts, names.Select(n => n.ToLowerInvariant()).ToArray(), Format(d));
            }
            else if (f.FieldType == typeof(int))
                page.Slider(f.Name, label, (int)(range?.Min ?? 0), (int)(range?.Max ?? 100), Math.Max(1, (int)step), (int)d);
            else if (f.FieldType == typeof(float) || f.FieldType == typeof(double))
                page.Slider(f.Name, label, (double)(range?.Min ?? 0), (double)(range?.Max ?? 1), f.GetCustomAttribute<IncrementAttribute>() == null ? 0.1 : (double)step, Convert.ToDouble(d));
            else if (f.FieldType == typeof(string))
                page.TextField(f.Name, label, (string)d ?? "", 200);
            else continue;     // ini only
            Rules(page, f);
            var tip = f.GetCustomAttribute<TooltipAttribute>();
            if (tip != null) page.Tooltip(f.Name, tip.Text);
            any = true;
        }
        // The mod's keys: shown here, changed in the Controls tab (one place for every key).
        var keys = Keybinds.OfId(Mod.Id);
        if (keys.Count > 0)
        {
            page.Subsection("Keys (change them in Options -> Controls)");
            foreach (var k in keys) page.Text(k.Label, Keybinds.Name(k.Key));
            any = true;
        }
        if (any)
            page.Button("Default settings", "Reset settings to default", p =>
            {
                p.MarkChanged();     // the mod hears of it on Accept even if every value was a default already
                foreach (var f in Fields())
                    if (f.GetCustomAttribute<HiddenAttribute>() == null) p.Set(f.Name, Format(f.GetValue(defaults)));
            });
    }

    // Reads the values again from the mod's settings (as Accept or WorksMod.Settings.Set left them; works.reload
    // re-reads the file first), then calls OnChanged and Changed. A value that doesn't parse leaves its field as it
    // was (logged with its key).
    public void Reload()
    {
        foreach (var f in Fields()) Read(f);
        Changes++;
        try { ModScope.As(Mod.Id, null, OnChanged); } catch (Exception ex) { ModErrors.Report(Mod.Id, "OnChanged", ex); }
        var c = changed;
        if (c != null && c.Any) { var e = new ConfigChange { Config = this }; c.Run(h => h(e)); }
    }

    // A row's EnabledIf / ShowIf / ...Mod attributes, as live conditions on the page.
    void Rules(SettingsPage page, FieldInfo f)
    {
        var enabled = new List<Func<bool>>(); var shown = new List<Func<bool>>();
        string mine = Mod.Id;
        Func<string, string, Func<bool>> setting = (target, want) =>
        {
            int colon = target.IndexOf(':');
            string mod = colon > 0 ? target.Substring(0, colon) : mine, key = colon > 0 ? target.Substring(colon + 1) : target;
            return () => ModOptions.Matches(ModOptions.Value(mod, key), want);
        };
        foreach (var a in f.GetCustomAttributes<EnabledIfAttribute>()) enabled.Add(setting(a.Setting, a.Value));
        foreach (var a in f.GetCustomAttributes<ShowIfAttribute>()) shown.Add(setting(a.Setting, a.Value));
        foreach (var a in f.GetCustomAttributes<EnabledIfModAttribute>()) { var id = a.Mod; enabled.Add(() => ModLoader.IsLoaded(id)); }
        foreach (var a in f.GetCustomAttributes<ShowIfModAttribute>()) { var id = a.Mod; shown.Add(() => ModLoader.IsLoaded(id)); }
        if (enabled.Count == 0 && shown.Count == 0) return;
        page.When(f.Name, enabled.Count == 0 ? null : (Func<bool>)(() => enabled.All(x => x())), shown.Count == 0 ? null : (Func<bool>)(() => shown.All(x => x())));
    }

    static string Spaced(string name)
    {
        var b = new StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1])) b.Append(' ');
            b.Append(i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1]) ? char.ToLowerInvariant(name[i]) : name[i]);
        }
        return b.ToString();
    }

    // --- The loader's side ---------------------------------------------------------------------------------------

    static readonly Dictionary<Type, ModConfig> Loaded = new Dictionary<Type, ModConfig>();
    internal static IEnumerable<ModConfig> All { get { return Loaded.Values.ToList(); } }

    // works.config: a loaded mod's setting by name, read or set (written to its settings file, then Reload as Accept does).
    internal static string Console(string modId, string key, string value)
    {
        var c = Loaded.Values.FirstOrDefault(x => x.Mod != null && x.Mod.Id.Equals(modId, StringComparison.OrdinalIgnoreCase));
        if (c == null) return modId + " has no settings class loaded";
        var f = c.Fields().FirstOrDefault(x => x.Name.Equals(key ?? "", StringComparison.OrdinalIgnoreCase));
        if (f == null) return c.Mod.Id + ": " + string.Join(", ", c.Fields().Select(x => x.Name + "=" + Format(x.GetValue(c))).ToArray());
        if (value != null)
        {
            if (Parse(f.FieldType, value) == null) return c.Mod.Id + "." + f.Name + ": \"" + value + "\" isn't a " + f.FieldType.Name;
            c.settings.Set(f.Name, value);
            c.Reload();
        }
        return c.Mod.Id + "." + f.Name + " = " + Format(f.GetValue(c));
    }

    internal static T Get<T>(ModInfo mod) where T : ModConfig
    {
        ModConfig c;
        if (!Loaded.TryGetValue(typeof(T), out c))
        {
            c = (ModConfig)Activator.CreateInstance(typeof(T));
            c.Load(mod);
            Loaded[typeof(T)] = c;
        }
        return (T)c;
    }

    // Reloading: the old code's config classes go (the new ones read the settings file again).
    internal static void Forget(IEnumerable<Assembly> old)
    {
        var set = new HashSet<Assembly>(old);
        foreach (var t in Loaded.Keys.Where(t => set.Contains(t.Assembly)).ToList()) Loaded.Remove(t);
    }

    // After a mod's Load: its config classes (loaded if the mod didn't ask for them yet), and their Mods tab rows.
    internal static void Register(ModInfo mod, Assembly assembly)
    {
        var configs = new List<ModConfig>();
        foreach (var t in assembly.GetExportedTypes().Where(t => typeof(ModConfig).IsAssignableFrom(t) && !t.IsAbstract))
        {
            ModConfig c;
            if (!Loaded.TryGetValue(t, out c)) { c = (ModConfig)Activator.CreateInstance(t); c.Load(mod); Loaded[t] = c; }
            configs.Add(c);
        }
        if (configs.Count == 0) return;
        ModOptions.Register(mod.Id, page => { foreach (var c in configs) c.Build(page); }, () => { foreach (var c in configs) c.Reload(); },
            (field, edit) => { foreach (var c in configs) if (c.Fields().Any(x => x.Name == field)) c.OnEdit(field, edit); }, true);
        Log.Write("mods: " + mod.Id + ": settings from " + string.Join(", ", configs.Select(c => c.GetType().Name).ToArray()));
    }
}
}
