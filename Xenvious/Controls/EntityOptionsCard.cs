using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Xenvious
{
    /// <summary>
    /// The further options of an edit page's selected entry (props, vehicles, actors, zones ...),
    /// grouped by topic. This element itself stays invisible: each group becomes a folding
    /// SectionCard right after it in the page's card panel, extends a card the page already has
    /// (<see cref="Host"/>), or goes where the page puts it (<see cref="Place"/>, e.g. a tab of the
    /// actors' advanced card). Switches are chips, fields have their label above; options the
    /// job's mission controller does not read are hidden behind a note. The groups rebuild only
    /// when the shown values change and none of them has focus, and every editor writes only on
    /// user input, so showing an entry never writes it back.
    /// </summary>
    public abstract class EntityOptionsCard : FrameworkElement
    {
        /// <summary>
        /// Which jobs read an option (JSON key docs): all, only the classic mission controller
        /// (dlcrel below 2), only v3 (dlcrel 14 and up), any mission controller, only races.
        /// </summary>
        public enum Ctl { Any, V1, V3, Mission, Race }

        protected sealed class Section
        {
            public string Key, Title, Icon;
            public bool AutoOpen;
            /// <summary>Page controls moved into the group (kept across rebuilds).</summary>
            public readonly StackPanel Fixed = new StackPanel();
            public readonly StackPanel Body = new StackPanel();
            public FrameworkElement Frame;
            /// <summary>What Place got (a tab's content): a frame around Frame, so the tab switching and this card's hiding do not fight.</summary>
            public FrameworkElement Placed;
            public SectionCard Card;
            public Action Reveal;
            public bool Used;
            public readonly List<string> On = new List<string>();
            public int Hidden;
            public Ctl HiddenFor;
            public bool HiddenMixed;
            /// <summary>The group has options of one controller only, shown or not.</summary>
            public bool HasCtl;
            /// <summary>Text in front of the card summary (the moved page controls' state).</summary>
            public Func<string> SummaryPrefix;
        }

        /// <summary>Every options card, for the side list search.</summary>
        public static readonly List<EntityOptionsCard> All = new List<EntityOptionsCard>();

        private readonly Dictionary<string, Section> _sections = new Dictionary<string, Section>();
        private readonly List<Section> _order = new List<Section>();
        private readonly Dictionary<string, (Panel Panel, Action Reveal, bool Heading)> _hosts = new Dictionary<string, (Panel, Action, bool)>();
        private Section _cur;
        private WrapPanel _chips;
        private FrameworkElement _pending;
        private Func<int> _index = () => -1;
        private string _shown;
        private int _shownIndex = int.MinValue;
        private int _ownCards;
        private bool _mounted, _showAll, _refreshQueued;
        private int _rel = -1;
        private string _creator = "";
        protected bool _loading;

        /// <summary>After each refresh, per group: key, its content, the number of set options, whether it shows (option tabs).</summary>
        public Action<string, FrameworkElement, int, bool> SectionShown;

        /// <summary>Width of the own cards when the page puts them in a WrapPanel (NaN = the panel decides).</summary>
        public double CardWidth { get; set; } = double.NaN;

        /// <summary>Where a group without a host goes when the page has no card panel around this element: returns how to show it.</summary>
        public Func<string, string, FrameworkElement, Action> Place;

        protected EntityOptionsCard()
        {
            Visibility = Visibility.Collapsed;
            All.Add(this);
        }

        /// <summary>Stride of one entry.</summary>
        protected abstract long Next { get; }
        /// <summary>Global with the number of entries.</summary>
        protected abstract long CountGlobal { get; }
        /// <summary>The values the groups show, to rebuild only when one changes.</summary>
        protected abstract string State(int i);
        protected abstract void Build(int i);
        /// <summary>Creates the groups in their order before the first entry is shown, so they exist for the search and the page layout.</summary>
        protected virtual void Declare() { }

        /// <summary>Page name in the search results, e.g. "Vehicles".</summary>
        public Func<string> PagePath;
        /// <summary>Opens the page (the search, jumps from other pages).</summary>
        public Action OpenPage;

        public void Bind(Func<int> index) => _index = index;

        /// <summary>
        /// Group <paramref name="key"/> extends <paramref name="panel"/> (a card or tab the page already
        /// has) instead of getting a card of its own; <paramref name="heading"/> puts its title above it.
        /// </summary>
        public void Host(string key, Panel panel, Action reveal = null, bool heading = false) => _hosts[key] = (panel, reveal, heading);

        /// <summary>Moves a page control into group <paramref name="key"/>, above the group's own options.</summary>
        public void AddFixed(string key, FrameworkElement element, Func<string> summary = null)
        {
            Mount();
            if (!_sections.TryGetValue(key, out var s))
                return;
            if (element.Parent is Panel p) p.Children.Remove(element);
            else if (element.Parent is ContentControl cc) cc.Content = null;
            else if (element.Parent is Decorator d) d.Child = null;
            s.Fixed.Children.Add(element);
            if (summary != null)
                s.SummaryPrefix = summary;
        }

        /// <summary>Whether entry i exists; job-wide cards (one entry) override it.</summary>
        protected virtual bool HasEntry(int i) => CountGlobal != 0 && i >= 0 && i < new Global(CountGlobal).Get<int>();

        protected static string T(string key, string fallback) => MainWindow.Instance?.TranslateOr(key, fallback) ?? fallback;

        /// <summary>Creates the declared groups (once).</summary>
        public void Mount()
        {
            if (_mounted)
                return;
            _mounted = true;
            Declare();
        }

        /// <summary>Titles to find in the search: (text, group key). Groups by default.</summary>
        public virtual IEnumerable<(string Title, string Key)> SearchItems()
        {
            Mount();
            return _order.Select(s => (T(s.Key, s.Title), s.Key)).ToList();
        }

        /// <summary>Whether group <paramref name="key"/> opens by itself when it shows (model groups).</summary>
        public bool AutoOpens(string key) => _sections.TryGetValue(key, out var s) && s.AutoOpen;

        public string SectionTitle(string key) => _sections.TryGetValue(key, out var s) ? T(s.Key, s.Title) : "";

        /// <summary>Opens group <paramref name="key"/> (unfolds its card, picks its tab) and returns what to flash.</summary>
        public FrameworkElement Reveal(string key)
        {
            if (!_sections.TryGetValue(key, out var s) || s.Frame == null)
                return null;
            s.Reveal?.Invoke();
            return s.Card ?? s.Frame;
        }

        public void Refresh(bool force = false)
        {
            Mount();
            int i = _index();
            if (!(Ready && HasEntry(i)))
            {
                _shown = null;
                _shownIndex = int.MinValue;
                foreach (var s in _order)
                {
                    if (s.Frame != null) s.Frame.Visibility = Visibility.Collapsed;
                    if (s.Card == null && s.Frame != null) SectionShown?.Invoke(s.Key, s.Placed ?? s.Frame, 0, false);
                }
                return;
            }
            _rel = WeaponPickups.ControllerRelease();
            _creator = GTA.CurrentCreatorName() ?? "";
            string state = i + "|" + _rel + "|" + _creator + "|" + _showAll + "|" + State(i);
            if (!force && (state == _shown || _order.Any(s => s.Body.IsKeyboardFocusWithin)))
                return;
            bool newEntry = i != _shownIndex;
            _shownIndex = i;
            _shown = state;
            _loading = true;
            try
            {
                foreach (var s in _order)
                {
                    s.Used = false;
                    s.On.Clear();
                    s.Hidden = 0;
                    s.HiddenMixed = false;
                    s.HasCtl = false;
                    s.Body.Children.Clear();
                }
                _cur = null;
                _chips = null;
                _pending = null;
                Build(i);
                FlushPending();
                foreach (var s in _order)
                    Finish(s, newEntry);
            }
            finally { _loading = false; }
        }

        // Rebuild after a write, once the click or selection is done.
        protected void RefreshSoon()
        {
            if (_refreshQueued)
                return;
            _refreshQueued = true;
            Dispatcher.BeginInvoke(new Action(() => { _refreshQueued = false; Refresh(true); }), DispatcherPriority.Background);
        }

        /// <summary>Writes the card summaries again (after a moved page control changed).</summary>
        public void RefreshSummaries()
        {
            foreach (var s in _order)
                if (s.Card != null && s.Card.Visibility == Visibility.Visible)
                    Summarise(s);
        }

        private void Summarise(Section s)
        {
            string prefix = s.SummaryPrefix?.Invoke();
            string on = s.On.Count == 0 ? null
                : string.Join(", ", s.On.Take(3)) + (s.On.Count > 3 ? " +" + (s.On.Count - 3).ToString(CultureInfo.CurrentCulture) : "");
            s.Card.Summary = string.IsNullOrEmpty(prefix) ? on ?? T("po_sum_default", "default") : on == null ? prefix : prefix + " · " + on;
        }

        private void Finish(Section s, bool newEntry)
        {
            if (s.Hidden > 0 || (_showAll && s.HasCtl))
                AddControllerNote(s);
            bool visible = s.Used && (s.Body.Children.Count > 0 || s.Fixed.Children.Count > 0);
            if (s.Frame != null)
                s.Frame.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (s.Card == null && s.Frame != null)
                SectionShown?.Invoke(s.Key, s.Placed ?? s.Frame, s.On.Count, visible);
            if (s.Card == null || !visible)
                return;
            s.Card.Title = T(s.Key, s.Title);
            Summarise(s);
            // Another entry: open the groups where something is set, close the rest; for the same entry the user's choice holds.
            if (newEntry)
                s.Card.IsExpanded = s.AutoOpen || s.On.Count > 0;
        }

        // ---- groups ------------------------------------------------------------------------

        /// <summary>Declares (or finds) group <paramref name="key"/>; <paramref name="autoOpen"/> unfolds it for every entry (model-specific groups).</summary>
        protected Section Ensure(string key, string fallback, string icon = null, bool autoOpen = false)
        {
            if (_sections.TryGetValue(key, out var s))
                return s;
            s = new Section { Key = key, Title = fallback, Icon = icon ?? OptionIcons.More, AutoOpen = autoOpen };
            _sections[key] = s;
            _order.Add(s);
            var content = new StackPanel();
            content.Children.Add(s.Fixed);
            content.Children.Add(s.Body);
            string title = T(key, fallback);
            if (_hosts.TryGetValue(key, out var host))
            {
                content.Margin = new Thickness(0, host.Panel.Children.Count > 0 ? 12 : 0, 0, 0);
                if (host.Heading)
                {
                    var head = new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
                    head.SetResourceReference(TextBlock.ForegroundProperty, "TextColor");
                    content.Children.Insert(0, head);
                }
                host.Panel.Children.Add(content);
                s.Frame = content;
                s.Reveal = () =>
                {
                    host.Reveal?.Invoke();
                    for (DependencyObject at = host.Panel; at != null; at = LogicalTreeHelper.GetParent(at))
                        if (at is SectionCard card) card.IsExpanded = true;
                    content.BringIntoView();
                };
            }
            else if (Place != null)
            {
                s.Frame = content;
                s.Placed = new Border { Child = content };
                s.Reveal = Place(key, title, s.Placed);
            }
            else if (Parent is Panel panel)
            {
                var card = new SectionCard
                {
                    Style = (Style)MainWindow.Instance.FindResource(typeof(SectionCard)),
                    Title = title,
                    Icon = Geometry.Parse(s.Icon),
                    CanCollapse = true,
                    IsExpanded = false,
                    Content = content,
                    Visibility = Visibility.Collapsed,
                };
                if (!double.IsNaN(CardWidth))
                {
                    card.Width = CardWidth;
                    card.Margin = new Thickness(0, 0, 12, 12);
                    card.VerticalAlignment = VerticalAlignment.Top;
                }
                panel.Children.Insert(panel.Children.IndexOf(this) + 1 + _ownCards++, card);
                s.Frame = card;
                s.Card = card;
                s.Reveal = () => { card.IsExpanded = true; card.BringIntoView(); };
            }
            if (s.Frame != null)
                s.Frame.Visibility = Visibility.Collapsed;
            return s;
        }

        /// <summary>Starts writing into group <paramref name="key"/>.</summary>
        protected void Group(string key, string fallback, string icon = null, bool autoOpen = false)
        {
            FlushPending();
            _chips = null;
            _cur = Ensure(key, fallback, icon, autoOpen);
            _cur.Used = true;
        }

        /// <summary>A small heading inside the current group.</summary>
        protected void Sub(string text)
        {
            FlushPending();
            _chips = null;
            var t = new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, _cur.Body.Children.Count == 0 ? 0 : 8, 0, 6) };
            t.SetResourceReference(TextBlock.ForegroundProperty, "TextColor");
            Add(t);
        }

        /// <summary>A grey line inside the current group.</summary>
        protected void Note(string text)
        {
            FlushPending();
            _chips = null;
            Add(Faint(text, new Thickness(0, 0, 0, 8)));
        }

        /// <summary>A page-made element in the current group (an editor the helpers here do not cover).</summary>
        protected void AddElement(UIElement e)
        {
            FlushPending();
            _chips = null;
            Add(e);
        }

        /// <summary>Counts <paramref name="text"/> as set in the current group's card summary.</summary>
        protected void MarkSet(string text) => _cur?.On.Add(text);

        /// <summary>A chip for page-made editors (same look and refresh as the option chips).</summary>
        protected CheckBox MakeChip(string label, bool on, Action<bool> write, string tip = null) => ChipToggle(label, on, write, tip);

        private void Add(UIElement e)
        {
            if (_cur == null)
                Group("po_g_more", "More");
            _cur.Body.Children.Add(e);
        }

        // ---- the job's controller ----------------------------------------------------------

        private bool MissionCreator => _creator != "fm_race_creator" && _creator != "fm_deathmatch_creator" && _creator != "fm_survival_creator";

        /// <summary>The creator script that runs (fm_race_creator ...), read at each refresh.</summary>
        protected string Creator => _creator;

        protected bool Fits(Ctl c)
        {
            if (c == Ctl.Any || _showAll)
                return true;
            if (c == Ctl.Race)
                return _creator == "fm_race_creator" || _creator == "";
            if (!MissionCreator)
                return false;
            return c == Ctl.Mission || _rel < 0 || (c == Ctl.V3 ? _rel >= 14 : _rel < 2);
        }

        private bool Skip(Ctl c)
        {
            if (_cur == null)
                Group("po_g_more", "More");
            if (c != Ctl.Any)
                _cur.HasCtl = true;
            if (Fits(c))
                return false;
            if (_cur.Hidden > 0 && _cur.HiddenFor != c)
                _cur.HiddenMixed = true;
            _cur.Hidden++;
            _cur.HiddenFor = c;
            return true;
        }

        private static string CtlTip(Ctl c) =>
            c == Ctl.V3 ? T("po_v3", "Mission controller v3 only.") : c == Ctl.V1 ? T("po_v1", "Oldest mission controller only.")
            : c == Ctl.Race ? T("po_race", "Races only.") : c == Ctl.Mission ? T("po_missions", "Missions only.") : null;

        private static string Tip(string help, Ctl c)
        {
            string tip = CtlTip(c);
            return help == null ? tip : tip == null ? help : help + "\n" + tip;
        }

        private void AddControllerNote(Section s)
        {
            string text;
            if (_showAll)
                text = T("po_ctl_shown", "Options for other mission controllers are shown too.");
            else if (!s.HiddenMixed && s.HiddenFor == Ctl.Race)
                text = string.Format(CultureInfo.CurrentCulture, T("po_ctl_races", "{0} more options only work in races."), s.Hidden);
            else if (!MissionCreator)
                text = string.Format(CultureInfo.CurrentCulture, T("po_ctl_missions", "{0} more options only work in missions."), s.Hidden);
            else if (s.HiddenMixed)
                text = string.Format(CultureInfo.CurrentCulture, T("po_ctl_mixed", "{0} more options do not work with this job's mission controller (dlcrel {1})."), s.Hidden, _rel);
            else if (s.HiddenFor == Ctl.V3)
                text = string.Format(CultureInfo.CurrentCulture, T("po_ctl_v3", "{0} more options only work with the mission controller v3 (dlcrel 14 or higher). This job has dlcrel {1}."), s.Hidden, _rel);
            else
                text = string.Format(CultureInfo.CurrentCulture, T("po_ctl_v1", "{0} more options only work with the classic mission controller (dlcrel below 2). This job has dlcrel {1}."), s.Hidden, _rel);
            var row = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            var t = Faint(text, new Thickness(0, 0, 8, 0));
            t.FontSize = 11.5;
            row.Children.Add(t);
            row.Children.Add(LinkButton(_showAll ? T("po_ctl_hide", "Hide again") : T("po_ctl_show", "Show anyway"), () => { _showAll = !_showAll; Refresh(true); }, false));
            s.Body.Children.Add(row);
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

        // ---- switches ----------------------------------------------------------------------

        /// <summary>A switch as a chip; chips of a group flow in rows.</summary>
        protected void Chip(string label, bool on, Action<bool> write, string help = null, Ctl ctl = Ctl.Any)
        {
            if (Skip(ctl))
                return;
            FlushPending();
            if (_chips == null)
            {
                _chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
                Add(_chips);
            }
            _chips.Children.Add(ChipToggle(label, on, write, Tip(help, ctl)));
            if (on)
                _cur.On.Add(label);
        }

        protected void BitRow(long field, int i, int bit, string label, string help = null, Ctl ctl = Ctl.Any)
        {
            if (field != 0)
                Chip(label, Bit(field, i, bit), on => SetBit(field, i, bit, on), help, ctl);
        }

        private CheckBox ChipToggle(string label, bool on, Action<bool> write, string tip, int team = -1)
        {
            var c = new CheckBox { Content = label, IsChecked = on, Focusable = false, ToolTip = tip };
            c.SetResourceReference(StyleProperty, "ChipToggle");
            if (team >= 0)
            {
                // Team chips light up in the team's colour.
                if (MainWindow.Instance?.TryFindResource("TeamBrush" + (team + 1)) is Brush b)
                    c.Resources["AccentBrush"] = b;
            }
            c.Click += (_, __) =>
            {
                if (_loading) return;
                write(c.IsChecked == true);
                RefreshSoon();
            };
            return c;
        }

        /// <summary>One bit per team (<paramref name="bits"/>[team]) as team-coloured chips, for the teams the job has.</summary>
        protected void TeamChips(long field, int i, int[] bits, string label, string help = null, Ctl ctl = Ctl.Any)
        {
            if (field == 0 || Skip(ctl))
                return;
            var row = new WrapPanel();
            int teams = Rules.Teams();
            teams = teams <= 0 ? 4 : Math.Min(teams, bits.Length);
            var on = new List<string>();
            for (int t = 0; t < teams; t++)
            {
                int bit = bits[t];
                bool set = Bit(field, i, bit);
                string name = T("dash_team", "Team") + " " + (t + 1).ToString(CultureInfo.CurrentCulture);
                if (set) on.Add(name);
                row.Children.Add(ChipToggle(name, set, v => SetBit(field, i, bit, v), null, t));
            }
            Field(label, row, Tip(help, ctl), wide: true);
            if (on.Count > 0)
                _cur.On.Add(label + " (" + string.Join(", ", on) + ")");
        }

        /// <summary>
        /// Bits as small number chips: by default rules 1-17 (the controllers only check bits 0-16);
        /// <paramref name="count"/> and <paramref name="first"/> for other lists (aggro indexes 0-9).
        /// </summary>
        protected FrameworkElement RuleBits(int value, Action<int> write, int count = 17, int first = 1)
        {
            var panel = new WrapPanel();
            int bits = value;
            for (int r = 0; r < count; r++)
            {
                int bit = r;
                string number = (r + first).ToString(CultureInfo.CurrentCulture);
                var c = ChipToggle(number, (bits & (1 << r)) != 0, on =>
                {
                    bits = on ? bits | (1 << bit) : bits & ~(1 << bit);
                    write(bits);
                }, first == 1 && count == 17 ? T("po_rule", "Rule") + " " + number : null);
                c.Margin = new Thickness(0, 0, 4, 4);
                panel.Children.Add(c);
            }
            return panel;
        }

        // ---- fields ------------------------------------------------------------------------

        /// <summary>
        /// A field with its label above. Short fields without help share a row with the next one;
        /// help goes under the field. <paramref name="active"/>: the value differs from the default,
        /// so it counts in the card summary.
        /// </summary>
        protected void Row(string label, FrameworkElement editor, string help = null, Ctl ctl = Ctl.Any, bool active = false, bool wide = false)
        {
            if (Skip(ctl))
                return;
            Field(label, editor, Tip(help, ctl), wide || help != null, help != null);
            if (active)
                _cur.On.Add(label);
        }

        private void Field(string label, FrameworkElement editor, string tip, bool wide, bool showHelp = true)
        {
            _chips = null;
            var cell = new StackPanel();
            var l = new TextBlock { Text = label, ToolTip = label };
            l.SetResourceReference(StyleProperty, "FieldLabel");
            cell.Children.Add(l);
            editor.HorizontalAlignment = HorizontalAlignment.Stretch;
            if (tip != null && editor.ToolTip == null)
                editor.ToolTip = tip;
            cell.Children.Add(editor);
            if (tip != null && showHelp)
                cell.Children.Add(Faint(tip, new Thickness(0, 4, 0, 0)));
            if (!wide)
            {
                if (_pending == null)
                {
                    _pending = cell;
                    return;
                }
                var grid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                grid.Children.Add(_pending);
                Grid.SetColumn(cell, 2);
                grid.Children.Add(cell);
                _pending = null;
                Add(grid);
                return;
            }
            FlushPending();
            cell.Margin = new Thickness(0, 0, 0, 10);
            Add(cell);
        }

        private void FlushPending()
        {
            if (_pending == null)
                return;
            var cell = _pending;
            _pending = null;
            // Alone on its row: half width, like the paired fields above and below.
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.Children.Add(cell);
            Add(grid);
        }

        protected TextBox IntBox(int value, Action<int> write)
        {
            var box = new TextBox { Height = 30, Text = value.ToString(CultureInfo.InvariantCulture) };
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
            var box = new TextBox { Height = 30, Text = value.ToString(CultureInfo.CurrentCulture) };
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

        /// <summary>X, Y and Z (three floats from <paramref name="field"/> on) in one row, as on the placement cards.</summary>
        protected FrameworkElement Vec3(long field, int i)
        {
            var row = new Grid();
            for (int a = 0; a < 3; a++)
            {
                row.ColumnDefinitions.Add(new ColumnDefinition());
                if (a < 2) row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
                long f = field + a;
                var cell = new StackPanel();
                var axis = new TextBlock { Text = "XYZ"[a].ToString() };
                axis.SetResourceReference(StyleProperty, "FieldAxis");
                cell.Children.Add(axis);
                cell.Children.Add(FloatBox(GetFloat(f, i), v => SetFloat(f, i, v)));
                Grid.SetColumn(cell, a * 2);
                row.Children.Add(cell);
            }
            return row;
        }

        /// <summary>A dropdown; a value that is not in the list shows as a number. Writing rebuilds, so options that depend on it follow.</summary>
        protected ComboBox Combo(IEnumerable<(int Value, string Text)> items, int current, Action<int> write)
        {
            var box = new ComboBox { Height = 30 };
            foreach (var (v, text) in items)
                box.Items.Add(new ComboBoxItem { Content = text, Tag = v });
            var hit = box.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (int)x.Tag == current);
            if (hit == null)
            {
                hit = new ComboBoxItem { Content = current.ToString(CultureInfo.InvariantCulture), Tag = current };
                box.Items.Add(hit);
            }
            box.SelectedItem = hit;
            box.SelectionChanged += (_, __) =>
            {
                if (_loading || !(box.SelectedItem is ComboBoxItem it)) return;
                write((int)it.Tag);
                RefreshSoon();
            };
            return box;
        }

        protected ComboBox TeamCombo(int current, bool allowAll, Action<int> write)
        {
            var items = new List<(int, string)>();
            if (allowAll) items.Add((-1, T("po_allteams", "All teams")));
            for (int t = 0; t < 4; t++) items.Add((t, T("dash_team", "Team") + " " + (t + 1)));
            return Combo(items, current, write);
        }

        /// <summary>The creator's blip colours (PMC_BLC_*, 0 = default); <paramref name="team"/> adds -2 = team colour.</summary>
        protected static IEnumerable<(int, string)> BlipColours(bool team)
        {
            if (team) yield return (-2, T("po_bc_team", "Team colour"));
            for (int c = 0; c <= 10; c++)
                yield return (c, RuleOptions.GameText("PMC_BLC_" + c.ToString(CultureInfo.InvariantCulture), c == 0 ? "Default" : c.ToString(CultureInfo.CurrentCulture)));
        }

        // ---- links to other places ---------------------------------------------------------

        /// <summary>A Mission Flag field (-1 = off): dropdown, a jump to the flag overview, and where else the flag is used.</summary>
        protected void FlagRow(long field, int i, string label, string help = null, Ctl ctl = Ctl.Any, string offText = null)
        {
            if (field == 0 || Skip(ctl))
                return;
            int v = GetInt(field, i);
            var items = new List<(int, string)> { (-1, offText ?? RuleOptions.GameText("PMC_SEL_OFF", T("po_flag_off", "Off"))) };
            for (int f = 0; f < RuleOptions.FlagCount; f++)
                items.Add((f, RuleOptions.FlagName(f)));
            var box = Combo(items, v, nv => SetInt(field, i, nv));
            var row = new DockPanel();
            var jump = JumpButton(T("po_flag_jump", "Rules › Mission Flags: where every flag is switched and waited for"), () => MainWindow.Instance?.OpenRuleGroup("flags"));
            DockPanel.SetDock(jump, Dock.Right);
            row.Children.Add(jump);
            row.Children.Add(box);
            string uses = v >= 0 ? MissionFlagUses.Describe(v, T) : null;
            string text = uses == null ? help : help == null ? uses : help + "\n" + uses;
            Field(label, row, Tip(text, ctl), true);
            if (v >= 0)
                _cur.On.Add(label + ": " + RuleOptions.FlagName(v));
        }

        /// <summary>The entity a zone or prop is linked to: type and index dropdowns and a jump to it.</summary>
        protected void LinkRow(long typeField, long indexField, int i, string label, (int Type, string Key, string Fallback)[] types, string help = null, Ctl ctl = Ctl.Any)
        {
            if (typeField == 0 || indexField == 0 || Skip(ctl))
                return;
            int type = GetInt(typeField, i), index = GetInt(indexField, i);
            var typeBox = Combo(types.Select(t => (t.Type, T(t.Key, t.Fallback))), type, v =>
            {
                SetInt(typeField, i, v);
                SetInt(indexField, i, v == 0 ? -1 : 0);
            });
            Field(label, typeBox, Tip(help, ctl), true, help != null);
            if (type == 0)
                return;
            var (count, kind, kindFallback) = LinkTargets(type);
            FrameworkElement indexBox;
            if (count > 0)
            {
                var names = new List<(int, string)> { (-1, T("po_link_none", "None")) };
                for (int n = 0; n < count; n++)
                    names.Add((n, type == 5 ? T("dash_team", "Team") + " " + (n + 1) : T(kind, kindFallback) + " " + (n + 1).ToString(CultureInfo.CurrentCulture)));
                indexBox = Combo(names, index, v => SetInt(indexField, i, v));
            }
            else
                indexBox = IntBox(index, v => SetInt(indexField, i, v));
            var row = new DockPanel();
            if (index >= 0 && (type == ExtraObjectives.TypePed || type == ExtraObjectives.TypeVehicle || type == ExtraObjectives.TypeObject))
            {
                var jump = JumpButton(T("po_link_open", "Open it on its page"), () => MainWindow.Instance?.OpenEntity(type, index));
                DockPanel.SetDock(jump, Dock.Right);
                row.Children.Add(jump);
            }
            row.Children.Add(indexBox);
            Field(T("po_link_which", "Which one"), row, null, true);
            string name = (typeBox.SelectedItem as ComboBoxItem)?.Content as string;
            _cur.On.Add(label + ": " + name + (index >= 0 ? " " + (index + 1).ToString(CultureInfo.CurrentCulture) : ""));
        }

        // How many entries of a linked type the job has (ciENTITY_TYPE_*); 0 = unknown, a number box instead.
        private static (int Count, string Key, string Fallback) LinkTargets(int type)
        {
            int Count(long number) => number == 0 ? 0 : Math.Max(0, Math.Min(new Global(number).Get<int>(), 300));
            switch (type)
            {
                case 1: return (Count(GTA.Offsets.Editor.Actor.number), "eo_k_ped", "Actor");
                case 2: return (Count(GTA.Offsets.Editor.Vehicle.number), "eo_k_veh", "Vehicle");
                case 3: return (Count(GTA.Offsets.Editor.Objects.number), "eo_k_obj", "Object");
                case 5: return (4, "dash_team", "Team");
                case 7: return (Count(GTA.Offsets.Editor.Zones.number), "rl_k_zone", "Zone");
                case 11: return (Count(GTA.Offsets.Editor.Props.number), "rl_k_prop", "Prop");
                case 12: return (Count(GTA.Offsets.Editor.DProps.number), "rl_k_dprop", "Dynamic prop");
                case 18: return (3, "po_link_train", "Train");
                default: return (0, null, null);
            }
        }

        /// <summary>The square button next to a field that opens another page.</summary>
        protected Button JumpButton(string tip, Action go)
        {
            var icon = new Path { Data = Geometry.Parse("M5,3 H1 V11 H9 V7 M7,1 H11 V5 M11,1 L5,7"), StrokeThickness = 1.5, Width = 12, Height = 12, Stretch = Stretch.Uniform,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            icon.SetResourceReference(Shape.StrokeProperty, "MutedTextBrush");
            var b = new Button { Content = icon, ToolTip = tip, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Bottom };
            b.SetResourceReference(StyleProperty, "FieldIconButton");
            b.Click += (_, __) => go();
            return b;
        }

        /// <summary>A text link in the accent colour; <paramref name="page"/> adds the arrow of buttons that open another page.</summary>
        protected static Button LinkButton(string text, Action go, bool page = true)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            var t = new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            content.Children.Add(t);
            var b = new Button { Content = content, Cursor = System.Windows.Input.Cursors.Hand, Focusable = false, VerticalAlignment = VerticalAlignment.Center };
            b.Template = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };
            b.SetResourceReference(Control.ForegroundProperty, "AccentBrush");
            t.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { Source = b });
            if (page)
            {
                var arrow = new Path();
                arrow.SetResourceReference(StyleProperty, "GoToPageIcon");
                content.Children.Add(arrow);
            }
            b.Click += (_, __) => go();
            return b;
        }

        /// <summary>A link line inside the current group (to the page where a related setting is).</summary>
        protected void Link(string text, Action go)
        {
            FlushPending();
            _chips = null;
            var b = LinkButton(text, go);
            b.HorizontalAlignment = HorizontalAlignment.Left;
            b.Margin = new Thickness(0, 0, 0, 8);
            Add(b);
        }

        private static TextBlock Faint(string text, Thickness margin)
        {
            var t = new TextBlock { Text = text, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = margin };
            t.SetResourceReference(TextBlock.ForegroundProperty, "FaintTextBrush");
            return t;
        }
    }

    /// <summary>Icons of the option groups (24 px grid, drawn as strokes like the page cards).</summary>
    public static class OptionIcons
    {
        public const string More = "M6,12 L6.01,12 M12,12 L12.01,12 M18,12 L18.01,12";
        public const string Damage = "M12,3 L19,6 L19,11 C19,15.5 16,19 12,21 C8,19 5,15.5 5,11 L5,6 Z";
        public const string Weapons = "M12,4 A8,8 0 1 0 12,20 A8,8 0 1 0 12,4 M12,1 L12,7 M12,17 L12,23 M1,12 L7,12 M17,12 L23,12";
        public const string Spawn = "M4,12 A8,8 0 0 1 18,7 L20,9 M20,12 A8,8 0 0 1 6,17 L4,15 M20,4 L20,9 L15,9 M4,20 L4,15 L9,15";
        public const string Driving = "M12,4 A8,8 0 1 0 12,20 A8,8 0 1 0 12,4 M12,10 A2,2 0 1 0 12,14 A2,2 0 1 0 12,10 M4.5,11 L10,12 M14,12 L19.5,11 M12,14 L12,20";
        public const string Blip = "M12,21 C12,21 5,14.8 5,9.5 A7,7 0 0 1 19,9.5 C19,14.8 12,21 12,21 Z M9.5,9.5 A2.5,2.5 0 1 0 14.5,9.5 A2.5,2.5 0 1 0 9.5,9.5";
        public const string Flag = "M6,21 L6,4 M6,4 L17,4 L14.5,8 L17,12 L6,12";
        public const string Aggro = "M12,3 L22,20 L2,20 Z M12,10 L12,14 M12,17 L12.01,17";
        public const string Combat = "M5,19 L19,5 M15,5 L19,5 L19,9 M9,15 L5,19 M8,12 L12,16";
        public const string Vehicle = "M5,17 L19,17 M3,13 L5,7 L19,7 L21,13 L21,17 L3,17 Z";
        public const string Behaviour = "M12,4 A3,3 0 1 0 12,10 A3,3 0 1 0 12,4 M6,21 C6,16 8,13 12,13 C16,13 18,16 18,21";
        public const string Activate = "M13,2 L5,13 L12,13 L11,22 L19,11 L12,11 Z";
        public const string Teams = "M9,5 A3,3 0 1 0 9,11 A3,3 0 1 0 9,5 M3,20 C3,16 5.5,14 9,14 C12.5,14 15,16 15,20 M16,5.5 A2.5,2.5 0 0 1 16,10.5 M17.5,14.2 C19.5,14.8 21,16.6 21,20";
        public const string Link = "M10,14 L14,10 M8.5,11.5 L6.5,13.5 A3.5,3.5 0 0 0 11.5,18.5 L13.5,16.5 M15.5,12.5 L17.5,10.5 A3.5,3.5 0 0 0 12.5,5.5 L10.5,7.5";
        public const string Scale = "M4,9 L4,4 L9,4 M20,9 L20,4 L15,4 M4,15 L4,20 L9,20 M20,15 L20,20 L15,20 M9,9 L15,15 M15,9 L9,15";
        public const string Marker = "M12,3 L12,15 M7,10 L12,15 L17,10 M5,20 L19,20";
        public const string Count = "M5,6 L7,8 L10,4 M13,6 L20,6 M5,13 L7,15 L10,11 M13,13 L20,13 M5,19 L20,19";
        public const string Finish = "M5,21 L5,4 L19,4 L19,14 L5,14 M5,9 L19,9 M9.7,4 L9.7,14 M14.3,4 L14.3,14";
        public const string Pickup = "M4,8 L12,4 L20,8 L20,16 L12,20 L4,16 Z M4,8 L12,12 L20,8 M12,12 L12,20";
        public const string Vault = "M4,4 L20,4 L20,20 L4,20 Z M12,9 A3,3 0 1 0 12,15 A3,3 0 1 0 12,9 M12,6 L12,9 M15,12 L18,12";
        public const string Grid = "M4,4 L10,4 L10,10 L4,10 Z M14,4 L20,4 L20,10 L14,10 Z M4,14 L10,14 L10,20 L4,20 Z M14,14 L20,14 L20,20 L14,20 Z";
        public const string Boost = "M3,17 L8,12 L12,15 L20,7 M15,7 L20,7 L20,12";
        public const string Timer = "M12,7 A7,7 0 1 0 12,21 A7,7 0 1 0 12,7 M12,11 L12,14.5 L14.5,16 M10,3 L14,3 M12,3 L12,7";
        public const string Police = "M12,3 L14.5,8.5 L20.5,9 L16,13 L17.5,19 L12,16 L6.5,19 L8,13 L3.5,9 L9.5,8.5 Z";
        public const string Casino = "M5,5 L19,5 L19,19 L5,19 Z M9,9 L9.01,9 M15,9 L15.01,9 M12,12 L12.01,12 M9,15 L9.01,15 M15,15 L15.01,15";
        public const string Arena = "M3,10 C3,6 7.5,4 12,4 C16.5,4 21,6 21,10 L21,15 C21,19 16.5,20 12,20 C7.5,20 3,19 3,15 Z M3,10 C3,13 7.5,15 12,15 C16.5,15 21,13 21,10";
        public const string Building = "M4,21 L4,5 L13,3 L13,21 M13,9 L20,9 L20,21 M2,21 L22,21 M7,8 L10,8 M7,12 L10,12 M7,16 L10,16 M16,13 L17,13 M16,17 L17,17";
        public const string Map = "M3,6 L9,3 L15,6 L21,3 L21,18 L15,21 L9,18 L3,21 Z M9,3 L9,18 M15,6 L15,21";
        public const string Forbidden = "M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 M5.6,5.6 L18.4,18.4";
        public const string Palette = "M12,3 A9,9 0 1 0 12,21 C13.5,21 14,20 14,19 C14,17.5 15,17 16.5,17 L18,17 A3,3 0 0 0 21,14 C21,8 17,3 12,3 M7.5,11 L7.51,11 M10,7.5 L10.01,7.5 M14.5,7.5 L14.51,7.5";
        public const string Star = "M12,3 L14.5,8.5 L20.5,9 L16,13 L17.5,19 L12,16 L6.5,19 L8,13 L3.5,9 L9.5,8.5 Z";
        public const string Bell = "M6,16 L6,11 A6,6 0 0 1 18,11 L18,16 L20,18 L4,18 Z M10,21 L14,21";
        public const string Spark = "M12,3 L12,8 M12,16 L12,21 M3,12 L8,12 M16,12 L21,12 M5.6,5.6 L9,9 M15,15 L18.4,18.4 M5.6,18.4 L9,15 M15,9 L18.4,5.6";
        public const string Sound = "M4,9 L8,9 L13,5 L13,19 L8,15 L4,15 Z M16.5,9 A4,4 0 0 1 16.5,15 M19,6.5 A7.5,7.5 0 0 1 19,17.5";
        public const string Move = "M12,3 L12,21 M3,12 L21,12 M9,6 L12,3 L15,6 M9,18 L12,21 L15,18 M6,9 L3,12 L6,15 M18,9 L21,12 L18,15";
        public const string Rotate = "M20,12 A8,8 0 1 1 17,5.8 M20,4 L20,9 L15,9";
    }
}
