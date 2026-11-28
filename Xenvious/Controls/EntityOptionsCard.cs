using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Xenvious
{
    /// <summary>
    /// Base of the entity pages' option cards (props, dynamic props): a DashCard whose rows are
    /// built from the game for the selected entry, rebuilt only when the shown values change and
    /// the card has no focus. Editors write only on user input (Click, typed text), never when
    /// the card is filled, so showing an entry does not write it back.
    /// </summary>
    public abstract class EntityOptionsCard : Border
    {
        protected readonly StackPanel _body = new StackPanel { Margin = new Thickness(14, 12, 14, 6) };
        private Func<int> _index = () => -1;
        private string _shown;
        protected bool _loading;

        protected EntityOptionsCard(string titleKey, string titleFallback)
        {
            SetResourceReference(StyleProperty, "DashCard");
            var title = new TextBlock { Text = T(titleKey, titleFallback) };
            title.SetResourceReference(StyleProperty, "DashCardTitle");
            var header = new Border { Child = title };
            header.SetResourceReference(StyleProperty, "DashCardHeader");
            var dock = new DockPanel();
            DockPanel.SetDock(header, Dock.Top);
            dock.Children.Add(header);
            dock.Children.Add(_body);
            Child = dock;
        }

        /// <summary>Stride of one entry.</summary>
        protected abstract long Next { get; }
        /// <summary>Global with the number of entries.</summary>
        protected abstract long CountGlobal { get; }
        /// <summary>The values the rows show, to rebuild only when one changes.</summary>
        protected abstract string State(int i);
        protected abstract void Build(int i);

        public void Bind(Func<int> index) => _index = index;

        /// <summary>Whether entry i exists; job-wide cards (one entry) override it.</summary>
        protected virtual bool HasEntry(int i) => CountGlobal != 0 && i >= 0 && i < new Global(CountGlobal).Get<int>();

        protected static string T(string key, string fallback) => MainWindow.Instance?.TranslateOr(key, fallback) ?? fallback;

        public void Refresh(bool force = false)
        {
            int i = _index();
            bool ready = Ready && HasEntry(i);
            IsEnabled = ready;
            if (!ready)
            {
                _shown = null;
                _body.Children.Clear();
                return;
            }
            string state = i + "|" + State(i);
            if (!force && (state == _shown || IsKeyboardFocusWithin))
                return;
            _shown = state;
            _loading = true;
            try
            {
                _body.Children.Clear();
                Build(i);
            }
            finally { _loading = false; }
        }

        // ---- game access -------------------------------------------------------------------

        protected bool Ready => MainWindow.m != null && MainWindow.m.IsProcOpen && Next != 0;

        protected long At(long field, int i) => field + (long)i * Next;

        protected int GetInt(long field, int i) => field == 0 ? 0 : new Global(At(field, i)).Get<int>();
        protected float GetFloat(long field, int i) => field == 0 ? 0f : new Global(At(field, i)).Get<float>();

        protected void SetInt(long field, int i, int v)
        {
            if (!_loading && Ready && field != 0) new Global(At(field, i)).SetInt(v);
        }

        protected void SetFloat(long field, int i, float v)
        {
            if (!_loading && Ready && field != 0) new Global(At(field, i)).SetFloat(v);
        }

        protected bool Bit(long field, int i, int bit) => (GetInt(field, i) & (1 << bit)) != 0;

        protected void SetBit(long field, int i, int bit, bool on)
        {
            if (_loading || !Ready || field == 0) return;
            var g = new Global(At(field, i));
            int v = g.Get<int>();
            g.SetInt(on ? v | (1 << bit) : v & ~(1 << bit));
        }

        // ---- editors -----------------------------------------------------------------------

        protected void Group(string title)
        {
            var t = new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, _body.Children.Count == 0 ? 0 : 10, 0, 6) };
            t.SetResourceReference(TextBlock.ForegroundProperty, "TextColor");
            _body.Children.Add(t);
        }

        protected void BitRow(long field, int i, int bit, string label, string help) =>
            Row(label, Toggle(Bit(field, i, bit), on => SetBit(field, i, bit, on)), help);

        protected CheckBox Toggle(bool on, Action<bool> write)
        {
            var c = new CheckBox { IsChecked = on };
            c.SetResourceReference(StyleProperty, "FormToggle");
            c.Click += (_, __) => { if (!_loading) write(c.IsChecked == true); };
            return c;
        }

        protected TextBox IntBox(int value, Action<int> write)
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

        protected TextBox FloatBox(float value, Action<float> write)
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

        protected FrameworkElement Vec3(long field, int i)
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

        protected ComboBox Combo(IEnumerable<(int Value, string Text)> items, int current, Action<int> write)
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

        protected ComboBox TeamCombo(int current, bool allowAll, Action<int> write)
        {
            var items = new List<(int, string)>();
            if (allowAll) items.Add((-1, T("po_allteams", "All teams")));
            for (int t = 0; t < 4; t++) items.Add((t, T("dash_team", "Team") + " " + (t + 1)));
            return Combo(items, current, write);
        }

        // Rules 1-17 as small toggles; the controllers only check bits 0-16.
        protected FrameworkElement RuleBits(int value, Action<int> write)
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
        protected void Row(string label, FrameworkElement editor, string help)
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
