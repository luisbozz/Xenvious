// Misc › Value Database: search the value database (ValueDb) and show one key with its bits or values.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Newtonsoft.Json.Linq;
using Xenvious.Logging;

namespace Xenvious
{
    /// <summary>
    /// Misc › Value Database: everything known about the keys of a job JSON. Left the hits of the
    /// search (keys and single bits), right one key: where it lives, who reads it, its bits or
    /// values, where Xenvious edits it, open questions and sources. The research texts are German
    /// and shown as they are.
    /// </summary>
    public class ValueDbView : Grid
    {
        private const int MaxHits = 200;

        private static string T(string key, string fallback) => MainWindow.Instance?.TranslateOr(key, fallback) ?? fallback;
        private static Brush B(string key) => MainWindow.ThemeBrush(key);
        private static readonly FontFamily Mono = new FontFamily("Consolas");

        private static readonly (string Id, string Key, string Fallback, string Brush)[] States =
        {
            ("has", "vdb_st_has", "Has UI", "OkBrush"),
            ("part", "vdb_st_part", "Partial", "WarnBrush"),
            ("miss", "vdb_st_miss", "Missing", "BadBrush"),
            ("na", "vdb_st_na", "Not used", "FaintTextBrush"),
        };

        // Script groups of the "Read by" card; scripts in no group count as "other".
        private static readonly (string Key, string Fallback, Func<string, bool> Match)[] Readers =
        {
            ("vdb_g_v1", "Mission v1", s => s == "fm_mission_controller"),
            ("vdb_g_v3", "Mission v3", s => s == "fm_mission_controller_v3"),
            ("vdb_g_mc", "Mission Creator", s => s == "public_mission_creator"),
            ("vdb_g_launcher", "Launcher", s => s == "fmmc_launcher"),
            ("vdb_g_creators", "Other creators", s => s == "creator" || s.EndsWith("_creator", StringComparison.Ordinal)),
        };

        private bool _built, _started, _loaded, _failed;
        // _group is one of ValueDb.GroupOrder, _area one of the research's own areas; at most one is set.
        private string _group, _area, _state;
        private ValueDb.Entry _current;
        private ValueDb.Bit _currentBit;
        private readonly List<(ValueDb.Hit Hit, Border Row)> _rowParts = new List<(ValueDb.Hit, Border)>();

