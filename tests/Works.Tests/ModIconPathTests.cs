// ModIconPath (src/Runtime/ModIconPath.cs): which file is a mod's logo on the Mods screen (mod.json "icon", else
// icon.png), never one outside the mod's folder, and which files are refused before decoding (not a PNG, too large).
using System;
using System.IO;
using UnderRailWorks.Internal;
using Xunit;

public class ModIconPathTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "works-modicon-" + Guid.NewGuid().ToString("N"));
    string Mod { get { return Path.Combine(dir, "Mods", "MyMod"); } }

    public ModIconPathTests() { Directory.CreateDirectory(Path.Combine(Mod, "art")); }
    public void Dispose() { try { Directory.Delete(dir, true); } catch { } }

    // A PNG header (signature + IHDR) of that size, then filler: enough for Check, not a picture to decode.
    static byte[] Png(int w, int h)
    {
        var b = new byte[64];
        new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' }.CopyTo(b, 0);
        b[16] = (byte)(w >> 24); b[17] = (byte)(w >> 16); b[18] = (byte)(w >> 8); b[19] = (byte)w;
        b[20] = (byte)(h >> 24); b[21] = (byte)(h >> 16); b[22] = (byte)(h >> 8); b[23] = (byte)h;
        return b;
    }

    [Fact]
    public void NoneWithoutAFile()
    {
        string problem;
        Assert.Null(ModIconPath.Resolve(Mod, null, out problem));
        Assert.Null(problem);
    }

    [Fact]
    public void IconPngByConvention()
    {
        File.WriteAllBytes(Path.Combine(Mod, "icon.png"), Png(256, 256));
        string problem;
        Assert.Equal(Path.Combine(Mod, "icon.png"), ModIconPath.Resolve(Mod, null, out problem));
        Assert.Null(problem);
    }

    [Fact]
    public void KeyWinsWithEitherSlash()
    {
        File.WriteAllBytes(Path.Combine(Mod, "icon.png"), Png(256, 256));
        File.WriteAllBytes(Path.Combine(Mod, "art", "logo.png"), Png(64, 64));
        string problem;
        var want = Path.GetFullPath(Path.Combine(Mod, "art", "logo.png"));
        Assert.Equal(want, ModIconPath.Resolve(Mod, "art/logo.png", out problem));
        Assert.Equal(want, ModIconPath.Resolve(Mod, "art\\logo.png", out problem));
        Assert.Null(problem);
    }

    [Fact]
    public void MissingKeyFallsBackToIconPng()
    {
        File.WriteAllBytes(Path.Combine(Mod, "icon.png"), Png(256, 256));
        string problem;
        Assert.Equal(Path.Combine(Mod, "icon.png"), ModIconPath.Resolve(Mod, "art/none.png", out problem));
        Assert.Contains("no such file", problem);
    }

    [Fact]
    public void NeverOutsideTheFolder()
    {
        File.WriteAllBytes(Path.Combine(dir, "Mods", "other.png"), Png(256, 256));
        string problem;
        Assert.Null(ModIconPath.Resolve(Mod, "../other.png", out problem));
        Assert.Contains("outside the mod's folder", problem);
        Assert.Null(ModIconPath.Resolve(Mod, Path.Combine(dir, "Mods", "other.png"), out problem));
        Assert.Contains("isn't a path inside", problem);
        Assert.Null(ModIconPath.Resolve(Mod, "C:\\icon.png", out problem));
        Assert.NotNull(problem);
    }

    [Fact]
    public void SwitchedOffInAModManager()
    {
        File.WriteAllBytes(Path.Combine(Mod, "icon.png.old"), Png(256, 256));     // r2modman renames a disabled mod's files
        string problem;
        Assert.Equal(Path.Combine(Mod, "icon.png.old"), ModIconPath.Resolve(Mod, null, out problem));
    }

    [Fact]
    public void CheckRefusesWhatIsNoLogo()
    {
        int w, h;
        var good = Path.Combine(Mod, "good.png"); File.WriteAllBytes(good, Png(256, 256));
        Assert.Null(ModIconPath.Check(good, out w, out h));
        Assert.Equal(256, w); Assert.Equal(256, h);
        var text = Path.Combine(Mod, "text.png"); File.WriteAllText(text, "this is not a picture, only text in a file named .png");
        Assert.Equal("not a PNG picture", ModIconPath.Check(text, out w, out h));
        var empty = Path.Combine(Mod, "empty.png"); File.WriteAllBytes(empty, new byte[0]);
        Assert.Equal("the file is empty", ModIconPath.Check(empty, out w, out h));
        var huge = Path.Combine(Mod, "huge.png"); File.WriteAllBytes(huge, Png(8000, 8000));
        Assert.Contains("at most 2048", ModIconPath.Check(huge, out w, out h));
        var heavy = Path.Combine(Mod, "heavy.png"); var bytes = new byte[ModIconPath.MaxBytes + 1]; Png(256, 256).CopyTo(bytes, 0); File.WriteAllBytes(heavy, bytes);
        Assert.Contains("KB", ModIconPath.Check(heavy, out w, out h));
    }
}
