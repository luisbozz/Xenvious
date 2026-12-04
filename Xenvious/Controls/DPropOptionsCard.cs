using System.Linq;

namespace Xenvious
{
    /// <summary>
    /// Dynamic Props page: the dynamic prop's further options (clean-up bits, kamikaze team,
    /// health, LOD, race laps, respawn on rule change, blip). Values and controllers are from
    /// the JSON key docs (dprop.* entries).
    /// </summary>
    public class DPropOptionsCard : EntityOptionsCard
    {
        protected override long Next => GTA.Offsets.Editor.DProps.NEXT;
        protected override long CountGlobal => GTA.Offsets.Editor.DProps.number;

        private static long Bits => GTA.Offsets.Editor.DProps.prpbs;

        protected override string State(int i)
        {
            long[] ints =
            {
                Bits, GTA.Offsets.Editor.DProps.prpkt, GTA.Offsets.Editor.DProps.dpsl, GTA.Offsets.Editor.DProps.dpcl, GTA.Offsets.Editor.DProps.dyipho,
                GTA.Offsets.Editor.DProps.prcra, GTA.Offsets.Editor.DProps.dprorc, GTA.Offsets.Editor.DProps.dynblov, GTA.Offsets.Editor.DProps.dynblcl,
                GTA.Offsets.Editor.DProps.dynblpr,
            };
            long[] floats = { GTA.Offsets.Editor.DProps.dpLODd, GTA.Offsets.Editor.DProps.dynblrn, GTA.Offsets.Editor.DProps.dynblhd, GTA.Offsets.Editor.DProps.dynblsc };
            return string.Join("|", ints.Select(f => GetInt(f, i))) + "|" + string.Join("|", floats.Select(f => GetFloat(f, i)));
        }

        protected override void Declare()
        {
            Ensure("po_g_appear", "Appears", OptionIcons.Spawn);
            Ensure("po_g_cleanup", "Disappears", OptionIcons.Forbidden);
            Ensure("po_g_lookx", "More look options", OptionIcons.Palette);
            Ensure("dpo_g_damage", "Damage", OptionIcons.Damage);
            Ensure("dpo_g_race", "Race laps", OptionIcons.Finish);
            Ensure("dpo_g_blip", "Map icon", OptionIcons.Blip);
        }

