using System.Collections.Generic;

namespace Xenvious
{
    /// <summary>
    /// Race page: job-wide race fields that had an offset but no editor (start grid, start heading,
    /// Deluxo start, boost, timed explosion). From the JSON key docs (race.* entries). One entry,
    /// so every field is read at its own global.
    /// </summary>
    public class RaceOptionsCard : TableOptionsCard
    {
        public RaceOptionsCard() : base("ro_card", "More race options") { }

        protected override long Next => 1;
        protected override long CountGlobal => 0;
        protected override bool HasEntry(int i) => i == 0 && GTA.Offsets.Editor.Race.Checkpoints.gridty != 0;

        protected override IEnumerable<Entry> Table() => new[]
        {
            G("ro_g_grid", "Start"),
            I(() => GTA.Offsets.Editor.Race.Checkpoints.gridty, "ro_gridty", "Start grid (0 small, 1 medium, 2 large)"),
            F(() => GTA.Offsets.Editor.Race.Checkpoints.gw, "ro_gw", "Grid half width (m)"),
            F(() => GTA.Offsets.Editor.Race.Checkpoints.gl, "ro_gl", "Grid length (m, not used for placing)"),
            F(() => GTA.Offsets.Editor.Race.Checkpoints.head, "ro_head", "Start heading"),
            I(() => GTA.Offsets.Editor.Race.Checkpoints.sgdo, "ro_sgdo", "Deluxo at the start (0 drive, 1 hover, 2 fly)"),
            F(() => GTA.Offsets.Editor.Race.Checkpoints.rdis, "ro_rdis", "Race distance (m, the creator recalculates it)"),

            G("ro_g_boost", "Boost"),
            B(() => GTA.Offsets.Editor.menubs7, 23, "ro_boost", "Boost unlock"),
            I(() => GTA.Offsets.Editor.Race.Checkpoints.bstol, "ro_bstol", "From lap"),
            I(() => GTA.Offsets.Editor.Race.Checkpoints.bsted, "ro_bsted", "Delay (s)"),

            G("ro_g_bomb", "Timed explosion"),
            B(() => GTA.Offsets.Editor.menubs20, 3, "ro_bomb", "Timed explosion mode"),
            I(() => GTA.Offsets.Editor.Race.Checkpoints.retl, "ro_retl", "Start time (s, 0-181)"),
            I(() => GTA.Offsets.Editor.Race.Checkpoints.cemx, "ro_cemx", "Max. seconds per checkpoint"),
            I(() => GTA.Offsets.Editor.Race.Checkpoints.cemn, "ro_cemn", "Min. seconds per checkpoint (not above the max.)"),

            G("ro_g_classes", "Vehicle classes"),
            B(() => GTA.Offsets.Editor.Race.Checkpoints.clbs, 31, "ro_clbs31", "Allow all and future vehicles"),
        };
    }
}
