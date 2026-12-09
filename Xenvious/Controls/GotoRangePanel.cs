using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace Xenvious
{
    /// <summary>
    /// Range of a vehicle or actor (GotoRanges), opened under its first Go to / Leave rule in the
    /// entity's rules card (mockup "Go-to range · 3 proposals", A + C): normal or within a range,
    /// metres in a box and on a slider, a small map with the range as a ring around the entity
    /// and where you stand, and whether that would count now.
    /// </summary>
    public class GotoRangePanel : Border
    {
        private readonly Rules.Kind _kind;
        private readonly int _index, _team, _rule;
        private readonly bool _leave;
        private bool _sync;

        private readonly ToggleButton _off = new ToggleButton();
        private readonly ToggleButton _on = new ToggleButton();
        private readonly TextBox _metres = new TextBox { Width = 70, Height = 28, VerticalAlignment = VerticalAlignment.Center };
        // Starts at 5: sliding all the way down must not switch the range off; that is the
        // switch above (or 0 in the box).
        private readonly Slider _slider = new Slider { Minimum = 5, Maximum = GotoRanges.MenuMax, SmallChange = 5, LargeChange = 50, IsSnapToTickEnabled = true, TickFrequency = 5,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        private readonly StackPanel _edit = new StackPanel();
        private readonly JobMap _map = new JobMap { Height = 150, MinSpan = 0.5, Margin = new Thickness(0, 10, 0, 0) };
        private readonly TextBlock _live = Text("", 12.5, "MutedTextBrush");
        private readonly Border _warn = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 8, 0, 0) };
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };

        /// <summary>The range was written (preset, box, slider let go): the card redraws its chips.</summary>
        public event EventHandler Committed;

        private static string T(string key, string fallback) => MainWindow.Instance?.TranslateOr(key, fallback) ?? fallback;

        private static TextBlock Text(string text, double size, string brush)
        {
            var t = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap };
            t.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return t;
        }

        public GotoRangePanel(Rules.Kind kind, int index, int team, int rule, bool leave)
        {
            _kind = kind;
            _index = index;
            _team = team;
            _rule = rule;
            _leave = leave;
            CornerRadius = new CornerRadius(8);
            Padding = new Thickness(12, 10, 12, 10);
            Margin = new Thickness(0, 8, 0, 2);
            BorderThickness = new Thickness(1);
            // The card's own background: the slider's empty part is drawn in it.
            SetResourceReference(BackgroundProperty, "SectionBackgroundBrush");
            SetResourceReference(BorderBrushProperty, "AccentBrush");

            var body = new StackPanel();
            Child = body;

            // "Reached by" / "Left when": normal | within the range.
            var head = new DockPanel();
            var label = Text("◎ " + (_leave ? T("gr_left", "Left when") : T("gr_reach", "Reached by")), 13, "TextColor");
            label.FontWeight = FontWeights.Bold;
            label.VerticalAlignment = VerticalAlignment.Center;
            label.Margin = new Thickness(0, 0, 10, 0);
            DockPanel.SetDock(label, Dock.Left);
            head.Children.Add(label);
            _off.Content = _leave || _kind != Rules.Kind.Vehicle ? T("gr_normal_btn", "Normal") : T("gr_off_veh", "Getting in");
            _on.Content = _leave ? T("gr_beyond", "Out of range") : T("gr_within", "Within range");
            var seg = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var b in new[] { _off, _on })
            {
                b.SetResourceReference(StyleProperty, "TeamSegButton");
                seg.Children.Add(b);
            }
            var segHolder = new Border { CornerRadius = new CornerRadius(7), Padding = new Thickness(3), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left, Child = seg };
            segHolder.SetResourceReference(BackgroundProperty, "DeepBrush");
            segHolder.SetResourceReference(BorderBrushProperty, "LineBrush");
            head.Children.Add(segHolder);
            body.Children.Add(head);

            var hint = Text(_leave
                ? T("gr_hint_leave", "Leave counts once the players are farther away than the range, without getting out or driving off first.")
                : T("gor_hint", "On a \"Go to\" rule the target counts as reached as soon as a player of the team is this close, without driving up to it. Good as an invisible trigger: arriving in the area starts the next rule with its text messages."), 12, "MutedTextBrush");
            hint.Margin = new Thickness(0, 8, 0, 0);
            body.Children.Add(hint);

            // Metres: box and slider in one row.
            _metres.SetResourceReference(StyleProperty, "Watermark");
            var line = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            var unit = Text("m", 13, "MutedTextBrush");
            unit.VerticalAlignment = VerticalAlignment.Center;
            unit.Margin = new Thickness(6, 0, 0, 0);
            var box = new StackPanel { Orientation = Orientation.Horizontal };
            box.Children.Add(_metres);
            box.Children.Add(unit);
            DockPanel.SetDock(box, Dock.Left);
            line.Children.Add(box);
            line.Children.Add(_slider);
            _edit.Children.Add(line);
            body.Children.Add(_edit);

            body.Children.Add(_map);
            _live.Margin = new Thickness(0, 8, 0, 0);
            body.Children.Add(_live);

            _warn.Child = Text(T("gr_inveh", "The rule has \"be in vehicle\" on: then only getting in counts, the range is ignored."), 12.5, "WarnBrush");
            _warn.Background = new SolidColorBrush(Color.FromArgb(0x2E, 0xFA, 0xA6, 0x1A));
            body.Children.Add(_warn);

            string what = _kind == Rules.Kind.Vehicle ? T("eo_k_veh", "Vehicle") : T("eo_k_ped", "Actor");
            var note = Text(string.Format(CultureInfo.CurrentCulture, T("gr_note2", "One range per {0}: it counts for each of its Go to and Leave rules, own and extra, for every team. Job field gotor; in the Mission Creator under Go To & Leave › Range."), what), 11.5, "FaintTextBrush");
            note.Margin = new Thickness(0, 8, 0, 0);
            body.Children.Add(note);

            _off.Click += (_, __) => Commit(0);
            _on.Click += (_, __) => Commit(Current() > 0 ? Current() : 50);
            _metres.LostKeyboardFocus += (_, __) => CommitText();
            _metres.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) CommitText(); };
            // Dragging writes at once (the in-game sphere follows); letting go tells the card.
            _slider.ValueChanged += (_, __) =>
            {
                if (_sync) return;
                Write((int)_slider.Value);
            };
            _slider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_, __) => Committed?.Invoke(this, EventArgs.Empty)));

            Loaded += (_, __) => { Show(); _timer.Start(); };
            Unloaded += (_, __) => _timer.Stop();
            _timer.Tick += (_, __) => ShowLive();
        }

        private int Current() => GotoRanges.Get(_kind, _index);

        private void Write(int metres)
        {
            if (!GotoRanges.Available(_kind) || _index < 0)
                return;
            GotoRanges.Set(_kind, _index, metres);
            Show();
        }

        private void Commit(int metres)
        {
            Write(metres);
            Committed?.Invoke(this, EventArgs.Empty);
        }

        private void CommitText()
        {
            if (_sync)
                return;
            string text = _metres.Text.Trim();
            if (text.Length == 0)
                Commit(0);
            else if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v != Current())
                Commit(v);
        }

        private void Show()
        {
            int metres = Current();
            _sync = true;
            try
            {
                _off.IsChecked = metres <= 0;
                _on.IsChecked = metres > 0;
                if (!_metres.IsKeyboardFocusWithin)
                    _metres.Text = metres > 0 ? metres.ToString(CultureInfo.InvariantCulture) : "";
                if (!_slider.IsMouseCaptureWithin)
                    _slider.Value = Math.Min(GotoRanges.MenuMax, Math.Max(_slider.Minimum, metres));
            }
            finally { _sync = false; }
            _edit.Visibility = metres > 0 ? Visibility.Visible : Visibility.Collapsed;
            _warn.Visibility = metres > 0 && !_leave && _kind == Rules.Kind.Vehicle && GotoRanges.InVehicleRule(_team, _rule) ? Visibility.Visible : Visibility.Collapsed;
            ShowLive();
        }

        // Ring on the map, your position, and whether the rule would count where you stand.
        private void ShowLive()
        {
            int metres = Current();
            var target = GotoRanges.Position(_kind, _index);
            var me = GotoRanges.PlayerPosition();
            _map.Visibility = target == null ? Visibility.Collapsed : Visibility.Visible;
            if (target != null)
            {
                var markers = new List<JobMap.Marker>();
                var bands = new List<JobMap.Band>();
                double frame = Math.Max(15, metres * 1.2);
                var accent = MainWindow.ThemeBrush("AccentBrush");
                var none = Brushes.Transparent;
                if (metres > 0)
                {
                    var c = (accent as SolidColorBrush)?.Color ?? Colors.SteelBlue;
                    bands.Add(new JobMap.Band(target.Value.X, target.Value.Y, target.Value.X + 0.01, target.Value.Y, metres * 2,
                        new SolidColorBrush(Color.FromArgb(0x70, c.R, c.G, c.B)), round: true));
                }
                markers.Add(new JobMap.Marker(target.Value.X - frame, target.Value.Y - frame, none, 0));
                markers.Add(new JobMap.Marker(target.Value.X + frame, target.Value.Y + frame, none, 0));
                markers.Add(new JobMap.Marker(target.Value.X, target.Value.Y, accent, 10, T("gr_map_entity", "This entity")));
                if (me != null && Vector3.Distance(me.Value, target.Value) <= frame * 1.5)
                    markers.Add(new JobMap.Marker(me.Value.X, me.Value.Y, MainWindow.ThemeBrush(metres > 0 && Inside(me.Value, target.Value, metres) != _leave ? "OkBrush" : "MutedTextBrush"), 8, T("gr_map_you", "You")));
                _map.SetBands(bands);
                _map.SetMarkers(markers);
            }

            if (metres <= 0 || target == null || me == null)
            {
                _live.Visibility = Visibility.Collapsed;
                return;
            }
            float d = Vector3.Distance(me.Value, target.Value);
            bool inside = d <= metres;
            bool counts = _leave ? !inside : inside;
            _live.Visibility = Visibility.Visible;
            _live.Text = "● " + string.Format(CultureInfo.CurrentCulture, _leave
                ? (counts ? T("gr_live_left", "You are {0:0} m away: far enough, the rule would count as left.") : T("gr_live_still", "You are {0:0} m away: still inside the range."))
                : (counts ? T("gr_live_in", "You are {0:0} m away: in range, the rule would count as reached.") : T("gr_live_out", "You are {0:0} m away: out of range.")), d);
            _live.SetResourceReference(TextBlock.ForegroundProperty, counts ? "OkBrush" : "MutedTextBrush");
        }

        private static bool Inside(Vector3 me, Vector3 target, int metres) => Vector3.Distance(me, target) <= metres;
    }
}