        protected override void Build(int i)
        {
            // Spawn options go under "appears" of the lifecycle card, clean-up under "disappears", the LOD
            // into the look card (MainWindow.PageLayout.cs puts the groups there).
            Group("po_g_appear", "Appears", OptionIcons.Spawn);
            BitRow(Bits, i, 12, T("dpo_b12", "Only spawns when dropped by an event"), null, Ctl.V3);
            BitRow(Bits, i, 13, T("dpo_b13", "Placed in an interior"), null, Ctl.V3);
            BitRow(Bits, i, 14, T("dpo_b14", "No collision until activated"), null, Ctl.V3);
            TeamChips(GTA.Offsets.Editor.DProps.dprorc, i, new[] { 0, 1, 2, 3 }, T("dpo_dprorc", "Respawn on rule change of"), null, Ctl.Mission);

            Group("po_g_cleanup", "Disappears", OptionIcons.Forbidden);
            BitRow(Bits, i, 2, T("po_b2", "Clean up only at the rule's midpoint"), null);
            BitRow(Bits, i, 3, T("po_b7", "Clean up at mission end"), null);
            int range = GetInt(GTA.Offsets.Editor.DProps.prcra, i);
            Row(T("dpo_prcra", "Clean-up range (m)"), IntBox(range, v => SetInt(GTA.Offsets.Editor.DProps.prcra, i, v)),
                T("dpo_prcra_help", "0 or less = at once; otherwise only when no player is closer than this."), active: range > 0);

            Group("po_g_lookx", "More look options", OptionIcons.Palette);
            float lod = GetFloat(GTA.Offsets.Editor.DProps.dpLODd, i);
            Row(T("dpo_dpLODd", "LOD distance"), FloatBox(lod, v => SetFloat(GTA.Offsets.Editor.DProps.dpLODd, i, v)),
                T("dpo_dpLODd_help2", "0 = game default."), Ctl.V3, lod != 0);

            Group("dpo_g_damage", "Damage", OptionIcons.Damage);
            BitRow(Bits, i, 4, T("dpo_b4", "Explodes when a vehicle touches it"), null);
            BitRow(Bits, i, 6, T("dpo_b6", "Destroyed in one hit"), null);
            bool kamikaze = Bit(Bits, i, 5);
            Chip(T("dpo_b5", "Invincible unless a team player is close"), kamikaze, on => SetBit(Bits, i, 5, on),
                T("dpo_b5_help", "It can only be damaged while a player of the team below is within about 6 m."));
            if (kamikaze)
                Row(T("po_tied_team", "Team"), TeamCombo(GetInt(GTA.Offsets.Editor.DProps.prpkt, i), false, v => SetInt(GTA.Offsets.Editor.DProps.prpkt, i, v)), null);
            int health = GetInt(GTA.Offsets.Editor.DProps.dyipho, i);
            Row(T("dpo_dyipho", "Health override"), IntBox(health, v => SetInt(GTA.Offsets.Editor.DProps.dyipho, i, v)),
                T("dpo_dyipho_help2", "0 = off; otherwise the prop can be destroyed and gets this health."), Ctl.Mission, health != 0);

            // Laps only count in races; elsewhere a lap other than 0 stops the prop from spawning, so a set value still shows.
            int from = GetInt(GTA.Offsets.Editor.DProps.dpsl, i), until = GetInt(GTA.Offsets.Editor.DProps.dpcl, i);
            Group("dpo_g_race", "Race laps", OptionIcons.Finish);
            Ctl laps = from != 0 || until != 0 ? Ctl.Any : Ctl.Race;
            Row(T("dpo_dpsl", "Appears from lap"), IntBox(from, v => SetInt(GTA.Offsets.Editor.DProps.dpsl, i, v)),
                T("dpo_dpsl_help", "0 = from the start. Only races count laps; elsewhere any other value stops it from spawning."), laps, from != 0);
            Row(T("dpo_dpcl", "Removed from lap"), IntBox(until, v => SetInt(GTA.Offsets.Editor.DProps.dpcl, i, v)),
                T("dpo_dpcl_help", "0 = never. Races only."), laps, until != 0);

            Group("dpo_g_blip", "Map icon", OptionIcons.Blip);
            BitRow(Bits, i, 10, T("dpo_b10", "Show a blip"), null, Ctl.V1);
            Row(T("dpo_dynblov", "Sprite"), IntBox(GetInt(GTA.Offsets.Editor.DProps.dynblov, i), v => SetInt(GTA.Offsets.Editor.DProps.dynblov, i, v)),
                T("dpo_dynblov_help", "0 = default. Oldest controller: index 1-32; v3 with new content: the raw sprite ID."));
            int colour = GetInt(GTA.Offsets.Editor.DProps.dynblcl, i);
            Row(T("vo_vehbc", "Blip colour"), Combo(BlipColours(true), colour, v => SetInt(GTA.Offsets.Editor.DProps.dynblcl, i, v)),
                T("dpo_dynblcl_help2", "Team colour: mission controller v3 only."), active: colour != 0);
            Row(T("dpo_dynblsc", "Scale"), FloatBox(GetFloat(GTA.Offsets.Editor.DProps.dynblsc, i), v => SetFloat(GTA.Offsets.Editor.DProps.dynblsc, i, v)), T("dpo_scale_help", "1 = default."));
            Row(T("dpo_dynblrn", "Range (m)"), FloatBox(GetFloat(GTA.Offsets.Editor.DProps.dynblrn, i), v => SetFloat(GTA.Offsets.Editor.DProps.dynblrn, i, v)), T("po_always", "0 = always."));
            Row(T("dpo_dynblhd", "Max. height difference (m)"), FloatBox(GetFloat(GTA.Offsets.Editor.DProps.dynblhd, i), v => SetFloat(GTA.Offsets.Editor.DProps.dynblhd, i, v)), T("dpo_off0", "0 = off."));
            Row(T("dpo_dynblpr", "Priority"), IntBox(GetInt(GTA.Offsets.Editor.DProps.dynblpr, i), v => SetInt(GTA.Offsets.Editor.DProps.dynblpr, i, v)), T("dpo_default0", "0 = default."));
        }
    }
}
