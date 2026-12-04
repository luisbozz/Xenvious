using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Xenvious
{
    /// <summary>
    /// A 0-360° slider for a page's heading box. It only sets the box's text, so the page's own
    /// TextChanged handler writes the game on every step (live while dragging); the slider follows
    /// the box when the page loads another entity. Negative headings (-180..180) show as 180..360.
    /// </summary>
    public class HeadingSlider : DockPanel
    {
        private readonly Slider _slider = new Slider { Minimum = 0, Maximum = 360, SmallChange = 1, LargeChange = 15, VerticalAlignment = VerticalAlignment.Center };
        private TextBox _box;
        private bool _sync;

        /// <summary>True while a slider drag writes its box, so live moves can tell it from a page loading another entity.</summary>
        public static bool Writing { get; private set; }

        /// <summary>
        /// Turns the heading field into "Heading · 135°" with a slider and the box beside it. The
        /// box moves into the slider row; its old label is hidden.
        /// </summary>
        public static HeadingSlider Attach(TextBox box, Action refresh = null)
        {
            var slider = new HeadingSlider { _box = box, _refresh = refresh, Margin = new Thickness(0, 0, 0, 10) };
            var home = box.Parent as Panel;
            int at = home?.Children.IndexOf(box) ?? -1;
            if (home != null && at > 0 && home.Children[at - 1] is TextBlock oldLabel)
                oldLabel.Visibility = Visibility.Collapsed;

            // Where the slider goes: after the row the box sits in (past its grid cells). Taken
            // before the box moves into the slider, or the slider would end up inside itself.
            FrameworkElement row = box;
            while (row.Parent is Grid || row.Parent is StackPanel cell && cell.Children.Count <= 2 && cell.Parent is Grid)
                row = (FrameworkElement)row.Parent;
            var target = row == box ? home : row.Parent as Panel;
            int index = row == box ? at : target?.Children.IndexOf(row) + 1 ?? -1;
            home?.Children.Remove(box);
            if (home is StackPanel c && c.Parent is Grid grid && c.Children.Cast<UIElement>().All(e => e.Visibility != Visibility.Visible))
            {
                c.Visibility = Visibility.Collapsed;
                // The field that shared the row (e.g. model variation) takes the whole width.
                var rest = grid.Children.OfType<FrameworkElement>().Where(e => e != c && e.Visibility == Visibility.Visible).ToList();
                if (rest.Count == 1)
                {
                    Grid.SetColumn(rest[0], 0);
                    Grid.SetColumnSpan(rest[0], Math.Max(1, grid.ColumnDefinitions.Count));
                }
            }
            slider.Build();
            if (target != null && index >= 0)
                target.Children.Insert(Math.Min(index, target.Children.Count), slider);
            return slider;
        }

        private readonly TextBlock _label = new TextBlock();
        private bool _inline;

        /// <summary>One row like a compact placement row: the plain name in front (<paramref name="labelWidth"/> wide), slider, box with the degrees.</summary>
        public void Inline(double labelWidth)
        {
            _inline = true;
            DockPanel.SetDock(_label, Dock.Left);
            _label.Width = labelWidth;
            _label.Margin = new Thickness(0, 0, 8, 0);
            _label.VerticalAlignment = VerticalAlignment.Center;
            Margin = new Thickness(0, 0, 0, 8);
            ShowLabel(_slider.Value);
        }
        private Action _refresh;
        // Pages whose entity Xenvious moves in place (EntityMover) show every step live; the
        // refresh then only rebuilds when that did not work. A rebuild on every step would run
        // constantly, so it waits until the slider rests for a moment or the thumb is let go.
        private readonly System.Windows.Threading.DispatcherTimer _settle = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };

        private void Build()
        {
            _label.SetResourceReference(StyleProperty, "FieldLabel");
            DockPanel.SetDock(_label, Dock.Top);
            Children.Add(_label);
            // Same as the zone sliders: plain app slider, the box beside it with its unit.
            _box.Width = 76;
            _box.Tag = "°";
            _box.Margin = new Thickness(10, 0, 0, 0);
            DockPanel.SetDock(_box, Dock.Right);
            Children.Add(_box);
            _slider.VerticalAlignment = VerticalAlignment.Center;
            Children.Add(_slider);

            _settle.Tick += (_, __) => { _settle.Stop(); _refresh?.Invoke(); };
            _slider.AddHandler(System.Windows.Controls.Primitives.Thumb.DragCompletedEvent,
                new System.Windows.Controls.Primitives.DragCompletedEventHandler((_, __) => { if (_settle.IsEnabled) { _settle.Stop(); _refresh?.Invoke(); } }));
            _slider.ValueChanged += (_, __) =>
            {
                ShowLabel(_slider.Value);
                if (_sync || !_box.IsEnabled)
                    return;
                string text = Math.Round(_slider.Value, 1).ToString(CultureInfo.CurrentCulture);
                if (_box.Text != text)
                {
                    Writing = true;
                    try { _box.Text = text; }
                    finally { Writing = false; }
                }
                _settle.Stop();
                _settle.Start();
            };
            _box.TextChanged += (_, __) => FromBox();
            _slider.IsEnabled = _box.IsEnabled;
            _box.IsEnabledChanged += (_, __) => _slider.IsEnabled = _box.IsEnabled;
            FromBox();
            ShowLabel(_slider.Value);
        }

        private void ShowLabel(double v) => _label.Text = (MainWindow.Instance?.TranslateOr("heading", "Heading") ?? "Heading")
            + (_inline ? "" : " · " + Math.Round(v).ToString(CultureInfo.CurrentCulture) + "°");

        private void FromBox()
        {
            if (!float.TryParse(_box.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out float v)
                && !float.TryParse(_box.Text?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                return;
            v %= 360;
            if (v < 0) v += 360;
            _sync = true;
            _slider.Value = v;
            _sync = false;
        }
    }
}
