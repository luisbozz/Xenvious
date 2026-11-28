using System.Collections.Generic;

namespace Xenvious
{
    /// <summary>
    /// Mission General page: job-wide fields that had an offset but no editor (cop perception,
    /// team respawn vehicle, respawn options, casino penthouse, arena, small timers). One entry.
    /// From the JSON key docs (gen.cpo*, gen.teamvbs, gen.rlopt, gen.cas*, gen.arn*, ...).
    /// </summary>
    public class JobOptionsCard : TableOptionsCard
    {
        public JobOptionsCard() : base("jo_card", "More job options") { }

        protected override long Next => 1;
        protected override long CountGlobal => 0;
        protected override bool HasEntry(int i) => i == 0 && GTA.Offsets.Editor.cposr != 0;

        private static long Tv => GTA.Offsets.Editor.teamvbs;
        private static long Rl => GTA.Offsets.Editor.rlopt;

        protected override IEnumerable<Entry> Table() => new[]
        {
            G("jo_g_cops", "Police perception"),
            I(() => GTA.Offsets.Editor.cposr, "jo_cposr", "Sight range (m)"),
            I(() => GTA.Offsets.Editor.cpopr, "jo_cpopr", "Peripheral range (m)"),
            I(() => GTA.Offsets.Editor.cpohr, "jo_cpohr", "Hearing range (m)"),
            I(() => GTA.Offsets.Editor.cporv, "jo_cporv", "Rear view range (m, -1 = off)"),

            G("jo_g_teamveh", "Team respawn vehicle"),
            B(() => Tv, 0, "jo_tv_0", "No space rockets"),
            B(() => Tv, 1, "jo_tv_1", "Strong"),
            B(() => Tv, 2, "jo_tv_2", "No homing missiles"),
            B(() => Tv, 3, "jo_tv_3", "Locked for everyone but its player"),
            V3(B(() => Tv, 4, "jo_tv_4", "Cannot break")),

            G("jo_g_respawn", "Respawn"),
            B(() => Rl, 22, "jo_rl_22", "Weapons on respawn"),
            B(() => Rl, 2, "jo_rl_2", "Team 1's respawn vehicle locked for other teams"),
            B(() => Rl, 3, "jo_rl_3", "Team 2's respawn vehicle locked for other teams"),
            B(() => Rl, 4, "jo_rl_4", "Team 3's respawn vehicle locked for other teams"),
            B(() => Rl, 5, "jo_rl_5", "Team 4's respawn vehicle locked for other teams"),
            B(() => Rl, 23, "jo_rl_23", "Team 1 respawns from a wrecked vehicle"),
            B(() => Rl, 24, "jo_rl_24", "Team 2 respawns from a wrecked vehicle"),
            B(() => Rl, 25, "jo_rl_25", "Team 3 respawns from a wrecked vehicle"),
            B(() => Rl, 26, "jo_rl_26", "Team 4 respawns from a wrecked vehicle"),
            B(() => Rl, 11, "jo_rl_11", "Team 1's player blips flash"),
            B(() => Rl, 12, "jo_rl_12", "Team 2's player blips flash"),
            B(() => Rl, 13, "jo_rl_13", "Team 3's player blips flash"),
            B(() => Rl, 14, "jo_rl_14", "Team 4's player blips flash"),

            G("jo_g_casino", "Casino penthouse (with the penthouse interior)"),
            I(() => GTA.Offsets.Editor.casCol, "jo_casCol", "Colour (1-3)"),
            C(() => GTA.Offsets.Editor.casPat, "jo_casPat", "Wall pattern",
                (0, null, "1"), (1, null, "2"), (2, null, "3"), (3, null, "4"), (4, null, "5"), (5, null, "6"), (6, null, "7"), (7, null, "8"), (8, null, "9")),
            C(() => GTA.Offsets.Editor.casArc, "jo_casArc", "Arcade", (0, "jo_off", "Off"), (1, "jo_retro", "Retro"), (2, "jo_modern", "Modern")),

            G("jo_g_arena", "Arena"),
            C(() => GTA.Offsets.Editor.arnTh, "jo_arnTh", "Theme", (0, null, "-"), (1, null, "Dystopian"), (2, null, "Sci-Fi"), (3, null, "Wasteland")),
            C(() => GTA.Offsets.Editor.arnLi, "jo_arnLi", "Lighting", (0, null, "-"), (1, null, "Atlantis"), (2, null, "Evening"), (3, null, "Hell"), (4, null, "Midday"),
                (5, null, "Morning"), (6, null, "Night"), (7, null, "Saccharine"), (8, null, "Sandstorm"), (9, null, "Storm"), (10, null, "Toxic")),
            F(() => GTA.Offsets.Editor.turammo, "jo_turammo", "Arena turret MG ammo (s, 0 = unlimited)"),

            G("jo_g_more", "More"),
            I(() => GTA.Offsets.Editor.itsms, "jo_itsms", "Target score multiplier (with rule-based score scaling)"),
            I(() => GTA.Offsets.Editor.trrt, "jo_trrt", "Tiny Racers reset timer (s)"),
            I(() => GTA.Offsets.Editor.iplyli, "jo_iplyli", "Deathmatch player lives (0 = off, 1-21)"),
        };
    }
}
