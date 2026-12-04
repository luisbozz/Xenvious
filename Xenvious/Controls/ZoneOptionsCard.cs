using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Xenvious
{
    /// <summary>
    /// Zones page: the zone bitsets znbs, znbs2 and znbs3 by name (options for every zone type),
    /// and fields that had an offset but no editor (activation delay, blip colour and alpha,
    /// linked entity, scaling). From the JSON key docs (zone.* entries). Switches the picked
    /// zone type's settings card already shows are left out here; goal and health drain zones
    /// have theirs in ZoneTypeSettings.
    /// </summary>
    public class ZoneOptionsCard : TableOptionsCard
    {
        protected override long Next => GTA.Offsets.Editor.Zones.NEXT;
        protected override long CountGlobal => GTA.Offsets.Editor.Zones.number;

        private static long Z1 => GTA.Offsets.Editor.Zones.znbs;
        private static long Z2 => GTA.Offsets.Editor.Zones.znbs2;
        private static long Z3 => GTA.Offsets.Editor.Zones.znbs3;

        protected override IEnumerable<long> Watched() => new[]
        {
            GTA.Offsets.Editor.Zones.zntp, GTA.Offsets.Editor.Zones.znwid, GTA.Offsets.Editor.Zones.znscra1,
            GTA.Offsets.Editor.Zones.znscra2, GTA.Offsets.Editor.Zones.znscra3,
        };

        // A switch the type settings card shows for this zone's type is not repeated here.
        private Func<int, bool> NotInType(ZoneTypeSettings.Field field, int bit) => i =>
        {
            var settings = ZoneTypeSettings.For(GetInt(GTA.Offsets.Editor.Zones.zntp, i));
            return settings == null || !settings.Any(s => s.Kind == ZoneTypeSettings.Kind.Bit && s.Field == field && s.Bit == bit);
        };

        private Entry B2(int bit, string key, string fallback) => When(B(() => Z2, bit, key, fallback), NotInType(ZoneTypeSettings.Field.Znbs2, bit));
        private Entry B3(int bit, string key, string fallback) => When(B(() => Z3, bit, key, fallback), NotInType(ZoneTypeSettings.Field.Znbs3, bit));

        protected override IEnumerable<Entry> Table() => new[]
        {
            G("zo_g_active", "Activation", OptionIcons.Activate),
            I(() => GTA.Offsets.Editor.Zones.zndel, "zo_zndel", "Activation delay (ms)", 0, "zo_zndel_help", "0 = at once."),
            B(() => Z1, 1, "zo_1_1", "Active from the rule's midpoint"),
            B(() => Z1, 11, "zo_1_11", "Activation timer starts when a player enters"),
            B(() => Z1, 22, "zo_1_22", "Enabled by the zone timer"),
            B(() => Z1, 6, "zo_1_6", "Only while the player carries a pickup"),
            B2(0, "zo_2_0", "Triggers when you are outside of it"),
            B2(3, "zo_2_3", "Only when all players are inside"),
            B3(10, "zo_3_10", "Only while in a vehicle"),
            B3(3, "zo_3_3", "Only above the zone's height"),
            B(() => Z1, 8, "zo_1_8", "Height counts for the area check"),
            B(() => Z1, 24, "zo_1_24", "Entering causes aggro"),
            B(() => Z1, 27, "zo_1_27", "Removed on aggro"),
            V3(B2(23, "zo_2_23", "Only active for the boss")),
            V3(B2(24, "zo_2_24", "Only the boss triggers it")),
            V3(B2(25, "zo_2_25", "The boss does not trigger it")),
            V3(B2(26, "zo_2_26", "Inactive while a hostile ped is inside")),
            V3(B3(29, "zo_3_29", "Not for players in stealth vehicles")),

            G("zo_g_teams", "Players", OptionIcons.Teams),
            B(() => Z1, 3, "zo_1_3", "Applies to all teams"),
            B(() => Z1, 0, "zo_1_0", "Does not clear the area"),
            B(() => Z1, 9, "zo_1_9", "Blocks the context and headlight buttons"),
            B2(5, "zo_2_5", "Use as a spawn area"),
            B2(6, "zo_2_6", "Spawn area only while triggered"),
            B2(18, "zo_2_18", "Counts the same interior as inside"),
            V3(B2(29, "zo_2_29", "Attached or carried entities do not count")),
            V3(B3(12, "zo_3_12", "No ladders")),
            V3(B3(13, "zo_3_13", "No jumping")),
            V3(B3(14, "zo_3_14", "No parachute")),
            V3(B3(16, "zo_3_16", "No melee")),

            G("zo_g_show", "Map icon and marker", OptionIcons.Blip),
            When(I(() => GTA.Offsets.Editor.Zones.znebc, "zo_znebc", "Blip colour", 0, "zo_znebc_help2", "HUD colour number (SET_BLIP_COLOUR); also the colour of the drawn marker."), BlipOrMarker),
            When(I(() => GTA.Offsets.Editor.Zones.zneba, "zo_zneba", "Blip alpha", 120, "zo_zneba_help", "0-255, default 120."), BlipOrMarker),
            Note("zo_bc_need", "Blip colour and alpha: switch on \"Area blip\" or \"Draw a marker\".", i => !BlipOrMarker(i)),
            B(() => Z1, 10, "zo_1_10", "Area blip"),
            B(() => Z1, 13, "zo_1_13", "Draw a marker"),
            B(() => Z1, 23, "zo_1_23", "Show the zone timer"),
            B2(8, "zo_2_8", "Long-range blip"),
            B2(17, "zo_2_17", "3D range check for the blip"),
            B2(19, "zo_2_19", "Blip only while triggering"),
            B2(31, "zo_2_31", "Marker as a ground circle"),
            B3(0, "zo_3_0", "Marker only while the zone is active"),

            G("zo_g_link", "Linked entity", OptionIcons.Link),
            Link(() => GTA.Offsets.Editor.Zones.zneilnk, () => GTA.Offsets.Editor.Zones.znetlnk, "zo_link", "Linked to",
                (0, "po_link_none", "None"), (1, "eo_k_ped", "Actor"), (2, "eo_k_veh", "Vehicle"), (3, "eo_k_obj", "Object"), (5, "zo_link_team", "Nearest player of a team"),
                (7, "rl_k_zone", "Zone"), (11, "rl_k_prop", "Prop"), (12, "rl_k_dprop", "Dynamic prop"), (16, "zo_link_interact", "Interactable"), (18, "po_link_train", "Train")),
            When(B(() => Z1, 31, "zo_1_31", "Follows the linked entity"), Linked),
            When(B2(13, "zo_2_13", "Follows it with an offset"), Linked),
            When(B2(14, "zo_2_14", "Only while the linked object is carried"), Linked),
            When(B2(16, "zo_2_16", "Random offset"), Linked),
            // Where the zone sits on the entity (v3 func_366): the offset, or a random one in a range,
            // optionally smoothed through one of three slots (func_6130) and turned towards a second entity.
            When(V3(Vector(() => GTA.Offsets.Editor.Zones.znAttchOffs, "zo_offs", "Offset from the entity (m)", "zo_offs_help", "Right, forward, up along the entity.")),
                i => Linked(i) && Bit(Z2, i, 13) && !Bit(Z2, i, 16)),
            When(V3(F(() => GTA.Offsets.Editor.Zones.znSAror, "zo_sar", "Random offset range (m)", 0, "zo_sar_help", "Rolled once on X and Y between minus and plus this value.")),
                i => Linked(i) && Bit(Z2, i, 13) && Bit(Z2, i, 16)),
            When(V3(C(() => GTA.Offsets.Editor.Zones.znSAttSl, "zo_sattsl", "Smooth following",
                (-1, "jo_off", "Off"), (0, "zo_slot1", "Slot 1"), (1, "zo_slot2", "Slot 2"), (2, "zo_slot3", "Slot 3"))), i => Linked(i) && Bit(Z2, i, 13)),
            When(V3(F(() => GTA.Offsets.Editor.Zones.znSAttSp, "zo_sattsp", "Following speed", 2, "zo_sattsp_help", "Default 2; higher follows faster.")),
                i => Linked(i) && Bit(Z2, i, 13) && GetInt(GTA.Offsets.Editor.Zones.znSAttSl, i) >= 0),
            When(V3(B2(15, "zo_2_15", "Points from the entity to a second entity")), i => Linked(i) && Bit(Z2, i, 13) && GetInt(GTA.Offsets.Editor.Zones.znSAttSl, i) >= 0),
            When(V3(Link(() => GTA.Offsets.Editor.Zones.znAltELT, () => GTA.Offsets.Editor.Zones.znAltELI, "zo_alt", "Second entity",
                (0, "po_link_none", "None"), (1, "eo_k_ped", "Actor"), (2, "eo_k_veh", "Vehicle"), (3, "eo_k_obj", "Object"), (11, "rl_k_prop", "Prop"), (12, "rl_k_dprop", "Dynamic prop"))),
                i => Linked(i) && Bit(Z2, i, 15)),
            When(B(() => Z1, 12, "zo_1_12", "Removed when the linked entity is gone"), Linked),
            When(B(() => Z1, 14, "zo_1_14", "Removed when the linked entity is not the priority"), Linked),
            When(B(() => Z1, 15, "zo_1_15", "Entering triggers the linked zone"), i => GetInt(GTA.Offsets.Editor.Zones.zneilnk, i) == 7),
            B(() => Z1, 16, "zo_1_16", "Only triggered by another zone"),

            G("zo_g_scale", "Scaling", OptionIcons.Scale),
            Custom(ScaleEditor),
        };

        // ----- scaling (znscra1-3; v1 func_17292, v3 func_6132) -----
        // The zone goes from its size (znwid) to znscra3 % of it: it waits znscra1 s after it is active
        // (or, with znbs bit 11, after a player entered it), then changes evenly over znscra2 s.

        private static long Target => GTA.Offsets.Editor.Zones.znscra3;
        private static long Wait => GTA.Offsets.Editor.Zones.znscra1;
        private static long Duration => GTA.Offsets.Editor.Zones.znscra2;

        private static string Clock(int seconds) => (seconds / 60).ToString(CultureInfo.CurrentCulture) + ":" + (seconds % 60).ToString("00", CultureInfo.CurrentCulture);
        private static string Metres(float m) => m.ToString("0.#", CultureInfo.CurrentCulture) + " m";

        private void ScaleEditor(int i)
        {
            if (Target == 0 || Wait == 0 || Duration == 0)
                return;
            float target = GetFloat(Target, i);
            int wait = GetInt(Wait, i), duration = GetInt(Duration, i);
            bool on = target > 0f;
            AddElement(MakeChip(T("zo_sc_on", "Zone changes its size"), on, v =>
            {
                SetFloat(Target, i, v ? 50f : 0f);
                if (v && GetInt(Duration, i) <= 0)
                    SetInt(Duration, i, 60);
            }));
            if (!on)
                return;

            // Presets: half, quarter, double; "own" keeps the value for the slider.
            var presets = new WrapPanel { Margin = new Thickness(0, 6, 0, 8) };
            bool known = false;
            foreach (var (preset, key, fallback) in new[] { (50f, "zo_sc_half", "Half the size"), (25f, "zo_sc_quarter", "A quarter"), (200f, "zo_sc_double", "Double") })
            {
                bool hit = Math.Abs(target - preset) < 0.01f;
                known |= hit;
                float v = preset;
                presets.Children.Add(MakeChip(T(key, fallback), hit, x => { if (x) SetFloat(Target, i, v); }));
            }
            presets.Children.Add(MakeChip(T("zo_sc_own", "Own"), !known, x => { if (x && known) SetFloat(Target, i, 75f); }));
            AddElement(presets);

            // Preview: the start size dashed, the target filled, both in metres.
            float start = GTA.Offsets.Editor.Zones.znwid == 0 ? 0f : GetFloat(GTA.Offsets.Editor.Zones.znwid, i);
            var row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            var preview = new Grid { Width = 120, Height = 120, HorizontalAlignment = HorizontalAlignment.Left };
            var box = new Border { CornerRadius = new CornerRadius(6) };
            box.SetResourceReference(Border.BackgroundProperty, "DeepBrush");
            preview.Children.Add(box);
            const double max = 104;
            double startD = target <= 100 ? max : max * 100 / target, targetD = target <= 100 ? max * target / 100 : max;
            var startRing = new Ellipse { Width = startD, Height = startD, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 3, 2 } };
            startRing.SetResourceReference(Shape.StrokeProperty, "MutedTextBrush");
            var targetDisc = new Ellipse { Width = Math.Max(4, targetD), Height = Math.Max(4, targetD), StrokeThickness = 1.5 };
            targetDisc.SetResourceReference(Shape.StrokeProperty, "AccentBrush");
            targetDisc.SetResourceReference(Shape.FillProperty, "AccentSoftBrush");
            preview.Children.Add(startRing);
            preview.Children.Add(targetDisc);
            row.Children.Add(preview);
            var legend = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            legend.Children.Add(Line(T("zo_sc_start", "Start"), Metres(start)));
            legend.Children.Add(Line(T("zo_sc_target", "Target"), Metres(start * target / 100f)));
            var hint = new TextBlock { Text = T("zo_sc_size_hint", "Start size = the zone's width (card \"Shape and size\")."), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "FaintTextBrush");
            legend.Children.Add(hint);
            Grid.SetColumn(legend, 1);
            row.Children.Add(legend);
            AddElement(row);

            // Target size: slider 10-300 % with the value next to the label; writes while dragging, the card follows when it lets go.
            var head = new DockPanel();
            var value = new TextBlock { Text = target.ToString("0", CultureInfo.CurrentCulture) + " %", FontWeight = FontWeights.Bold };
            value.SetResourceReference(TextBlock.ForegroundProperty, "TextColor");
            DockPanel.SetDock(value, Dock.Right);
            head.Children.Add(value);
            var title = new TextBlock { Text = T("zo_sc_size", "Target size") };
            title.SetResourceReference(StyleProperty, "FieldLabel");
            head.Children.Add(title);
            AddElement(head);
            var slider = new Slider { Minimum = 10, Maximum = 300, SmallChange = 5, LargeChange = 25, TickFrequency = 5, IsSnapToTickEnabled = true,
                Value = Math.Max(10, Math.Min(300, target)), Margin = new Thickness(0, 0, 0, 2) };
            slider.ValueChanged += (_, __) =>
            {
                if (_loading) return;
                SetFloat(Target, i, (float)slider.Value);
                value.Text = slider.Value.ToString("0", CultureInfo.CurrentCulture) + " %";
            };
            slider.LostMouseCapture += (_, __) => RefreshSoon();
            AddElement(slider);
            var scale = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var left = Small("10 %");
            DockPanel.SetDock(left, Dock.Left);
            var right = Small("300 %");
            DockPanel.SetDock(right, Dock.Right);
            scale.Children.Add(left);
            scale.Children.Add(right);
            var mid = Small(T("zo_sc_same", "100 % = same size"));
            mid.HorizontalAlignment = HorizontalAlignment.Center;
            scale.Children.Add(mid);
            AddElement(scale);

            // Timeline: waiting, then the change, as one bar; the two fields below it.
            string verb = target < 100 ? T("zo_sc_shrink", "Shrink") : target > 100 ? T("zo_sc_grow", "Grow") : T("zo_sc_keep", "Same");
            var flowLabel = new TextBlock { Text = T("zo_sc_flow", "Timeline") };
            flowLabel.SetResourceReference(StyleProperty, "FieldLabel");
            AddElement(flowLabel);
            var bar = new Grid { Height = 24, Margin = new Thickness(0, 0, 0, 8) };
            int total = Math.Max(1, wait + Math.Max(1, duration));
            if (wait > 0)
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.18 * total, wait), GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(1, duration), GridUnitType.Star) });
            if (wait > 0)
                bar.Children.Add(Segment(T("zo_sc_wait", "Wait") + " " + Clock(wait), "LineBrush", "MutedTextBrush", 0, new CornerRadius(5, 0, 0, 5)));
            bar.Children.Add(Segment(verb + " " + Clock(Math.Max(0, duration)), "AccentSoftBrush", "TextColor", wait > 0 ? 1 : 0, wait > 0 ? new CornerRadius(0, 5, 5, 0) : new CornerRadius(5)));
            AddElement(bar);
            Row(T("zo_sc_waits", "Wait (s)"), IntBox(wait, v => SetInt(Wait, i, Math.Max(0, v))));
            Row(T("zo_sc_durs", "Duration (s)"), IntBox(duration, v => SetInt(Duration, i, Math.Max(1, v))));

            // When the time runs: when the zone is active, or when a player entered it (znbs bit 11, also the activation timer).
            bool enter = Bit(Z1, i, 11);
            var startLabel = new TextBlock { Text = T("zo_sc_from", "Time runs from") };
            startLabel.SetResourceReference(StyleProperty, "FieldLabel");
            AddElement(startLabel);
            var modes = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            modes.Children.Add(MakeChip(T("zo_sc_active", "Zone active"), !enter, x => { if (x) SetBit(Z1, i, 11, false); }));
            modes.Children.Add(MakeChip(T("zo_sc_enter", "A player enters it"), enter, x => { if (x) SetBit(Z1, i, 11, true); },
                T("zo_sc_enter_tip", "The same switch as \"Activation timer starts when a player enters\" in Activation.")));
            AddElement(modes);

            // The whole thing in one sentence.
            string text = string.Format(CultureInfo.CurrentCulture,
                T(target < 100 ? "zo_sc_say_shrink" : target > 100 ? "zo_sc_say_grow" : "zo_sc_say_keep",
                    target < 100 ? "The zone waits {0} min {1}, then shrinks evenly in {2} min from {3} to {4}."
                    : target > 100 ? "The zone waits {0} min {1}, then grows evenly in {2} min from {3} to {4}."
                    : "The zone waits {0} min {1} and keeps its size."),
                Clock(wait), enter ? T("zo_sc_after_enter", "after a player entered it") : T("zo_sc_after_active", "after it is active"),
                Clock(Math.Max(0, duration)), Metres(start), Metres(start * target / 100f));
            var say = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 4) };
            say.SetResourceReference(Border.BackgroundProperty, "DeepBrush");
            var sayText = new TextBlock { Text = text, FontSize = 13, TextWrapping = TextWrapping.Wrap };
            sayText.SetResourceReference(TextBlock.ForegroundProperty, "TextColor");
            say.Child = sayText;
            AddElement(say);
            // The controller scales the zone and its drawn marker (func_368), but the map blip keeps the
            // size it was made with (ADD_BLIP_FOR_RADIUS / SET_BLIP_SCALE_2D take func_369, v3 func_6007).
            Note(T("zo_sc_blip", "The map blip keeps the start size; only the zone and its marker change (game behaviour)."));
            MarkSet(target.ToString("0", CultureInfo.CurrentCulture) + " % " + Clock(Math.Max(0, duration)) + (wait > 0 ? " · +" + Clock(wait) : ""));
        }

        private static FrameworkElement Line(string label, string value)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            var l = new TextBlock { Text = label + "  ", FontSize = 13 };
            l.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            var v = new TextBlock { Text = value, FontSize = 13, FontWeight = FontWeights.Bold };
            v.SetResourceReference(TextBlock.ForegroundProperty, "TextColor");
            p.Children.Add(l);
            p.Children.Add(v);
            return p;
        }

        private static TextBlock Small(string text)
        {
            var t = new TextBlock { Text = text, FontSize = 11 };
            t.SetResourceReference(TextBlock.ForegroundProperty, "FaintTextBrush");
            return t;
        }

        private static Border Segment(string text, string fill, string fore, int column, CornerRadius corners)
        {
            var b = new Border { CornerRadius = corners, Margin = new Thickness(column == 0 ? 0 : 1, 0, 0, 0) };
            b.SetResourceReference(Border.BackgroundProperty, fill);
            var t = new TextBlock { Text = text, FontSize = 11.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(4, 0, 4, 0) };
            t.SetResourceReference(TextBlock.ForegroundProperty, fore);
            b.Child = t;
            Grid.SetColumn(b, column);
            return b;
        }

        private bool BlipOrMarker(int i) => Bit(Z1, i, 10) || Bit(Z1, i, 13);
        private bool Linked(int i) => GetInt(GTA.Offsets.Editor.Zones.zneilnk, i) != 0;
    }
}
