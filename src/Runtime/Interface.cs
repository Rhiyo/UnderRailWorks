// UnderRailWorks: the interface's scale and mapping, and Works' own settings, for mods.
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // The interface's scale and mapping: interface units to screen pixels, and whether a save screenshot is being
    // drawn.
    public static class Interface
    {
        // Screen pixels per interface unit (Works' interface scale; 1 without it). Not Ui.Scale: that is the game's size tier
        // (Small 1, Large 1.5, Huge 1.75), which the layout already includes.
        public static float PixelsPerUnit { get { return UiScaleFix.Scale; } }
        // An area in interface units (where UI elements and the world's layers are laid out) in screen pixels (Works'
        // scale and insets applied; unchanged without them).
        public static Rectangle ToPixels(Rectangle r) { return UiScaleFix.ToPixels(r); }
        // The game is drawing a save's screenshot right now (into a picture, not the screen): g's render target is the
        // screenshot's.
        public static bool CapturingSaveScreenshot(Microsoft.Xna.Framework.Graphics.GraphicsDevice g) { return SaveScreenshot.Capturing(g); }
    }

    // Works' own settings (UnderRailWorks.ini), read by key.
    public static class WorksSettings
    {
        // A value from UnderRailWorks.ini (config\UnderRailWorks.ini in Works' folder) by key; null if unset.
        public static string Get(string key) { return FixSettings.Raw(key); }
    }
}
