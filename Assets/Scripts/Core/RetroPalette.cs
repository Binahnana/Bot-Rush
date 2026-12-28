using UnityEngine;

namespace Phosphor94
{
    /// <summary>
    /// Strict P1/P39 phosphor green, warm beige CRT plastic, amber accent, and crimson hazard palette.
    /// No cyan or teal tones anywhere.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class RetroPalette
    {
        public static readonly Color DeskVoid = Hex("#141210");
        public static readonly Color BezelLight = Hex("#DED7C5");
        public static readonly Color BezelMid = Hex("#C5BDA9");
        public static readonly Color BezelDark = Hex("#8C8370");
        public static readonly Color BezelRecess = Hex("#24211B");

        public static readonly Color ScreenBg = Hex("#030803");
        public static readonly Color BgCodeDim = Hex("#0D280D");
        public static readonly Color BgCodeMid = Hex("#174B17");
        public static readonly Color BgAmberDim = Hex("#2B1C08");
        public static readonly Color BgAmberMid = Hex("#52350E");
        public static readonly Color BgCrimsonDim = Hex("#2A0C0C");
        public static readonly Color BgCrimsonMid = Hex("#4E1515");

        public static readonly Color PhosphorDark = Hex("#1A5C1A");
        public static readonly Color PhosphorMain = Hex("#33FF33");
        public static readonly Color PhosphorBright = Hex("#B8FFA8");

        public static readonly Color AmberAccent = Hex("#FFB833");
        public static readonly Color AmberBright = Hex("#FFE494");

        public static readonly Color CrimsonHazard = Hex("#FF3838");
        public static readonly Color CrimsonDark = Hex("#5C0F0F");

        // Derived helper colors kept strictly within the palette family
        public static readonly Color HudBackdrop = new Color(0.016f, 0.043f, 0.016f, 0.86f);
        public static readonly Color PanelBackdrop = new Color(0.020f, 0.055f, 0.020f, 0.94f);
        public static readonly Color BezelShadow = new Color(0.03f, 0.025f, 0.02f, 0.90f);
        public static readonly Color NotePaper = Hex("#EDE2C4");
        public static readonly Color NoteInk = Hex("#2A261E");
        public static readonly Color PlayerSpent = Hex("#C7A33A");

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        private static Color Hex(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return PhosphorMain;
        }
    }
}
