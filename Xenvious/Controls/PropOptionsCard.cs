using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Xenvious
{
    /// <summary>
    /// Props page: the placed prop's further options with names instead of raw values. General
    /// spawn and clean-up options for every prop, then groups that only show for the models the
    /// controllers check (alarm, firework, flare, radio, speaker, arena pressure plate and turret,
    /// slowdown, race effects, rotating doors). Values, models and controllers are from the JSON
    /// key docs (prop.* entries); the options only write when the user changes them.
    /// </summary>
    public class PropOptionsCard : Border
    {
        private readonly StackPanel _body = new StackPanel { Margin = new Thickness(14, 12, 14, 6) };
        private Func<int> _index = () => -1;
        private string _shown;
        private bool _loading;

        public PropOptionsCard()
        {
            SetResourceReference(StyleProperty, "DashCard");
            var title = new TextBlock { Text = T("po_card", "More prop options") };
            title.SetResourceReference(StyleProperty, "DashCardTitle");
            var header = new Border { Child = title };
            header.SetResourceReference(StyleProperty, "DashCardHeader");
            var dock = new DockPanel();
            DockPanel.SetDock(header, Dock.Top);
            dock.Children.Add(header);
            dock.Children.Add(_body);
            Child = dock;
        }

        public void Bind(Func<int> index) => _index = index;

        private static string T(string key, string fallback) => MainWindow.Instance?.TranslateOr(key, fallback) ?? fallback;

        // ---- game access -------------------------------------------------------------------

        private static bool Ready => MainWindow.m != null && MainWindow.m.IsProcOpen && GTA.Offsets.Editor.Props.NEXT != 0;

        private static long At(long field, int i) => field + (long)i * GTA.Offsets.Editor.Props.NEXT;

        private static int GetInt(long field, int i) => field == 0 ? 0 : new Global(At(field, i)).Get<int>();
        private static float GetFloat(long field, int i) => field == 0 ? 0f : new Global(At(field, i)).Get<float>();

        private void SetInt(long field, int i, int v)
        {
            if (!_loading && Ready && field != 0) new Global(At(field, i)).SetInt(v);
        }

        private void SetFloat(long field, int i, float v)
        {
            if (!_loading && Ready && field != 0) new Global(At(field, i)).SetFloat(v);
        }

        private static bool Bit(long field, int i, int bit) => (GetInt(field, i) & (1 << bit)) != 0;

        private void SetBit(long field, int i, int bit, bool on)
        {
            if (_loading || !Ready || field == 0) return;
            var g = new Global(At(field, i));
            int v = g.Get<int>();
            g.SetInt(on ? v | (1 << bit) : v & ~(1 << bit));
        }

        // ---- models ------------------------------------------------------------------------

        private static string Native(int model) => GTA.Editor.FindProp(model)?.Native ?? "";

        private static bool Is(int model, params string[] natives) => natives.Contains(Native(model));
        private static bool Starts(int model, string prefix) => Native(model).StartsWith(prefix, StringComparison.Ordinal);

        // 361923596 is the second alarm model the controller accepts (func_10735).
        private static bool IsAlarm(int m) => Is(m, "prop_ld_alarm_01") || m == 361923596;
        private static bool IsFirework(int m) => Is(m, "ind_prop_firework_01");
        private static bool IsRadio(int m) => Is(m, "prop_boombox_01", "prop_ghettoblast_02", "prop_tapeplayer_01", "prop_radio_01");
        private static bool IsCrash(int m) => Is(m, "prop_shamal_crash", "apa_mp_apa_crashed_usaf_01a", "xm_prop_x17_shamal_crash");
        private static bool IsSpeaker(int m) => Is(m, "stt_prop_speakerstack_01a");
        private static bool IsPlate(int m) => Starts(m, "xs_prop_arena_pressure_plate_01a");
        private static bool IsTurret(int m) => Starts(m, "xs_prop_arena_turret_01a");
        private static bool IsSlowdown(int m) => Starts(m, "stt_prop_track_slowdown");
        private static bool IsRaceEffect(int m) => Functions.Read.isFlareProp(m) || Is(m, "ind_prop_firework_01", "ind_prop_firework_03");
        private static bool IsRotatingDoor(int m) => Is(m, "xm_prop_base_cabinet_door_01", "xm_prop_x17_bunker_door");

        // ---- refresh -----------------------------------------------------------------------

        public void Refresh(bool force = false)
        {
            int i = _index();
            bool ready = Ready && i >= 0 && i < new Global(GTA.Offsets.Editor.Props.number).Get<int>();
            IsEnabled = ready;
            if (!ready)
            {
                _shown = null;
                _body.Children.Clear();
                return;
            }
            long[] watched =
            {
                Props.model, Props.prpbs, Props.prpbs2, Props.prpatn, Props.prpasn, Props.prpsgg, Props.prpssg, Props.prplod, Props.prpclc, Props.prpclcr,
                Props.prpscr0_, Props.prpscr1_, Props.prpscr2_, Props.prpscr3_, Props.aldel, Props.alsnd, Props.alteam, Props.flvfx, Props.flcl, Props.prpcl,
                Props.pprst, Props.sndid, Props.sndtri, Props.sndlmt, Props.trtact, Props.fwTeam, Props.ptfxst, Props.updtime, Props.upddel,
            };
            long[] watchedFloat = { Props.trppd, Props.ttph, Props.fwTSize, Props.fwTPos, Props.fwTPos + 1, Props.fwTPos + 2, Props.ptfxtr, Props.updatez };
            string state = i + "|" + string.Join("|", watched.Select(f => GetInt(f, i))) + "|" + string.Join("|", watchedFloat.Select(f => GetFloat(f, i)));
            if (!force && (state == _shown || IsKeyboardFocusWithin))
                return;
            _shown = state;
            _loading = true;
            try { Build(i, GetInt(Props.model, i)); }
            finally { _loading = false; }
        }

        private static class Props
        {
            public static long model => GTA.Offsets.Editor.Props.model;
            public static long prpbs => GTA.Offsets.Editor.Props.prpbs;
            public static long prpbs2 => GTA.Offsets.Editor.Props.prpbs2;
            public static long prpatn => GTA.Offsets.Editor.Props.prpatn;
            public static long prpasn => GTA.Offsets.Editor.Props.prpasn;
            public static long prpsgg => GTA.Offsets.Editor.Props.prpsgg;
            public static long prpssg => GTA.Offsets.Editor.Props.prpssg;
            public static long prplod => GTA.Offsets.Editor.Props.prplod;
            public static long prpclc => GTA.Offsets.Editor.Props.prpclc;
            public static long prpclcr => GTA.Offsets.Editor.Props.prpclcr;
            public static long prpscr0_ => GTA.Offsets.Editor.Props.prpscr0_;
            public static long prpscr1_ => GTA.Offsets.Editor.Props.prpscr1_;
            public static long prpscr2_ => GTA.Offsets.Editor.Props.prpscr2_;
            public static long prpscr3_ => GTA.Offsets.Editor.Props.prpscr3_;
            public static long aldel => GTA.Offsets.Editor.Props.aldel;
            public static long alsnd => GTA.Offsets.Editor.Props.alsnd;
            public static long alteam => GTA.Offsets.Editor.Props.alteam;
            public static long flvfx => GTA.Offsets.Editor.Props.flvfx;
            public static long flcl => GTA.Offsets.Editor.Props.flcl;
            public static long prpcl => GTA.Offsets.Editor.Props.prpcl;
            public static long pprst => GTA.Offsets.Editor.Props.pprst;
            public static long sndid => GTA.Offsets.Editor.Props.sndid;
            public static long sndtri => GTA.Offsets.Editor.Props.sndtri;
            public static long sndlmt => GTA.Offsets.Editor.Props.sndlmt;
            public static long trtact => GTA.Offsets.Editor.Props.trtact;
            public static long trppd => GTA.Offsets.Editor.Props.trppd;
            public static long ttph => GTA.Offsets.Editor.Props.ttph;
            public static long fwTPos => GTA.Offsets.Editor.Props.fwTPos;
            public static long fwTSize => GTA.Offsets.Editor.Props.fwTSize;
            public static long fwTeam => GTA.Offsets.Editor.Props.fwTeam;
            public static long ptfxst => GTA.Offsets.Editor.Props.ptfxst;
            public static long ptfxtr => GTA.Offsets.Editor.Props.ptfxtr;
            public static long updatez => GTA.Offsets.Editor.Props.updatez;
            public static long updtime => GTA.Offsets.Editor.Props.updtime;
            public static long upddel => GTA.Offsets.Editor.Props.upddel;
        }

        // ---- layout ------------------------------------------------------------------------

        private void Build(int i, int model)
        {
            _body.Children.Clear();

            Group(T("po_g_spawn", "Spawn and clean-up"));
            bool tied = Bit(Props.prpbs, i, 12);
            Row(T("po_tied", "Spawn by team start point"), Toggle(tied, on => { SetBit(Props.prpbs, i, 12, on); Refresh(true); }),
                T("po_tied_help", "Instead of the rule link: the prop spawns when the team below starts at the start point below."));
            if (tied)
            {
                Row(T("po_tied_team", "Team"), TeamCombo(GetInt(Props.prpatn, i), false, v => SetInt(Props.prpatn, i, v)), null);
                Row(T("po_tied_point", "Start point"), IntBox(GetInt(Props.prpasn, i), v => SetInt(Props.prpasn, i, v)),
                    T("po_tied_point_help", "Index of the team start point (0-31); -1 = any, it is enough that the team exists."));
            }
            Row(T("po_sgg", "Spawn group"), IntBox(GetInt(Props.prpsgg, i), v => SetInt(Props.prpsgg, i, v)),
                T("po_sgg_help", "0 = none. Mission v3: bitset, bit n = group n + 1. Older controllers, race, DM, survival: group number from 1."));
            Row(T("po_ssg", "Spawn subgroup"), IntBox(GetInt(Props.prpssg, i), v => SetInt(Props.prpssg, i, v)),
                T("po_ssg_help", "0 = none, otherwise the subgroup number from 1. Only with a spawn group; no effect in mission v3."));
            BitRow(Props.prpbs, i, 2, T("po_b2", "Clean up only at the rule's midpoint"), null);
            BitRow(Props.prpbs, i, 7, T("po_b7", "Clean up at mission end"), null);
            BitRow(Props.prpbs, i, 18, T("po_b18", "Flash before the timed clean-up"), T("po_b18_help", "With \"Cleanup after time\": the prop flashes before it goes."));
            BitRow(Props.prpbs, i, 19, T("po_b19", "Fade out before the timed clean-up"), null);
            BitRow(Props.prpbs2, i, 16, T("po_c16", "Hide in cutscenes"), null);
            BitRow(Props.prpbs2, i, 20, T("po_c20", "Do not spawn while the spot is occupied"), T("po_v3", "Mission controller v3 only."));
            BitRow(Props.prpbs2, i, 2, T("po_c2", "Can be tagged"), null);
            Row(T("po_lod", "Forced LOD distance"), IntBox(GetInt(Props.prplod, i), v => SetInt(Props.prplod, i, v)),
                T("po_lod_help", "-1 = off. Set every frame in missions, over the render distance above."));

            Group(T("po_g_colour", "Colour by rule"));
            int clc = GetInt(Props.prpclc, i);
            Row(T("po_clc", "Tint at the rules below"), IntBox(clc, v => { SetInt(Props.prpclc, i, v); Refresh(true); }),
                T("po_clc_help", "-1 = off. The prop takes this tint while its team is on a ticked rule, otherwise its normal colour."));
            if (clc > -1)
                Row(T("po_clcr", "Rules"), RuleBits(GetInt(Props.prpclcr, i), v => SetInt(Props.prpclcr, i, v)), null);

            Group(T("po_g_score", "Score to spawn"));
            var scores = new WrapPanel { MaxWidth = 320 };
            long[] scr = { Props.prpscr0_, Props.prpscr1_, Props.prpscr2_, Props.prpscr3_ };
            for (int s = 0; s < 4; s++)
            {
                long f = scr[s];
                var box = IntBox(GetInt(f, i), v => SetInt(f, i, v));
                box.Width = 70;
                box.Margin = new Thickness(0, 0, 8, 0);
                box.ToolTip = string.Format(CultureInfo.CurrentCulture, T("po_scr_n", "Spawn link {0}"), s + 1);
                scores.Children.Add(box);
            }
            Row(T("po_scr", "Score or kills, links 1-4"), scores,
                T("po_scr_help", "-1 = off. Only counts for a spawn link with type 9 (score reached) or 10 (number of kills)."));

            if (IsAlarm(model))
            {
                Group(T("po_g_alarm", "Alarm"));
                Row(T("po_aldel", "Delay (ms)"), IntBox(GetInt(Props.aldel, i), v => SetInt(Props.aldel, i, v)), null);
                Row(T("po_alsnd", "Sound"), Combo(AlarmSounds(), GetInt(Props.alsnd, i), v => SetInt(Props.alsnd, i, v)), null);
                Row(T("po_alteam", "Heard by"), TeamCombo(GetInt(Props.alteam, i), true, v => SetInt(Props.alteam, i, v)),
                    T("po_alteam_help", "The alarm only plays for players of this team."));
                BitRow(Props.prpbs2, i, 4, T("po_c4", "Only when a CCTV camera raises the alarm"), null);
            }

            if (IsFirework(model))
            {
                Group(T("po_g_firework", "Firework"));
                Row(T("po_fwtype", "Effect"), Combo(new[] { (0, "Starburst"), (1, "Fountain"), (2, "Shotburst") }, GetInt(Props.aldel, i), v => SetInt(Props.aldel, i, v)), null);
                Row(T("po_fwcol", "Colour (HUD colour)"), IntBox(GetInt(Props.alsnd, i), v => SetInt(Props.alsnd, i, v)), null);
                bool zone = Bit(Props.prpbs2, i, 9);
                Row(T("po_c9", "Own trigger zone"), Toggle(zone, on => { SetBit(Props.prpbs2, i, 9, on); Refresh(true); }),
                    T("po_c9_help", "Fires when a player of the team below is inside the zone."));
                if (zone)
                {
                    Row(T("po_fwpos", "Zone centre"), Vec3(Props.fwTPos, i), null);
                    Row(T("po_fwsize", "Zone radius (m)"), FloatBox(GetFloat(Props.fwTSize, i), v => SetFloat(Props.fwTSize, i, v)),
                        T("po_fwsize_help", "With 0, only \"All teams\" fires."));
                    Row(T("po_fwteam", "Team"), TeamCombo(GetInt(Props.fwTeam, i), true, v => SetInt(Props.fwTeam, i, v)), null);
                }
            }

            if (Functions.Read.isFlareProp(model))
            {
                Group(T("po_g_flare", "Flare"));
                int fx = GetInt(Props.flvfx, i);
                Row(T("po_flvfx", "Effect"), Combo(new[]
                {
                    (0, T("po_fx0", "Biolab flare")), (2, T("po_fx2", "Biolab flare, under water")), (3, T("po_fx3", "Colour of the leading team")),
                    (4, T("po_fx4", "Colour of a capture location")), (5, T("po_fx5", "Fixed colour")),
                }, fx == 1 ? 0 : fx, v => { SetInt(Props.flvfx, i, v); Refresh(true); }), null);
                if (fx == 4)
                    Row(T("po_flcl", "Location"), IntBox(GetInt(Props.flcl, i), v => SetInt(Props.flcl, i, v)),
                        T("po_flcl_help", "-1 = the overall zone owner, otherwise the location index (0-19)."));
                if (fx == 5)
                    Row(T("po_prpcl", "Colour (HUD colour)"), IntBox(GetInt(Props.prpcl, i), v => SetInt(Props.prpcl, i, v)), null);
            }

            if (IsRadio(model))
            {
                Group(T("po_g_radio", "Radio"));
                BitRow(Props.prpbs, i, 10, T("po_b10", "Plays the radio"), null);
                Row(T("po_pprst", "Station (index)"), IntBox(GetInt(Props.pprst, i), v => SetInt(Props.pprst, i, v)),
                    T("po_pprst_help", "Index for GET_RADIO_STATION_NAME; heard up to 100 m away."));
            }

            if (IsCrash(model))
            {
                Group(T("po_g_crash", "Crashed plane"));
                BitRow(Props.prpbs, i, 11, T("po_b11", "Plays the crash ambience"), null);
            }

            if (IsSpeaker(model))
            {
                Group(T("po_g_speaker", "Speaker"));
                Row(T("po_sndid", "Sound"), Combo(SpeakerSounds(), GetInt(Props.sndid, i), v => SetInt(Props.sndid, i, v)), null);
                Row(T("po_sndtri", "Trigger radius (m)"), IntBox(GetInt(Props.sndtri, i), v => SetInt(Props.sndtri, i, v)), T("po_sndtri_help", "0 = never."));
                Row(T("po_sndlmt", "Max. plays"), IntBox(GetInt(Props.sndlmt, i), v => SetInt(Props.sndlmt, i, v)), T("po_unlimited", "0 = unlimited."));
                BitRow(Props.prpbs2, i, 3, T("po_c3", "Cylinder instead of sphere"), null);
                BitRow(Props.prpbs, i, 23, T("po_b23", "Once per lap"), T("po_race", "Races only."));
                BitRow(Props.prpbs, i, 24, T("po_b24", "Invisible speaker"), null);
            }

            if (IsPlate(model))
            {
                Group(T("po_g_plate", "Pressure plate"));
                Row(T("po_trtact", "Fires trap no."), IntBox(GetInt(Props.trtact, i), v => SetInt(Props.trtact, i, v)), T("po_off", "-1 = off."));
                Row(T("po_trppd", "Delay (s)"), FloatBox(GetFloat(Props.trppd, i), v => SetFloat(Props.trppd, i, v)), T("po_trppd_help", "0 = at once."));
            }

            if (IsTurret(model))
            {
                Group(T("po_g_turret", "Arena turret"));
                BitRow(Props.prpbs2, i, 13, T("po_c13", "Use as turret"), null);
                Row(T("po_ttph", "Turret heading"), FloatBox(GetFloat(Props.ttph, i), v => SetFloat(Props.ttph, i, v)), null);
            }

            if (IsSlowdown(model))
            {
                Group(T("po_g_slowdown", "Slowdown"));
                BitRow(Props.prpbs2, i, 1, T("po_c1", "Screen effect when slowed"), T("po_c1_help", "Only strengths 1-3 work for slowdown props; 4 and 5 act as normal."));
            }

            if (IsRaceEffect(model))
            {
                Group(T("po_g_racefx", "Race effect"));
                Row(T("po_ptfxst", "Effect"), Combo(RaceEffects(), GetInt(Props.ptfxst, i), v => SetInt(Props.ptfxst, i, v)), null);
                Row(T("po_ptfxtr", "Trigger radius (m)"), FloatBox(GetFloat(Props.ptfxtr, i), v => SetFloat(Props.ptfxtr, i, v)), T("po_always", "0 = always."));
                BitRow(Props.prpbs, i, 15, T("po_b15", "Fires for every racer"), T("po_b15_help", "Otherwise only for the leader."));
                BitRow(Props.prpbs, i, 16, T("po_b16", "Fires on every lap"), T("po_b16_help", "Otherwise only on the last lap."));
            }

            if (IsRotatingDoor(model))
            {
                Group(T("po_g_rotate", "Turn on activation"));
                Row(T("po_updatez", "Target heading"), FloatBox(GetFloat(Props.updatez, i), v => SetFloat(Props.updatez, i, v)), T("po_off", "-1 = off."));
                Row(T("po_updtime", "Duration (ms)"), IntBox(GetInt(Props.updtime, i), v => SetInt(Props.updtime, i, v)), null);
                Row(T("po_upddel", "Delay (ms)"), IntBox(GetInt(Props.upddel, i), v => SetInt(Props.upddel, i, v)), null);
                BitRow(Props.prpbs2, i, 5, T("po_c5", "Turn the other way"), T("po_v1", "Oldest mission controller only."));
            }
        }

        private static IEnumerable<(int, string)> AlarmSounds()
        {
            yield return (0, "Bell 1"); yield return (1, "Bell 2"); yield return (2, "Bell 3");
            for (int k = 0; k < 7; k++) yield return (3 + k, "Klaxon " + (k + 1));
            for (int k = 0; k < 5; k++) yield return (10 + k, "Small " + (k + 1));
            yield return (15, "Sirens approach"); yield return (16, "Gate alarm open"); yield return (17, "Gate alarm close");
            yield return (18, "Klaxon 7 louder"); yield return (19, "Launch alarm loop"); yield return (20, "Exit silo");
            yield return (21, "Missile system armed"); yield return (22, "Camera alarm"); yield return (23, "Silo alarm loop");
            yield return (24, "Launch alarm loop 2");
        }

        private static IEnumerable<(int, string)> SpeakerSounds() => new[]
        {
            (0, "Airhorn"), (1, "Roar"), (2, "Guitar"), (3, "Guitar 2"), (4, "Horn"), (5, "Thunder"), (6, "Klaxon"),
            (7, "Cymbals, drums fast"), (8, "Cymbals, bass drum slow"), (9, "Cymbals, bass drum fast"), (10, "Firework display"), (11, "Parade"),
        };

        private static IEnumerable<(int, string)> RaceEffects() => new[]
        {
            (0, "Flare"), (1, "Firework fountain"), (2, "Firework trailburst"), (3, "Firework starburst"), (4, "Firework shotburst"),
            (5, "Lunar skyline"), (6, "Lunar zodiac rocket"), (7, "Lunar tall fountain"), (8, "Lunar burst small"), (9, "Lunar burst"),
            (10, "Lunar burst large"), (11, "Lunar shape: face"), (12, "Lunar shape: heart"), (13, "Lunar shape: star"),
        };

        // ---- editors -----------------------------------------------------------------------

        private void Group(string title)
        {
            var t = new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, _body.Children.Count == 0 ? 0 : 10, 0, 6) };
            t.SetResourceReference(TextBlock.ForegroundProperty, "TextColor");
            _body.Children.Add(t);
        }

        private void BitRow(long field, int i, int bit, string label, string help) =>
            Row(label, Toggle(Bit(field, i, bit), on => SetBit(field, i, bit, on)), help);

        private CheckBox Toggle(bool on, Action<bool> write)
        {
            var c = new CheckBox { IsChecked = on };
            c.SetResourceReference(StyleProperty, "FormToggle");
            c.Click += (_, __) => { if (!_loading) write(c.IsChecked == true); };
            return c;
        }

        private TextBox IntBox(int value, Action<int> write)
        {
            var box = new TextBox { Height = 28, Text = value.ToString(CultureInfo.InvariantCulture) };
            box.SetResourceReference(StyleProperty, "Watermark");
            box.TextChanged += (_, __) =>
            {
                if (!_loading && box.IsKeyboardFocusWithin && int.TryParse(box.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
                    write(v);
            };
            return box;
        }

        private TextBox FloatBox(float value, Action<float> write)
        {
            var box = new TextBox { Height = 28, Text = value.ToString(CultureInfo.CurrentCulture) };
            box.SetResourceReference(StyleProperty, "Watermark");
            box.TextChanged += (_, __) =>
            {
                if (_loading || !box.IsKeyboardFocusWithin) return;
                if (float.TryParse(box.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out float v)
                    || float.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                    write(v);
            };
            return box;
        }

        private FrameworkElement Vec3(long field, int i)
        {
            var row = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
            for (int a = 0; a < 3; a++)
            {
                long f = field + a;
                var box = FloatBox(GetFloat(f, i), v => SetFloat(f, i, v));
                box.Margin = new Thickness(0, 0, a < 2 ? 6 : 0, 0);
                row.Children.Add(box);
            }
            return row;
        }

        private ComboBox Combo(IEnumerable<(int Value, string Text)> items, int current, Action<int> write)
        {
            var box = new ComboBox { Height = 28 };
            foreach (var (v, text) in items)
                box.Items.Add(new ComboBoxItem { Content = text, Tag = v });
            var hit = box.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (int)x.Tag == current);
            if (hit == null)
            {
                hit = new ComboBoxItem { Content = current.ToString(CultureInfo.InvariantCulture), Tag = current };
                box.Items.Add(hit);
            }
            box.SelectedItem = hit;
            box.SelectionChanged += (_, __) => { if (!_loading && box.SelectedItem is ComboBoxItem it) write((int)it.Tag); };
            return box;
        }

        private ComboBox TeamCombo(int current, bool allowAll, Action<int> write)
        {
            var items = new List<(int, string)>();
            if (allowAll) items.Add((-1, T("po_allteams", "All teams")));
            for (int t = 0; t < 4; t++) items.Add((t, T("dash_team", "Team") + " " + (t + 1)));
            return Combo(items, current, write);
        }

        // Rules 1-17 as small toggles; the controllers only check bits 0-16.
        private FrameworkElement RuleBits(int value, Action<int> write)
        {
            var panel = new WrapPanel { MaxWidth = 260 };
            int bits = value;
            for (int r = 0; r < 17; r++)
            {
                int bit = r;
                var c = new CheckBox { Content = (r + 1).ToString(CultureInfo.CurrentCulture), IsChecked = (bits & (1 << r)) != 0, Margin = new Thickness(0, 0, 8, 4) };
                c.Click += (_, __) =>
                {
                    if (_loading) return;
                    bits = c.IsChecked == true ? bits | (1 << bit) : bits & ~(1 << bit);
                    write(bits);
                };
                panel.Children.Add(c);
            }
            return panel;
        }

        // A label on the left, the editor on the right, the help text under both.
        private void Row(string label, FrameworkElement editor, string help)
        {
            var cell = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 2) };
            editor.VerticalAlignment = VerticalAlignment.Center;
            if (editor is TextBox || editor is ComboBox || editor is System.Windows.Controls.Primitives.UniformGrid)
                editor.Width = 210;
            DockPanel.SetDock(editor, Dock.Right);
            row.Children.Add(editor);
            var l = new TextBlock { Text = label, FontSize = 13, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            l.SetResourceReference(TextBlock.ForegroundProperty, "TextColor");
            row.Children.Add(l);
            cell.Children.Add(row);
            if (!string.IsNullOrEmpty(help))
            {
                var h = new TextBlock { Text = help, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
                h.SetResourceReference(TextBlock.ForegroundProperty, "FaintTextBrush");
                cell.Children.Add(h);
            }
            _body.Children.Add(cell);
        }
    }
}
