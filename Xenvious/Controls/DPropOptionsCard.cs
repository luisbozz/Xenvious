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
        public DPropOptionsCard() : base("dpo_card", "More dynamic prop options") { }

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

        protected override void Build(int i)
        {
            Group(T("po_g_spawn", "Spawn and clean-up"));
            BitRow(Bits, i, 2, T("po_b2", "Clean up only at the rule's midpoint"), null);
            BitRow(Bits, i, 3, T("po_b7", "Clean up at mission end"), null);
            Row(T("dpo_prcra", "Clean-up range (m)"), IntBox(GetInt(GTA.Offsets.Editor.DProps.prcra, i), v => SetInt(GTA.Offsets.Editor.DProps.prcra, i, v)),
                T("dpo_prcra_help", "0 or less = at once; otherwise only when no player is closer than this."));
            Row(T("dpo_dprorc", "Respawn on rule change of"), TeamBits(GTA.Offsets.Editor.DProps.dprorc, i),
                T("dpo_dprorc_help", "Mission controllers only; no effect in race, DM and survival."));
            BitRow(Bits, i, 12, T("dpo_b12", "Only spawns when dropped by an event"), T("po_v3", "Mission controller v3 only."));
            BitRow(Bits, i, 13, T("dpo_b13", "Placed in an interior"), T("po_v3", "Mission controller v3 only."));
            BitRow(Bits, i, 14, T("dpo_b14", "No collision until activated"), T("po_v3", "Mission controller v3 only."));
            Row(T("dpo_dpLODd", "LOD distance"), FloatBox(GetFloat(GTA.Offsets.Editor.DProps.dpLODd, i), v => SetFloat(GTA.Offsets.Editor.DProps.dpLODd, i, v)),
                T("dpo_dpLODd_help", "0 = game default. Mission controller v3 only."));

            Group(T("dpo_g_damage", "Damage"));
            BitRow(Bits, i, 4, T("dpo_b4", "Explodes when a vehicle touches it"), null);
            BitRow(Bits, i, 6, T("dpo_b6", "Destroyed in one hit"), null);
            bool kamikaze = Bit(Bits, i, 5);
            Row(T("dpo_b5", "Invincible unless a team player is close"), Toggle(kamikaze, on => { SetBit(Bits, i, 5, on); Refresh(true); }),
                T("dpo_b5_help", "It can only be damaged while a player of the team below is within about 6 m."));
            if (kamikaze)
                Row(T("po_tied_team", "Team"), TeamCombo(GetInt(GTA.Offsets.Editor.DProps.prpkt, i), false, v => SetInt(GTA.Offsets.Editor.DProps.prpkt, i, v)), null);
            Row(T("dpo_dyipho", "Health override"), IntBox(GetInt(GTA.Offsets.Editor.DProps.dyipho, i), v => SetInt(GTA.Offsets.Editor.DProps.dyipho, i, v)),
                T("dpo_dyipho_help", "0 = off; otherwise the prop can be destroyed and gets this health. Missions only."));

            Group(T("dpo_g_race", "Race laps"));
            Row(T("dpo_dpsl", "Appears from lap"), IntBox(GetInt(GTA.Offsets.Editor.DProps.dpsl, i), v => SetInt(GTA.Offsets.Editor.DProps.dpsl, i, v)),
                T("dpo_dpsl_help", "0 = from the start. Only races count laps; elsewhere any other value stops it from spawning."));
            Row(T("dpo_dpcl", "Removed from lap"), IntBox(GetInt(GTA.Offsets.Editor.DProps.dpcl, i), v => SetInt(GTA.Offsets.Editor.DProps.dpcl, i, v)),
                T("dpo_dpcl_help", "0 = never. Races only."));

            Group(T("dpo_g_blip", "Blip"));
            BitRow(Bits, i, 10, T("dpo_b10", "Show a blip"), T("po_v1", "Oldest mission controller only."));
            Row(T("dpo_dynblov", "Sprite"), IntBox(GetInt(GTA.Offsets.Editor.DProps.dynblov, i), v => SetInt(GTA.Offsets.Editor.DProps.dynblov, i, v)),
                T("dpo_dynblov_help", "0 = default. Oldest controller: index 1-32; v3 with new content: the raw sprite ID."));
            Row(T("dpo_dynblcl", "Colour"), IntBox(GetInt(GTA.Offsets.Editor.DProps.dynblcl, i), v => SetInt(GTA.Offsets.Editor.DProps.dynblcl, i, v)),
                T("dpo_dynblcl_help", "0 = default, 1-10 = colour index; v3 also -2 = own team colour."));
            Row(T("dpo_dynblsc", "Scale"), FloatBox(GetFloat(GTA.Offsets.Editor.DProps.dynblsc, i), v => SetFloat(GTA.Offsets.Editor.DProps.dynblsc, i, v)), T("dpo_scale_help", "1 = default."));
            Row(T("dpo_dynblrn", "Range (m)"), FloatBox(GetFloat(GTA.Offsets.Editor.DProps.dynblrn, i), v => SetFloat(GTA.Offsets.Editor.DProps.dynblrn, i, v)), T("po_always", "0 = always."));
            Row(T("dpo_dynblhd", "Max. height difference (m)"), FloatBox(GetFloat(GTA.Offsets.Editor.DProps.dynblhd, i), v => SetFloat(GTA.Offsets.Editor.DProps.dynblhd, i, v)), T("dpo_off0", "0 = off."));
            Row(T("dpo_dynblpr", "Priority"), IntBox(GetInt(GTA.Offsets.Editor.DProps.dynblpr, i), v => SetInt(GTA.Offsets.Editor.DProps.dynblpr, i, v)), T("dpo_default0", "0 = default."));
        }

        // Bits 0-3 = teams 1-4.
        private System.Windows.FrameworkElement TeamBits(long field, int i)
        {
            var panel = new System.Windows.Controls.WrapPanel { MaxWidth = 260 };
            for (int t = 0; t < 4; t++)
            {
                int bit = t;
                var c = new System.Windows.Controls.CheckBox
                {
                    Content = T("dash_team", "Team") + " " + (t + 1),
                    IsChecked = Bit(field, i, t),
                    Margin = new System.Windows.Thickness(0, 0, 10, 4),
                };
                c.Click += (_, __) => SetBit(field, i, bit, c.IsChecked == true);
                panel.Children.Add(c);
            }
            return panel;
        }
    }
}
