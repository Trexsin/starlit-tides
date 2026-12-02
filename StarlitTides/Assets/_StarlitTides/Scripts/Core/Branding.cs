// Branding: who makes Starlit Tides, in one place.
// Used by the UI builder (menu footer, Game Over, HUD watermark) and
// by the game builder (company name, copyright in the macOS app's Info.plist).
//
// Starlit Tides™ is an unregistered trademark of Trexsin, so it uses ™ (not ®).

namespace StarlitTides
{
    public static class Branding
    {
        public const string Company = "Trexsin";
        public const string Product = "Starlit Tides";
        public const string Year = "2026";

        /// <summary>The small mark in the corner of the HUD.</summary>
        public const string Watermark = "TREXSIN";

        /// <summary>"Starlit Tides™ © 2026 Trexsin. All rights reserved."</summary>
        public const string CopyrightLine = Product + "™ © " + Year + " " + Company + ". All rights reserved.";
    }
}
