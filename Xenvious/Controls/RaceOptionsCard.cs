using System.Collections.Generic;
using System.Linq;

namespace Xenvious
{
    /// <summary>
    /// Race page: job-wide race fields that had an offset but no editor (start grid, start heading,
    /// Deluxo start, boost, timed explosion). From the JSON key docs (race.* entries). One entry,
    /// so every field is read at its own global.
    /// </summary>
    public class RaceOptionsCard : TableOptionsCard
    {
        protected override long Next => 1;
        protected override long CountGlobal => 0;
        protected override bool HasEntry(int i) => i == 0 && GTA.Offsets.Editor.Race.Checkpoints.gridty != 0;

        protected override IEnumerable<Entry> Table() => new[]
        {
            G("ro_g_grid", "Start grid", OptionIcons.Grid),
            C(() => GTA.Offsets.Editor.Race.Checkpoints.gridty, "ro_gridty", "Grid size", (0, "ro_grid0", "Small"), (1, "ro_grid1", "Medium"), (2, "ro_grid2", "Large")),
            F(() => GTA.Offsets.Editor.Race.Checkpoints.head, "ro_head", "Start heading"),
            F(() => GTA.Offsets.Editor.Race.Checkpoints.gw, "ro_gw", "Grid half width (m)"),
            F(() => GTA.Offsets.Editor.Race.Checkpoints.gl, "ro_gl", "Grid length (m)", 0, "ro_gl_help", "Not used for placing; the grid size sets the minimum spacing."),
            CD(() => GTA.Offsets.Editor.Race.Checkpoints.sgdo, "ro_sgdo", "Deluxo at the start (Deluxo only)", 0,
                () => new[] { 0, 1, 2 }.Select(v => (v, RuleOptions.GameText("FMMC_MENU_STDO" + v, new[] { "Drive", "Hover", "Flight" }[v])))),

            G("ro_g_boost", "Boost", OptionIcons.Boost),
            B(() => GTA.Offsets.Editor.menubs7, 23, "ro_boost", "Boost unlock"),
            When(I(() => GTA.Offsets.Editor.Race.Checkpoints.bstol, "ro_bstol", "From lap"), Boost),
            When(I(() => GTA.Offsets.Editor.Race.Checkpoints.bsted, "ro_bsted", "Delay (s)"), Boost),

            G("ro_g_bomb", "Timed explosion", OptionIcons.Timer),
            B(() => GTA.Offsets.Editor.menubs20, 3, "ro_bomb", "Timed explosion mode"),
            When(I(() => GTA.Offsets.Editor.Race.Checkpoints.retl, "ro_retl", "Start time (s)", 0, "ro_retl_help", "0-181 seconds."), Bomb),
            When(I(() => GTA.Offsets.Editor.Race.Checkpoints.cemx, "ro_cemx", "Max. seconds per checkpoint"), Bomb),
            When(I(() => GTA.Offsets.Editor.Race.Checkpoints.cemn, "ro_cemn", "Min. seconds per checkpoint", 0, "ro_cemn_help", "Not above the maximum."), Bomb),

            G("ro_g_classes", "Vehicle classes", OptionIcons.Vehicle),
            B(() => GTA.Offsets.Editor.Race.Checkpoints.clbs, 31, "ro_clbs31", "Allow all and future vehicles"),
        };

        // Job-wide fields: entry 0 is the global itself.
        private bool Boost(int i) => GTA.Offsets.Editor.menubs7 != 0 && Bit(GTA.Offsets.Editor.menubs7, 0, 23);
        private bool Bomb(int i) => GTA.Offsets.Editor.menubs20 != 0 && Bit(GTA.Offsets.Editor.menubs20, 0, 3);
    }
}