        private readonly TextBox _search = new TextBox { FontSize = 15, VerticalContentAlignment = VerticalAlignment.Center, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0) };
        private readonly TextBlock _hitCount = new TextBlock { FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 8, 0) };
        private readonly TextBlock _gameChip = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.SemiBold };
        private readonly ComboBox _groupBox = new ComboBox { Height = 36, MinWidth = 190, VerticalContentAlignment = VerticalAlignment.Center };
        private readonly ComboBox _stateBox = new ComboBox { Height = 36, MinWidth = 120, VerticalContentAlignment = VerticalAlignment.Center };
        private bool _fillingFilters;
        private readonly StackPanel _rows = new StackPanel();
        private readonly TextBlock _listNote = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 6, 6, 0) };
        private readonly ScrollViewer _rowScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        private readonly ScrollViewer _detailScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        private readonly DispatcherTimer _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        // Re-wrapping the whole detail (long texts, bit table) on every resize step makes window
        // resizing stutter; the detail keeps its width while the window is dragged and lays out once after.
        // Texts built once in Build; set again when the UI language changes.
        private readonly List<Action> _texts = new List<Action>();
        private readonly DispatcherTimer _resizeDone = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };

        public ValueDbView()
        {
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            // While resizing, the frozen list and detail can be larger than the page; cut them off at its edge.
            ClipToBounds = true;
            Loaded += (_, __) => Build();
            IsVisibleChanged += (_, __) =>
            {
                if (IsVisible)
                    StartLoad();
            };
            _debounce.Tick += (_, __) =>
            {
                _debounce.Stop();
                RenderRows();
            };
        }

        private void Live(Action set)
        {
            set();
            _texts.Add(set);
        }

        // The UI language changed: labels, filters, list and the open entry follow at once.
        private void Retranslate()
        {
            if (!_built)
                return;
            foreach (var set in _texts)
                set();
            if (_loaded)
            {
                _gameChip.Text = string.Format(CultureInfo.InvariantCulture, T("vdb_game", "GTA {0} · Legacy {1} · Enhanced {2}"),
                    ValueDb.ResearchOn, GameBuild(ValueDb.GameLegacy), GameBuild(ValueDb.GameEnhanced));
                RenderFilters();
                RenderRows();
                ShowDetail();
            }
            else if (_started)
                SetDetailText(_failed ? T("vdb_failed", "The value database could not be loaded. See Logs.") : T("vdb_loading", "Loading the value database …"));
        }

        private void StartLoad()
        {
            if (_started)
                return;
            _started = true;
            SetDetailText(T("vdb_loading", "Loading the value database …"));
            Task.Run(async () =>
            {
                bool ok = await ValueDb.LoadAsync();
                await Dispatcher.BeginInvoke(new Action(() =>
                {
                    _loaded = ok;
                    _failed = !ok;
                    if (!ok)
                    {
                        SetDetailText(T("vdb_failed", "The value database could not be loaded. See Logs."));
                        return;
                    }
                    _gameChip.Text = string.Format(CultureInfo.InvariantCulture, T("vdb_game", "GTA {0} · Legacy {1} · Enhanced {2}"),
                        ValueDb.ResearchOn, GameBuild(ValueDb.GameLegacy), GameBuild(ValueDb.GameEnhanced));
                    RenderFilters();
                    RenderRows();
                    if (_current == null)
                        Select(ValueDb.Get("endcon.irbs") ?? ValueDb.Entries.FirstOrDefault(), null);
                }));
            });
        }

        // "1.73-3889" -> "3889"
        private static string GameBuild(string game)
        {
            int dash = (game ?? "").LastIndexOf('-');
            return dash >= 0 ? game.Substring(dash + 1) : game ?? "";
        }

        private void Build()
        {
            if (_built)
                return;
            _built = true;
            // Subscribed here: the page is created inside MainWindow's InitializeComponent, before MainWindow.Instance is set.
            if (MainWindow.Instance != null)
                MainWindow.Instance.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(MainWindow.Translation))
                        Retranslate();
                };

            // One row: title, search, the two filters and the game build, so the list starts right below.
            var head = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            var crumb = new TextBlock { Text = T("misc_grp_dev", "Development") + "  ›  " + T("vdb_page", "Value Database"), FontSize = 12, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) };
            Live(() => crumb.Text = T("misc_grp_dev", "Development") + "  ›  " + T("vdb_page", "Value Database"));
            crumb.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            head.Children.Add(crumb);
            var row = new DockPanel();
            head.Children.Add(row);

            var title = new TextBlock { Text = T("vdb_page", "Value Database"), FontSize = 24, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
            Live(() => title.Text = T("vdb_page", "Value Database"));
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextColor");
            var info = new Border
            {
                Width = 20, Height = 20, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Margin = new Thickness(8, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Help,
                Child = new TextBlock { Text = "i", FontSize = 12, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                ToolTip = T("vdb_sub", "Everything known about the job keys in one place: research, script scan and Xenvious, searchable."),
            };
            Live(() => info.ToolTip = T("vdb_sub", "Everything known about the job keys in one place: research, script scan and Xenvious, searchable."));
            info.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
            ((TextBlock)info.Child).SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            var titles = new StackPanel { Orientation = Orientation.Horizontal, Children = { title, info } };
            DockPanel.SetDock(titles, Dock.Left);
            row.Children.Add(titles);

            var chip = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 5, 12, 6), Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = _gameChip };
            chip.SetResourceReference(Border.BackgroundProperty, "DeepBrush");
            _gameChip.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            DockPanel.SetDock(chip, Dock.Right);
            row.Children.Add(chip);
            var state = FilterBox(T("vdb_inxen", "In Xenvious"), _stateBox);
            Live(() => ((TextBlock)((Panel)state).Children[0]).Text = T("vdb_inxen", "In Xenvious"));
            DockPanel.SetDock(state, Dock.Right);
            row.Children.Add(state);
            var group = FilterBox(T("vdb_area", "Area"), _groupBox);
            Live(() => ((TextBlock)((Panel)group).Children[0]).Text = T("vdb_area", "Area"));
            DockPanel.SetDock(group, Dock.Right);
            row.Children.Add(group);
            _groupBox.SelectionChanged += (_, __) => FilterChanged();
            _stateBox.SelectionChanged += (_, __) => FilterChanged();

            // Search field in the app's input look: magnifier, text, hit count and a round clear button inside one box.
            var searchBox = new Border { Height = 36, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Padding = new Thickness(10, 0, 7, 0) };
            searchBox.SetResourceReference(Border.BackgroundProperty, "ComboBoxBackground");
            searchBox.SetResourceReference(Border.BorderBrushProperty, "ComboBoxBorder");
            searchBox.IsKeyboardFocusWithinChanged += (_, __) =>
                searchBox.SetResourceReference(Border.BorderBrushProperty, searchBox.IsKeyboardFocusWithin ? "SelectedTileBrush" : "ComboBoxBorder");
            searchBox.MouseLeftButtonDown += (_, __) => _search.Focus();
            var searchRow = new DockPanel();
            searchBox.Child = searchRow;

            var glass = new Path
            {
                Data = Geometry.Parse("M9,15.5 A6.5,6.5 0 1 1 9,2.5 A6.5,6.5 0 1 1 9,15.5 M13.8,13.8 L19,19"),
                StrokeThickness = 1.8, Width = 14, Height = 14, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center,
            };
            glass.SetResourceReference(Shape.StrokeProperty, "MutedTextBrush");
            DockPanel.SetDock(glass, Dock.Left);
            searchRow.Children.Add(glass);

            var cross = new Path { Data = Geometry.Parse("M0,0 L8,8 M8,0 L0,8"), StrokeThickness = 1.6, Width = 8, Height = 8, Stretch = Stretch.Uniform };
            cross.SetResourceReference(Shape.StrokeProperty, "TextColor");
            var clear = new Border
            {
                Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
                Child = cross, ToolTip = T("vdb_clear", "Clear search"), Visibility = Visibility.Collapsed,
            };
            Live(() => clear.ToolTip = T("vdb_clear", "Clear search"));
            clear.SetResourceReference(Border.BackgroundProperty, "LineBrush");
            clear.MouseEnter += (_, __) => clear.SetResourceReference(Border.BackgroundProperty, "ButtonHoverBackgroundBrush");
            clear.MouseLeave += (_, __) => clear.SetResourceReference(Border.BackgroundProperty, "LineBrush");
            clear.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                _search.Text = "";
                _search.Focus();
            };
            DockPanel.SetDock(clear, Dock.Right);
            searchRow.Children.Add(clear);
            _hitCount.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            DockPanel.SetDock(_hitCount, Dock.Right);
            searchRow.Children.Add(_hitCount);
            _search.SetResourceReference(Control.ForegroundProperty, "TextColor");
            _search.SetResourceReference(TextBoxBase.CaretBrushProperty, "TextColor");
            var hint = new TextBlock
            {
                Text = T("vdb_search", "Search key, bit, effect, global or constant – e.g. night vision, irbs, f_8432, CANNOT_EXIT"),
                FontSize = 15, Margin = new Thickness(2, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis, IsHitTestVisible = false,
            };
            Live(() => hint.Text = T("vdb_search", "Search key, bit, effect, global or constant – e.g. night vision, irbs, f_8432, CANNOT_EXIT"));
            hint.SetResourceReference(TextBlock.ForegroundProperty, "FaintTextBrush");
            _search.TextChanged += (_, __) =>
            {
                hint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                clear.Visibility = _search.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
                _debounce.Stop();
                _debounce.Start();
            };
            searchRow.Children.Add(new Grid { Children = { _search, hint } });
            row.Children.Add(searchBox);
            Children.Add(head);

            var main = new Grid();
            main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(380) });
            main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            SetRow(main, 1);
            Children.Add(main);

            var list = new DockPanel();
            var listHead = new DockPanel { Margin = new Thickness(6, 2, 6, 8) };
            var listSub = Muted(T("vdb_results_sub", "keys and single bits"), new Thickness(0));
            Live(() => listSub.Text = T("vdb_results_sub", "keys and single bits"));
            DockPanel.SetDock(listSub, Dock.Right);
            listHead.Children.Add(listSub);
            var listTitle = CardCaps(T("vdb_results", "Results"));
            Live(() => listTitle.Text = T("vdb_results", "Results").ToUpper(CultureInfo.CurrentCulture));
            listHead.Children.Add(listTitle);
            DockPanel.SetDock(listHead, Dock.Top);
            list.Children.Add(listHead);
            _listNote.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            DockPanel.SetDock(_listNote, Dock.Bottom);
            list.Children.Add(_listNote);
            _rowScroll.Content = _rows;
            list.Children.Add(_rowScroll);
            var left = new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(8), Child = list };
            left.SetResourceReference(Border.BackgroundProperty, "SectionBackgroundBrush");
            main.Children.Add(left);

            SetColumn(_detailScroll, 2);
            main.Children.Add(_detailScroll);
            // List and detail keep their size while the window is dragged (see _resizeDone).
            SizeChanged += (_, __) =>
            {
                if (main.ActualWidth <= 0)
                    return;
                if (double.IsNaN(main.Width))
                {
                    main.Width = main.ActualWidth;
                    main.Height = main.ActualHeight;
                    main.HorizontalAlignment = HorizontalAlignment.Left;
                    main.VerticalAlignment = VerticalAlignment.Top;
                }
                _resizeDone.Stop();
                _resizeDone.Start();
            };
            _resizeDone.Tick += (_, __) =>
            {
                _resizeDone.Stop();
                main.Width = double.NaN;
                main.Height = double.NaN;
                main.HorizontalAlignment = HorizontalAlignment.Stretch;
                main.VerticalAlignment = VerticalAlignment.Stretch;
            };

            if (_loaded)
            {
                RenderFilters();
                RenderRows();
                ShowDetail();
            }
            // The page can become visible (and start loading) before it is laid out.
            else if (_started)
                SetDetailText(_failed ? T("vdb_failed", "The value database could not be loaded. See Logs.") : T("vdb_loading", "Loading the value database …"));
        }

        // ----- filters -----

        // Fills both dropdowns with the entry count per choice; keeps the current choice.
        private void RenderFilters()
        {
            if (!_built)
                return;
            _fillingFilters = true;
            _groupBox.Items.Clear();
            _groupBox.Items.Add(new ComboBoxItem { Content = Counted(T("vdb_all", "All"), ValueDb.Entries.Count), Tag = null });
            foreach (var (g, count) in ValueDb.Groups)
                _groupBox.Items.Add(new ComboBoxItem { Content = Counted(T("vdb_ag_" + g, GroupFallback(g)), count), Tag = "g:" + g });
            // Below the groups: the research's own area names (ene, obj, ...), for a narrower filter.
            // A ComboBox wraps a plain Separator in a selectable item; a disabled item with a line is not selectable.
            var line = new Border { Height = 1, Margin = new Thickness(0, 3, 0, 3), HorizontalAlignment = HorizontalAlignment.Stretch, MinWidth = 150 };
            line.SetResourceReference(Border.BackgroundProperty, "LineBrush");
            _groupBox.Items.Add(new ComboBoxItem { Content = line, IsEnabled = false, Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch });
            foreach (var (a, count) in ValueDb.Areas)
                _groupBox.Items.Add(new ComboBoxItem { Content = Counted(a, count), Tag = "a:" + a });
            string pick = _group != null ? "g:" + _group : _area != null ? "a:" + _area : null;
            _groupBox.SelectedItem = _groupBox.Items.OfType<ComboBoxItem>().First(i => (string)i.Tag == pick);
            _stateBox.Items.Clear();
            _stateBox.Items.Add(new ComboBoxItem { Content = T("vdb_any", "Any"), Tag = null });
            foreach (var st in States.Take(3))
                _stateBox.Items.Add(new ComboBoxItem { Content = T(st.Key, st.Fallback), Tag = st.Id });
            _stateBox.SelectedItem = _stateBox.Items.OfType<ComboBoxItem>().First(i => (string)i.Tag == _state);
            _fillingFilters = false;
        }

        private static string Counted(string name, int count) => name + "  (" + count.ToString("N0", CultureInfo.CurrentCulture) + ")";

        private static string GroupFallback(string group)
        {
            switch (group)
            {
                case "rules": return "Rules";
                case "general": return "General";
                case "vehicles": return "Vehicles";
                case "actors": return "Actors";
                case "objects": return "Objects & props";
                case "zones": return "Zones & locations";
                case "race": return "Race";
                case "cutscenes": return "Cutscenes & triggers";
                default: return "Other";
            }
        }

        private void FilterChanged()
        {
            if (_fillingFilters)
                return;
            string pick = (_groupBox.SelectedItem as ComboBoxItem)?.Tag as string;
            _group = pick != null && pick.StartsWith("g:", StringComparison.Ordinal) ? pick.Substring(2) : null;
            _area = pick != null && pick.StartsWith("a:", StringComparison.Ordinal) ? pick.Substring(2) : null;
            _state = (_stateBox.SelectedItem as ComboBoxItem)?.Tag as string;
            RenderRows();
        }

        private static FrameworkElement FilterBox(string label, ComboBox box)
        {
            var t = new TextBlock { Text = label, FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 8, 0) };
            t.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            return new StackPanel { Orientation = Orientation.Horizontal, Children = { t, box } };
        }

        // ----- left: results -----

        private void RenderRows()
        {
            if (!_built || !_loaded)
                return;
            var hits = ValueDb.Search(_search.Text, _group, _area, _state, MaxHits, out int total);
            _hitCount.Text = string.Format(CultureInfo.CurrentCulture, T("vdb_hits", "{0} hits"), total.ToString("N0", CultureInfo.CurrentCulture));
            _rows.Children.Clear();
            _rowParts.Clear();
            foreach (var hit in hits)
            {
                var row = Row(hit);
                _rowParts.Add((hit, row));
                _rows.Children.Add(row);
            }
            _listNote.Text = total == 0
                ? T("vdb_none", "Nothing found. Try a key (irbs), a global (f_8432) or an effect.")
                : total > hits.Count
                    ? string.Format(CultureInfo.CurrentCulture, T("vdb_more", "Showing {0} of {1}. Narrow the search to see the rest."), hits.Count, total.ToString("N0", CultureInfo.CurrentCulture))
                    : "";
            _rowScroll.ScrollToTop();
            MarkRows();
        }

        private Border Row(ValueDb.Hit hit)
        {
            var e = hit.Entry;
            var top = new DockPanel();
            var pill = StatePill(hit.Bit?.Status ?? e.Status);
            DockPanel.SetDock(pill, Dock.Right);
            top.Children.Add(pill);
            var key = new TextBlock { Text = e.Key, FontFamily = Mono, FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
            key.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            var keyLine = new StackPanel { Orientation = Orientation.Horizontal };
            keyLine.Children.Add(key);
            if (hit.Bit != null)
            {
                var badge = Pill(string.Format(CultureInfo.CurrentCulture, T("vdb_bit", "bit {0}"), hit.Bit.Number == null && hit.Bit.Label.Length > ShortBitLength ? T("vdb_bit_calc", "calc.") : hit.Bit.Label), "WarnBrush", 10.5);
                badge.Margin = new Thickness(8, 0, 0, 0);
                keyLine.Children.Add(badge);
            }
            var area = new TextBlock { Text = e.Area, FontSize = 11, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            area.SetResourceReference(TextBlock.ForegroundProperty, "FaintTextBrush");
            keyLine.Children.Add(area);
            top.Children.Add(keyLine);

            string titleText = hit.Bit != null ? hit.Bit.Title : e.Title;
            var title = new TextBlock { Text = titleText.Length > 0 ? titleText : "–", FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 3, 0, 0) };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextColor");
            string pathText = hit.Bit != null ? (e.Title.Length > 0 ? e.Title : e.Key) + (hit.Bit.Name.Length > 0 ? " · " + hit.Bit.Name : "") : e.Path;
            var path = new TextBlock { Text = pathText, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) };
            path.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");

            var row = new Border
            {
                CornerRadius = new CornerRadius(6), Padding = new Thickness(9, 7, 9, 8), Margin = new Thickness(0, 0, 0, 2), Cursor = Cursors.Hand,
                BorderThickness = new Thickness(1), Background = Brushes.Transparent, BorderBrush = Brushes.Transparent,
                Child = new StackPanel { Children = { top, title, path } },
            };
            row.MouseEnter += (_, __) => { if (!IsCurrent(hit)) row.Background = B("HoverBackgroundBrush"); };
            row.MouseLeave += (_, __) => MarkRows();
            row.MouseLeftButtonUp += (_, __) => Select(e, hit.Bit);
            return row;
        }

        private bool IsCurrent(ValueDb.Hit hit) => hit.Entry == _current && (hit.Bit == null ? _currentBit == null : hit.Bit == _currentBit);

        private void MarkRows()
        {
            foreach (var (hit, row) in _rowParts)
            {
                bool on = IsCurrent(hit);
                row.Background = on ? B("SelectedBackgroundBrush") : Brushes.Transparent;
                row.BorderBrush = on ? B("LineBrush") : Brushes.Transparent;
            }
        }

        private void Select(ValueDb.Entry e, ValueDb.Bit bit)
        {
            if (e == null)
                return;
            _current = e;
            _currentBit = bit;
            MarkRows();
            ShowDetail();
        }

        // ----- right: detail -----

        private void SetDetailText(string text)
        {
            if (!_built)
                return;
            _detailScroll.Content = Muted(text, new Thickness(8));
        }

        private void ShowDetail()
        {
            if (!_built)
                return;
            var e = _current;
            if (e == null)
            {
                SetDetailText(T("vdb_pick", "Pick a key on the left."));
                return;
            }
            JObject j;
            try
            {
                j = e.Parse();
            }
            catch (Exception ex)
            {
                Log.Warn("value db: entry " + e.Id, ex, source: "valuedb");
                SetDetailText(T("vdb_failed", "The value database could not be loaded. See Logs."));
                return;
            }
            var r = j["research"] as JObject;
            var xen = j["xenvious"] as JObject;
            var facts = j["facts"] as JObject;

            var root = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };
            root.Children.Add(HeaderCard(e, r, j));
            root.Children.Add(WhereCard(r, xen, facts));
            root.Children.Add(TwoColumns(KeyCard(r, xen), ReadersCard(r, facts)));
            var values = ValuesCard(e, r, xen, facts, out var focus);
            if (values != null)
                root.Children.Add(values);
            root.Children.Add(QuestionsCard(r));
            _detailScroll.Content = root;
            _detailScroll.ScrollToTop();
            // A bit picked in the list: scroll its row into view once the page is laid out.
            if (focus != null)
                Dispatcher.BeginInvoke(new Action(() => focus.BringIntoView()), DispatcherPriority.Loaded);
        }

        private FrameworkElement HeaderCard(ValueDb.Entry e, JObject r, JObject j)
        {
            var body = new StackPanel();
            var top = new DockPanel();
            var pills = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var (stamp, stampBrush) = ResearchStamp(r);
            pills.Children.Add(Pill(stamp, stampBrush, 12));
            var x = StatePill(e.Status, 12);
            x.Margin = new Thickness(8, 0, 0, 0);
            UsesTip(x, j["xenvious"] as JObject, r, null);
            pills.Children.Add(x);
            DockPanel.SetDock(pills, Dock.Right);
            top.Children.Add(pills);
            var names = new WrapPanel();
            var key = new TextBlock { Text = e.Key, FontFamily = Mono, FontSize = 22, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            key.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            names.Children.Add(key);
            if (e.Title.Length > 0)
            {
                var title = new TextBlock { Text = e.Title, FontSize = 19, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
                title.SetResourceReference(TextBlock.ForegroundProperty, "TextColor");
                names.Children.Add(title);
            }
            top.Children.Add(names);
            body.Children.Add(top);

            var tags = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            tags.Children.Add(TagChip(e.Area));
            string type = ValueDb.L((string)r?["typ_detail"]);
            if (string.IsNullOrEmpty(type))
                type = string.Join(", ", (r?["typ"] as JArray)?.Select(t => (string)t) ?? Enumerable.Empty<string>());
            if (!string.IsNullOrEmpty(type))
                tags.Children.Add(TagChip(type));
            if ((bool?)r?["ist_bitfeld"] == true)
                tags.Children.Add(TagChip(T("vdb_bitfield", "Bitfield")));
            foreach (var jt in (r?["jobtypen_mit_nutzung"] as JArray)?.Select(t => (string)t) ?? Enumerable.Empty<string>())
                tags.Children.Add(TagChip(jt));
            body.Children.Add(tags);

            string what = ValueDb.L((string)r?["funktion"]);
            body.Children.Add(Text(string.IsNullOrEmpty(what) ? T("vdb_noresearch", "No research for this key yet; only what the script scan found.") : what, 14, new Thickness(0, 10, 0, 0), "TextColor"));

            // Research errors the scan found, with their evidence.
            var notes = (j["notes"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
            if (notes.Count > 0)
                body.Children.Add(Caps(T("vdb_notes", "Research errors found by the scan"), new Thickness(0, 14, 0, 0)));
            foreach (var note in notes)
            {
                var box = new StackPanel();
                box.Children.Add(Text((string)note["text"] ?? "", 13, new Thickness(0), "TextColor"));
                foreach (var ev in (note["evidence"] as JArray)?.Select(t => (string)t) ?? Enumerable.Empty<string>())
                    box.Children.Add(Muted(ev, new Thickness(0, 3, 0, 0), mono: true));
                var warn = WarnBox(box);
                warn.Margin = new Thickness(0, 10, 0, 0);
                body.Children.Add(warn);
            }

            var card = new Border { Child = body, Padding = new Thickness(16, 14, 16, 16) };
            card.SetResourceReference(StyleProperty, "DashCard");
            return card;
        }

        private FrameworkElement WhereCard(JObject r, JObject xen, JObject facts)
        {
            var grid = Pairs(150);
            var enh = Lines(ValueDb.Edition(facts, "enhanced")?["paths"]);
            var leg = Lines(ValueDb.Edition(facts, "legacy")?["paths"]);
            Pair(grid, string.Format(CultureInfo.CurrentCulture, T("vdb_enhanced", "Enhanced {0}"), GameBuild(ValueDb.GameEnhanced)), enh.Length > 0 ? enh : "–", mono: true);
            Pair(grid, string.Format(CultureInfo.CurrentCulture, T("vdb_legacy", "Legacy {0}"), GameBuild(ValueDb.GameLegacy)), leg.Length > 0 ? leg : "–", mono: true);
            // The research names globals in Enhanced numbering; shown when the scan has no path.
            string research = Lines(r?["global"]);
            if (research.Length > 0 && enh.Length == 0)
                Pair(grid, T("vdb_research_global", "Research"), research, mono: true);

            var body = new StackPanel { Children = { grid } };
            var offsets = (xen?["offsets"] as JArray)?.Select(t => (string)t).ToList() ?? new List<string>();
            body.Children.Add(Muted(offsets.Count > 0
                ? string.Format(CultureInfo.CurrentCulture, T("vdb_off_yes", "Xenvious reads and writes it through {0}."), string.Join(", ", offsets))
                : T("vdb_off_no", "No offset in Xenvious yet."), new Thickness(0, 8, 0, 0)));
            if ((bool?)facts?["save_only"] == true)
                body.Children.Add(Muted(T("vdb_save_only", "The scan found it only in the creators' save and load code."), new Thickness(0, 4, 0, 0)));
            string unresolved = string.Join(", ", (facts?["unresolved"] as JArray)?.Select(ValueDb.Str) ?? Enumerable.Empty<string>());
            if (unresolved.Length > 0)
                body.Children.Add(Muted(string.Format(CultureInfo.CurrentCulture, T("vdb_unresolved", "Not resolved in the scan: {0}"), unresolved), new Thickness(0, 4, 0, 0)));

            var buttons = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            var copyOffset = CopyButton(T("vdb_copy_offset", "Copy offset"), string.Join(", ", offsets));
            copyOffset.IsEnabled = offsets.Count > 0;
            buttons.Children.Add(copyOffset);
            // The path of the edition Xenvious runs for; the other edition's numbers differ.
            string path = GameVariant.Current == GameEdition.Legacy ? leg : enh;
            if (path.Length == 0)
                path = research;
            var copyPath = CopyButton(T("vdb_copy_path", "Copy path"), path);
            copyPath.IsEnabled = path.Length > 0;
            buttons.Children.Add(copyPath);
            body.Children.Add(buttons);

            string loader = (string)r?["quelle_label"];
            string loaderNote = string.IsNullOrEmpty(loader) ? null : string.Format(CultureInfo.CurrentCulture, T("vdb_loader_note", "from the creators' loader line {0}"), loader);
            return Card(T("vdb_where", "Where it lives"), loaderNote, body);
        }

        private FrameworkElement KeyCard(JObject r, JObject xen)
        {
            var grid = Pairs(110);
            Pair(grid, T("vdb_jsonpath", "JSON path"), (string)r?["json_pfad"] ?? "–", mono: true);
            string offsets = string.Join(", ", (xen?["offsets"] as JArray)?.Select(t => (string)t) ?? Enumerable.Empty<string>());
            Pair(grid, T("vdb_offset", "Offset key"), offsets.Length > 0 ? offsets : "–", mono: true);
            Pair(grid, T("vdb_struct", "2022 name"), (string)r?["struct_feld"] ?? "–", mono: true);
            Pair(grid, T("vdb_default", "Default"), ValueDb.L((string)r?["default"] ?? "–"));
            Pair(grid, T("vdb_range", "Range"), ValueDb.L((string)r?["wertebereich"] ?? "–"));
            return Card(T("vdb_key", "Key"), null, grid);
        }

        private FrameworkElement ReadersCard(JObject r, JObject facts)
        {
            var body = new StackPanel();
            // Enhanced was scanned with the controllers; Legacy only where Enhanced has no entry.
            string edition = ValueDb.Edition(facts, "enhanced") != null ? "enhanced" : "legacy";
            var readBy = ValueDb.Edition(facts, edition)?["read_by"] as JObject;
            var tiles = new WrapPanel();
            var counts = new int[Readers.Length + 1];
            foreach (var p in readBy?.Properties() ?? Enumerable.Empty<JProperty>())
            {
                int i = Array.FindIndex(Readers, g => g.Match(p.Name));
                counts[i < 0 ? Readers.Length : i] += (int?)p.Value ?? 0;
            }
            for (int i = 0; i <= Readers.Length; i++)
            {
                if (i == Readers.Length && counts[i] == 0)
                    break;
                string name = i < Readers.Length ? T(Readers[i].Key, Readers[i].Fallback) : T("vdb_g_other", "Other scripts");
                tiles.Children.Add(CountTile(counts[i], name));
            }
            body.Children.Add(tiles);
            if (readBy != null)
                body.Children.Add(Muted(string.Format(CultureInfo.CurrentCulture, T("vdb_readby_note", "Direct reads in the {0} scripts ({1})."), ValueDb.ResearchOn, edition == "enhanced" ? "Enhanced" : "Legacy"), new Thickness(0, 4, 0, 0)));
            string hint = ValueDb.L((string)r?["controller_hinweis"]);
            if (!string.IsNullOrEmpty(hint))
                body.Children.Add(Muted(hint, new Thickness(0, 6, 0, 0)));

            body.Children.Add(Caps(T("vdb_links", "Links"), new Thickness(0, 14, 0, 6)));
            var links = Pairs(100);
            Pair(links, T("vdb_depends", "Depends on"), LinkChips(r?["abhaengig_von"]));
            Pair(links, T("vdb_affects", "Affects"), LinkChips(r?["beeinflusst"]));
            body.Children.Add(links);
            return Card(T("vdb_readby", "Read by"), null, body);
        }

        private FrameworkElement LinkChips(JToken list)
        {
            var panel = new WrapPanel();
            foreach (var link in (list as JArray)?.Select(t => (string)t).Where(s => !string.IsNullOrEmpty(s)).Distinct() ?? Enumerable.Empty<string>())
            {
                var target = ValueDb.Resolve(link, out int? bit);
                var text = new TextBlock { Text = link, FontFamily = Mono, FontSize = 12 };
                text.SetResourceReference(TextBlock.ForegroundProperty, target != null ? "AccentBrush" : "FaintTextBrush");
                var chip = new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 3, 8, 4), Margin = new Thickness(0, 0, 5, 5), BorderThickness = new Thickness(1), Child = text };
                chip.SetResourceReference(Border.BackgroundProperty, "DeepBrush");
                chip.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
                if (target != null)
                {
                    chip.Cursor = Cursors.Hand;
                    chip.ToolTip = target.Id + (target.Title.Length > 0 ? " · " + target.Title : "");
                    chip.MouseLeftButtonUp += (_, __) => Select(target, bit == null ? null : target.Bits.FirstOrDefault(b => b.Number == bit));
                }
                panel.Children.Add(chip);
            }
            if (panel.Children.Count == 0)
                panel.Children.Add(Muted(T("vdb_nothing", "nothing"), new Thickness(0, 2, 0, 0)));
            return panel;
        }

        /// <summary>Bits or values: the research's, plus those only the scan saw. Returns null when there are none.</summary>
        private FrameworkElement ValuesCard(ValueDb.Entry e, JObject r, JObject xen, JObject facts, out FrameworkElement focus)
        {
            focus = null;
            // Which script tests which bit / compares which value, over both editions.
            var scannedBits = Scanned(facts, "bits");
            var scannedValues = Scanned(facts, "values");
            bool isBits = (bool?)r?["ist_bitfeld"] == true || (r == null && scannedBits.Count > 0);
            var rows = new List<(string N, string Name, string Effect, string BitState, string Scripts, string State, ValueDb.Bit Bit, int? Number)>();
            if (isBits)
            {
                var seen = new HashSet<int>();
                var researched = (r?["bits"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
                for (int i = 0; i < researched.Count && i < e.Bits.Count; i++)
                {
                    var b = e.Bits[i];
                    if (b.Number != null)
                        seen.Add(b.Number.Value);
                    rows.Add((b.Label, b.Name, ValueDb.L((string)researched[i]["funktion"]), (string)researched[i]["status"], Who(scannedBits, b.Number), b.Status, b, b.Number));
                }
                var bitMap = xen?["bits"] as JObject;
                foreach (int n in scannedBits.Keys.Where(k => !seen.Contains(k)).OrderBy(k => k))
                    rows.Add((n.ToString(CultureInfo.InvariantCulture), "", T("vdb_scan_bit", "Only in the scan, not researched."), null, Who(scannedBits, n), ValueDb.BitStatus(e.Status, bitMap, n), null, n));
            }
            else
            {
                var seen = new HashSet<int>();
                foreach (var v in (r?["enum_werte"] as JArray)?.OfType<JObject>() ?? Enumerable.Empty<JObject>())
                {
                    int? n = v["wert"]?.Type == JTokenType.Integer ? (int?)(int)v["wert"] : null;
                    if (n != null)
                        seen.Add(n.Value);
                    rows.Add((ValueDb.Str(v["wert"]), (string)v["name"] ?? "", ValueDb.L((string)v["bedeutung"]), null, Who(scannedValues, n), null, null, null));
                }
                foreach (int n in scannedValues.Keys.Where(k => !seen.Contains(k)).OrderBy(k => k))
                    rows.Add((n.ToString(CultureInfo.InvariantCulture), "", T("vdb_scan_bit", "Only in the scan, not researched."), null, Who(scannedValues, n), null, null, null));
            }
            if (rows.Count == 0)
                return null;

            var table = new Grid();
            foreach (var w in new[] { 52.0, 190, -1, 84, 104 })
                table.ColumnDefinitions.Add(new ColumnDefinition { Width = w < 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
            void Cell(FrameworkElement c, int row, int col)
            {
                c.Margin = new Thickness(col == 0 ? 8 : 0, 7, 10, 7);
                SetRow(c, row);
                SetColumn(c, col);
                table.Children.Add(c);
            }
            table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            string[] heads = { isBits ? T("vdb_col_bit", "Bit") : T("vdb_col_value", "Value"), T("vdb_col_name", "Name"), T("vdb_col_effect", "Effect in game"), T("vdb_col_scripts", "Scripts"), T("vdb_inxen", "In Xenvious") };
            for (int c = 0; c < heads.Length; c++)
                Cell(Caps(heads[c], new Thickness(0)), 0, c);

            foreach (var row in rows)
            {
                int i = table.RowDefinitions.Count;
                table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                if (row.Bit != null && row.Bit == _currentBit)
                {
                    var tint = B("WarnBrush").Clone();
                    tint.Opacity = 0.14;
                    var mark = new Border { Background = tint, CornerRadius = new CornerRadius(5), BorderBrush = B("WarnBrush"), BorderThickness = new Thickness(1) };
                    SetRow(mark, i);
                    SetColumnSpan(mark, 5);
                    table.Children.Add(mark);
                    focus = mark;
                }
                else
                {
                    var line = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top, Opacity = 0.5 };
                    line.SetResourceReference(Border.BackgroundProperty, "LineBrush");
                    SetRow(line, i);
                    SetColumnSpan(line, 5);
                    table.Children.Add(line);
                }
                bool calculated = row.Bit != null && row.Bit.Number == null && row.N.Length > ShortBitLength;
                var n = new TextBlock { Text = calculated ? T("vdb_bit_calc", "calc.") : row.N, FontFamily = Mono, FontWeight = FontWeights.Bold, FontSize = 13, TextWrapping = TextWrapping.Wrap };
                n.SetResourceReference(TextBlock.ForegroundProperty, "WarnBrush");
                Cell(n, i, 0);
                var name = new TextBlock { Text = row.Name.Length > 0 ? row.Name : "–", FontFamily = Mono, FontSize = 12, TextWrapping = TextWrapping.Wrap };
                name.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
                Cell(name, i, 1);
                var effect = new StackPanel();
                if (row.Effect.Length > 0 || !calculated)
                    effect.Children.Add(Text(row.Effect.Length > 0 ? row.Effect : "–", 13, new Thickness(0), "TextColor"));
                // The research keeps bits whose number the script computes (e.g. "5 + uLocal_…"); the expression is the only content.
                if (calculated)
                    effect.Children.Add(Muted(string.Format(CultureInfo.CurrentCulture, T("vdb_bit_calc_note", "Bit number calculated at run time: {0}"), row.N), new Thickness(0, effect.Children.Count > 0 ? 3 : 0, 0, 0), mono: true));
                var bitState = BitResearchState(row.BitState);
                if (bitState != null)
                {
                    bitState.Margin = new Thickness(0, 4, 0, 0);
                    effect.Children.Add(bitState);
                }
                Cell(effect, i, 2);
                FrameworkElement scripts;
                if (row.Scripts != null)
                {
                    scripts = Pill(T("vdb_tested", "tested"), "OkBrush");
                    scripts.ToolTip = row.Scripts;
                }
                else
                    scripts = Muted("–", new Thickness(0));
                Cell(scripts, i, 3);
                FrameworkElement state = Muted("–", new Thickness(0));
                if (row.State != null)
                {
                    state = StatePill(row.State);
                    if (row.Number != null)
                        UsesTip(state, xen, null, row.Number);
                }
                Cell(state, i, 4);
            }

            string title = isBits
                ? string.Format(CultureInfo.CurrentCulture, T("vdb_bits", "Bits ({0} documented)"), e.Bits.Count)
                : string.Format(CultureInfo.CurrentCulture, T("vdb_values", "Values ({0})"), rows.Count);
            string note = string.Format(CultureInfo.CurrentCulture, T("vdb_scan_note", "Scripts = read directly in the {0} scripts (scan)"), ValueDb.ResearchOn);
            return Card(title, note, table);
        }

        // number -> scripts that read it ("bits" or "values" of the scan), both editions.
        private static Dictionary<int, SortedSet<string>> Scanned(JObject facts, string field)
        {
            var map = new Dictionary<int, SortedSet<string>>();
            foreach (var edition in new[] { "enhanced", "legacy" })
                foreach (var p in (ValueDb.Edition(facts, edition)?[field] as JObject)?.Properties() ?? Enumerable.Empty<JProperty>())
                    foreach (var v in (p.Value as JArray) ?? new JArray())
                        if (v.Type == JTokenType.Integer)
                        {
                            int n = (int)v;
                            if (!map.TryGetValue(n, out var set))
                                map[n] = set = new SortedSet<string>();
                            set.Add(p.Name);
                        }
            return map;
        }

        private static string Who(Dictionary<int, SortedSet<string>> scanned, int? n) =>
            n != null && scanned.TryGetValue(n.Value, out var set) ? string.Join("\n", set) : null;

        private static FrameworkElement BitResearchState(string status)
        {
            switch (status)
            {
                case "offen": return Pill(T("vdb_bst_open", "open"), "WarnBrush", 10.5);
                case "unklar": return Pill(T("vdb_bst_unclear", "unclear"), "WarnBrush", 10.5);
                case "nicht_genutzt": return Pill(T("vdb_bst_unused", "not used"), "FaintTextBrush", 10.5);
                default: return null;
            }
        }

        // Bit labels up to this length ("0-16", "5 + i") are shown as they are; longer ones are script expressions.
        private const int ShortBitLength = 8;

        /// <summary>
        /// Where Xenvious uses the key (or one bit of it), shown when hovering its status pill.
        /// Bit uses are found by the "bit N" the status tool writes into each use.
        /// </summary>
        private static void UsesTip(FrameworkElement pill, JObject xen, JObject r, int? bit)
        {
            var uses = (xen?["uses"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
            if (bit != null)
            {
                var only = new Regex(@"\bbit " + bit.Value.ToString(CultureInfo.InvariantCulture) + @"\b");
                uses = uses.Where(u => only.IsMatch((string)u["what"] ?? "")).ToList();
            }
            var lines = new List<string>();
            foreach (var u in uses.Take(20))
                lines.Add(((string)u["file"] ?? "").Replace("Xenvious/", "") + ":" + ValueDb.Str(u["line"]) + "  " + (string)u["what"]);
            if (uses.Count > 20)
                lines.Add(string.Format(CultureInfo.CurrentCulture, T("vdb_xen_more", "+ {0} more"), uses.Count - 20));
            string suggestion = ValueDb.L((string)(r?["xenvious"] as JObject)?["empfehlung"]);
            if (!string.IsNullOrWhiteSpace(suggestion))
                lines.Add("\n" + T("vdb_xen_research", "Research suggestion") + ": " + suggestion);
            if (lines.Count == 0)
            {
                if (bit != null)
                    return;
                lines.Add(T("vdb_xen_none", "No code in Xenvious uses it."));
            }
            pill.ToolTip = new TextBlock { Text = string.Join("\n", lines), MaxWidth = 640, TextWrapping = TextWrapping.Wrap };
            ToolTipService.SetShowDuration(pill, 60000);
        }

        private static Button CopyButton(string text, string value)
        {
            var b = new Button { Content = text, Height = 32, Padding = new Thickness(12, 0, 12, 0), Margin = new Thickness(0, 0, 6, 6) };
            b.SetResourceReference(StyleProperty, "FormButton");
            b.Click += (_, __) =>
            {
                try { Clipboard.SetText(value); }
                catch (Exception ex) { Log.Debug("value db: clipboard: " + ex.Message, source: "valuedb"); }
            };
            return b;
        }

        private FrameworkElement QuestionsCard(JObject r)
        {
            var body = new StackPanel();
            var questions = (r?["offene_fragen"] as JArray)?.Select(t => ValueDb.L((string)t)).Where(s => !string.IsNullOrWhiteSpace(s)).ToList() ?? new List<string>();
            if (questions.Count == 0)
                body.Children.Add(Muted(T("vdb_q_none", "None."), new Thickness(0)));
            foreach (var q in questions)
            {
                var box = WarnBox(Text(q, 13, new Thickness(0), "TextColor"));
                box.Margin = new Thickness(0, 0, 0, 6);
                body.Children.Add(box);
            }

            var sources = new List<string>();
            string label = (string)r?["quelle_label"];
            if (!string.IsNullOrEmpty(label))
                sources.Add(label);
            foreach (var use in (r?["nutzung"] as JObject)?.Properties() ?? Enumerable.Empty<JProperty>())
            {
                var lines = ((use.Value as JObject)?["refs"] as JArray)?.OfType<JObject>().Select(x => ValueDb.Str(x["zeile"])).Where(x => x.Length > 0).ToList();
                if (lines != null && lines.Count > 0)
                    sources.Add(use.Name + ".c:" + string.Join(", ", lines));
            }
            foreach (var c in (r?["creator_refs"] as JArray)?.OfType<JObject>() ?? Enumerable.Empty<JObject>())
                sources.Add((string)c["datei"] + ":" + string.Join(", ", ValueDb.Str(c["zeilen"])));
            if (sources.Count > 0)
            {
                body.Children.Add(Caps(T("vdb_sources", "Sources"), new Thickness(0, 12, 0, 4)));
                foreach (var s in sources)
                    body.Children.Add(Muted(s, new Thickness(0, 0, 0, 3), mono: true));
            }
            return Card(T("vdb_questions", "Open questions"), null, body);
        }

        private (string Text, string Brush) ResearchStamp(JObject r)
        {
            if (r == null)
                return (T("vdb_rs_scan", "Scan only"), "FaintTextBrush");
            switch ((string)r["status"])
            {
                case "nicht_genutzt": return (T("vdb_rs_unused", "Not used by the game"), "FaintTextBrush");
                case "unklar": return (T("vdb_rs_unclear", "Unclear"), "WarnBrush");
            }
            bool open = (r["offene_fragen"] as JArray)?.Count > 0;
            return open ? (T("vdb_rs_open", "Researched · open questions"), "WarnBrush") : (T("vdb_rs_ok", "Researched"), "OkBrush");
        }

        // ----- building blocks -----

        private Border Card(string title, string note, UIElement content)
        {
            var header = new DockPanel();
            if (note != null)
            {
                var n = Muted(note, new Thickness(12, 0, 0, 0));
                n.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(n, Dock.Right);
                header.Children.Add(n);
            }
            var t = new TextBlock { Text = title };
            t.SetResourceReference(StyleProperty, "DashCardTitle");
            header.Children.Add(t);
            var bar = new Border { Child = header };
            bar.SetResourceReference(StyleProperty, "DashCardHeader");
            var card = new Border { Child = new StackPanel { Children = { bar, new Border { Padding = new Thickness(14, 10, 14, 14), Child = content } } } };
            card.SetResourceReference(StyleProperty, "DashCard");
            return card;
        }

        private static Grid TwoColumns(FrameworkElement a, FrameworkElement b)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.Children.Add(a);
            SetColumn(b, 2);
            g.Children.Add(b);
            return g;
        }

        private static Grid Pairs(double labelWidth)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(labelWidth) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            return g;
        }

        private static void Pair(Grid g, string label, string value, bool mono = false)
        {
            var v = Text(value, 13, new Thickness(0), "TextColor");
            if (mono)
            {
                v.FontFamily = Mono;
                v.FontSize = 12.5;
            }
            Pair(g, label, v);
        }

        private static void Pair(Grid g, string label, FrameworkElement value)
        {
            int row = g.RowDefinitions.Count;
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var l = new TextBlock { Text = label, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 10, 4) };
            l.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            value.Margin = new Thickness(0, 4, 0, 4);
            SetRow(l, row);
            SetRow(value, row);
            SetColumn(value, 1);
            g.Children.Add(l);
            g.Children.Add(value);
        }

        private static Border CountTile(int count, string name)
        {
            var n = new TextBlock { Text = count > 0 ? count.ToString(CultureInfo.CurrentCulture) : "–", FontSize = 16, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center };
            n.SetResourceReference(TextBlock.ForegroundProperty, count > 0 ? "TextColor" : "FaintTextBrush");
            var l = new TextBlock { Text = name, FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Center };
            l.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            var tile = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 6, 10, 7), Margin = new Thickness(0, 0, 6, 6), MinWidth = 84, Child = new StackPanel { Children = { n, l } } };
            tile.SetResourceReference(Border.BackgroundProperty, "DeepBrush");
            return tile;
        }

        private static Border WarnBox(UIElement child)
        {
            var tint = B("WarnBrush").Clone();
            tint.Opacity = 0.08;
            var edge = B("WarnBrush").Clone();
            edge.Opacity = 0.4;
            return new Border { Background = tint, BorderBrush = edge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 8, 10, 9), Child = child };
        }

        private static Border StatePill(string state, double size = 11)
        {
            var s = States.FirstOrDefault(x => x.Id == state);
            return s.Id == null ? Pill(state ?? "–", "FaintTextBrush", size) : Pill(T(s.Key, s.Fallback), s.Brush, size);
        }

        private static Border Pill(string text, string brush, double size = 11)
        {
            var tint = B(brush);
            var fill = tint.Clone();
            fill.Opacity = 0.18;
            return new Border
            {
                CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 1, 7, 2), Background = fill,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left,
                Child = new TextBlock { Text = text, FontSize = size, FontWeight = FontWeights.Bold, Foreground = tint },
            };
        }

        private static Border TagChip(string text)
        {
            var t = new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold };
            t.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            var b = new Border { CornerRadius = new CornerRadius(11), Padding = new Thickness(9, 2, 9, 3), Margin = new Thickness(0, 0, 6, 4), BorderThickness = new Thickness(1), Child = t };
            b.SetResourceReference(Border.BackgroundProperty, "DeepBrush");
            b.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
            return b;
        }

        private static TextBlock CardCaps(string text)
        {
            var t = Caps(text, new Thickness(0));
            t.FontSize = 12.5;
            return t;
        }

        private static TextBlock Caps(string text, Thickness margin)
        {
            var t = new TextBlock { Text = text.ToUpper(CultureInfo.CurrentCulture), FontSize = 11, FontWeight = FontWeights.Bold, Margin = margin, VerticalAlignment = VerticalAlignment.Center };
            t.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            return t;
        }

        private static TextBlock Text(string text, double size, Thickness margin, string brush)
        {
            var t = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, Margin = margin, LineHeight = size * 1.45 };
            t.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return t;
        }

        private static TextBlock Muted(string text, Thickness margin, bool mono = false)
        {
            var t = new TextBlock { Text = text, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = margin };
            if (mono)
            {
                t.FontFamily = Mono;
                t.FontSize = 12;
            }
            t.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            return t;
        }

        private static string Lines(JToken list) =>
            string.Join("\n", (list as JArray)?.Select(t => (string)t).Where(s => !string.IsNullOrEmpty(s)) ?? Enumerable.Empty<string>());
    }
}
