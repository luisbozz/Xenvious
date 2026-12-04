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
        protected override long Next => 1;
        protected override long CountGlobal => 0;
        protected override bool HasEntry(int i) => i == 0 && GTA.Offsets.Editor.cposr != 0;

        private static long Tv => GTA.Offsets.Editor.teamvbs;
        private static long Rl => GTA.Offsets.Editor.rlopt;

        protected override IEnumerable<long> Watched() => new[] { GTA.Offsets.Editor.intop2, GTA.Offsets.Editor.menubs10, GTA.Offsets.Editor.menubs12 };

        private bool Cops(int i) => MenuIs(() => GTA.Offsets.Editor.menubs12, 11, false);
        // The arena options count when the job loads the arena (intop2 bit 12, also the arena mode).
        private bool Arena(int i) => GTA.Offsets.Editor.intop2 != 0 && Bit(GTA.Offsets.Editor.intop2, 0, 12);

        protected override IEnumerable<Entry> Table() => new[]
        {
            G("jo_g_cops", "Police perception", OptionIcons.Police),
            Needs(() => GTA.Offsets.Editor.menubs12, 12, 11, false, "jo_cpo_off", "The job option \"{0}\" is on, so the police use the game's own perception."),
            When(I(() => GTA.Offsets.Editor.cposr, "jo_cposr", "Sight range (m)", 60), Cops),
            When(I(() => GTA.Offsets.Editor.cpopr, "jo_cpopr", "Peripheral range (m)", 5), Cops),
            When(I(() => GTA.Offsets.Editor.cpohr, "jo_cpohr", "Hearing range (m)", 60), Cops),
            When(I(() => GTA.Offsets.Editor.cporv, "jo_cporv", "Rear view range (m)", -1, "jo_cporv_help", "-1 = no rear view."), Cops),

            G("jo_g_teamveh", "Team respawn vehicle", OptionIcons.Vehicle),
            B(() => Tv, 0, "jo_tv_0", "No space rockets"),
            B(() => Tv, 1, "jo_tv_1", "Strong"),
            B(() => Tv, 2, "jo_tv_2", "No homing missiles"),
            B(() => Tv, 3, "jo_tv_3", "Locked for everyone but its player"),
            V3(B(() => Tv, 4, "jo_tv_4", "Cannot break")),

            G("jo_g_respawn", "Respawn", OptionIcons.Spawn),
            B(() => Rl, 22, "jo_rl_22", "Weapons on respawn"),
            Teams(() => Rl, new[] { 2, 3, 4, 5 }, "jo_rl_lock", "Respawn vehicle locked for other teams"),
            Teams(() => Rl, new[] { 23, 24, 25, 26 }, "jo_rl_wreck", "Respawn from a wrecked vehicle"),
            Teams(() => Rl, new[] { 11, 12, 13, 14 }, "jo_rl_flash", "Player blips flash"),

            G("jo_g_casino", "Casino penthouse", OptionIcons.Casino),
            Note("jo_cas_off", "Only with the casino penthouse interior, which this job does not load.", i => !Penthouse(i)),
            Jump("jo_cas_jump", "Mission › Interiors: casino", () => MainWindow.Instance?.OpenInteriors("io_g_casino")),
            When(C(() => GTA.Offsets.Editor.casCol, "jo_casCol", "Colour", (1, null, "1"), (2, null, "2"), (3, null, "3")), Penthouse),
            When(C(() => GTA.Offsets.Editor.casPat, "jo_casPat", "Wall pattern",
                (0, null, "1"), (1, null, "2"), (2, null, "3"), (3, null, "4"), (4, null, "5"), (5, null, "6"), (6, null, "7"), (7, null, "8"), (8, null, "9")), Penthouse),
            When(C(() => GTA.Offsets.Editor.casArc, "jo_casArc", "Arcade", (0, "jo_off", "Off"), (1, "jo_retro", "Retro"), (2, "jo_modern", "Modern")), Penthouse),

            G("jo_g_arena", "Arena", OptionIcons.Arena),
            Note("jo_arn_off", "Only with the Arena interior, which this job does not load.", i => !Arena(i)),
            When(C(() => GTA.Offsets.Editor.arnTh, "jo_arnTh", "Theme", (0, null, "-"), (1, null, "Dystopian"), (2, null, "Sci-Fi"), (3, null, "Wasteland")), Arena),
            When(C(() => GTA.Offsets.Editor.arnLi, "jo_arnLi", "Lighting", (0, null, "-"), (1, null, "Atlantis"), (2, null, "Evening"), (3, null, "Hell"), (4, null, "Midday"),
                (5, null, "Morning"), (6, null, "Night"), (7, null, "Saccharine"), (8, null, "Sandstorm"), (9, null, "Storm"), (10, null, "Toxic")), Arena),
            When(F(() => GTA.Offsets.Editor.turammo, "jo_turammo", "Turret MG ammo (s)", 0, "jo_turammo_help", "0 = unlimited."), Arena),

            G("jo_g_more", "More", OptionIcons.More),
            Needs(() => GTA.Offsets.Editor.menubs10, 10, 0, true, "jo_itsms_off", "Target score multiplier: only with the job option \"{0}\"."),
            When(I(() => GTA.Offsets.Editor.itsms, "jo_itsms", "Target score multiplier", 0, "jo_itsms_help", "With rule-based score scaling."), i => MenuIs(() => GTA.Offsets.Editor.menubs10, 0, true)),
            Needs(() => GTA.Offsets.Editor.menubs12, 12, 8, true, "jo_trrt_off", "Tiny Racers reset timer: only with the job option \"{0}\"."),
            When(I(() => GTA.Offsets.Editor.trrt, "jo_trrt", "Tiny Racers reset timer (s)"), i => MenuIs(() => GTA.Offsets.Editor.menubs12, 8, true)),
            I(() => GTA.Offsets.Editor.iplyli, "jo_iplyli", "Deathmatch player lives", 0, "jo_iplyli_help", "0 = off, 1-21."),
        };

        // The penthouse options only count when the job loads the penthouse (intop2 bit 18).
        private bool Penthouse(int i) => GTA.Offsets.Editor.intop2 != 0 && Bit(GTA.Offsets.Editor.intop2, 0, 18);
    }
}
