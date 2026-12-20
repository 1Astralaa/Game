using Microsoft.Xna.Framework;

namespace DeepContract.Game.World
{
    /// <summary>
    /// The game's limited colour palette. Colours here are "lit at the surface";
    /// the shader darkens and tints them with depth.
    /// </summary>
    public static class Palette
    {
        // Seabed ground and rock per zone.
        public static Color Ground(Zone z) => z switch
        {
            Zone.Reef => new Color(204, 186, 132),
            Zone.Kelp => new Color(140, 130, 92),
            Zone.Wreck => new Color(110, 112, 104),
            Zone.Cliff => new Color(84, 80, 88),
            _ => new Color(62, 56, 74),
        };

        public static Color Rock(Zone z) => z switch
        {
            Zone.Reef => new Color(158, 138, 116),
            Zone.Kelp => new Color(104, 100, 82),
            Zone.Wreck => new Color(84, 86, 86),
            Zone.Cliff => new Color(72, 68, 78),
            _ => new Color(48, 44, 60),
        };

        public static readonly Color[] Coral =
        {
            new Color(236, 112, 142), // pink
            new Color(244, 146, 62),  // orange
            new Color(156, 86, 196),  // purple
            new Color(236, 214, 84),  // yellow
            new Color(232, 84, 72),   // red
        };

        public static readonly Color[] Sponge =
        {
            new Color(242, 160, 60),
            new Color(232, 206, 70),
            new Color(70, 100, 206),
            new Color(196, 70, 120),
        };

        public static readonly Color KelpStalk = new Color(104, 96, 40);
        public static readonly Color KelpLeaf = new Color(126, 134, 48);
        public static readonly Color KelpLeafDark = new Color(96, 104, 36);
        public static readonly Color Seagrass = new Color(78, 134, 66);
        public static readonly Color Rust = new Color(126, 72, 44);
        public static readonly Color RustDark = new Color(86, 60, 46);
        public static readonly Color OldPaint = new Color(96, 110, 104);
        public static readonly Color VentMouth = new Color(20, 18, 16);
        public static readonly Color TubeWorm = new Color(222, 218, 204);
        public static readonly Color TubeWormTip = new Color(214, 44, 52);

        // Nereid Biogenics: weathered white modules with a teal band, navy trim.
        public static readonly Color NereidWhite = new Color(188, 196, 198);
        public static readonly Color NereidTeal = new Color(26, 150, 158);
        public static readonly Color NereidNavy = new Color(20, 34, 50);
        public static readonly Color Concrete = new Color(104, 110, 112);
        public static readonly Color LabGlass = new Color(28, 52, 62);
        public static readonly Color TankGlow = new Color(70, 230, 190);
        public static readonly Color TankMurk = new Color(36, 70, 60);
        public static readonly Color ScreenGlow = new Color(90, 210, 255);
        public static readonly Color LampGlow = new Color(255, 232, 186);
        public static readonly Color BeaconRed = new Color(255, 64, 44);
        public static readonly Color Biohazard = new Color(236, 168, 40);

        // Boat and Company branding.
        public static readonly Color CompanyYellow = new Color(36, 166, 170); // Nereid teal on the survey vessel
        public static readonly Color HullWhite = new Color(222, 222, 212);
        public static readonly Color HullRed = new Color(150, 52, 40);
        public static readonly Color Deck = new Color(150, 126, 96);
        public static readonly Color DarkMetal = new Color(58, 62, 68);
        public static readonly Color Glass = new Color(40, 62, 84);
        public static readonly Color ScreenGreen = new Color(60, 170, 110);
        public static readonly Color Rope = new Color(230, 190, 60);
        public static readonly Color HullNavy = new Color(40, 54, 72);
        public static readonly Color BootTop = new Color(26, 26, 30);
        public static readonly Color SafetyOrange = new Color(228, 98, 38);
        public static readonly Color Grating = new Color(78, 82, 86);
        public static readonly Color Lamp = new Color(255, 236, 170);
    }
}
