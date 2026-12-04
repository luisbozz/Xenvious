using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using static Xenvious.GTA.Offsets.Editor;

namespace Xenvious
{
    // Part of MainWindow: the location page's "Location" card (shape tiles, the fields of that shape, a map
    // preview of the shape) and its Checkpoint, Vehicle and Display tabs.
    public partial class MainWindow
    {
        private bool _gotoLoading;
        // Slider drags change the points many times a second; the centre and the map follow once
        // the values rest for a moment instead of after every step (each step reads and writes game memory).
        private DispatcherTimer _gotoSettle;
        private int _gotoCentreFor = -1;
        private ToggleButton _gotoSphere, _gotoBox;
        private TextBox _gotoRadius;
        private FrameworkElement _gotoCentreRow, _gotoRadiusRow, _gotoStartRow, _gotoEndRow, _gotoWidthRow;
        private readonly JobMap _gotoMap = new JobMap();
        private readonly List<ToggleButton> _gotoLooks = new List<ToggleButton>();

        // Same pictures as the play area shapes.
        private const string IconSphere = "M5,10 A8,8 0 1 1 21,10 A8,8 0 1 1 5,10 M5,10 A8,3 0 1 0 21,10";
        private const string IconAngledBox = "M8,3 L24,8 L20,19 L4,14 Z";

        // Checkpoint looks in the order of ddgotocpvariation: none, 1-3 arrows, lap marker, finish marker.
        private static readonly string[] GotoLookIcons =
        {
            "M12,4 A8,8 0 1 1 11.99,4",
            "M6,15 L12,9 L18,15",
            "M6,12 L12,6 L18,12 M6,18 L12,12 L18,18",
            "M6,9 L12,4 L18,9 M6,14 L12,9 L18,14 M6,19 L12,14 L18,19",
            "M19,12 A7,7 0 1 1 16,6.3 M16,2.5 L16,6.5 L20,6.5",
            "M6,21 L6,4 L18,4 L15,8 L18,12 L6,12",
            "M4,12 A8,8 0 1 1 20,12 A8,8 0 1 1 4,12 M8,12 A4,4 0 1 1 16,12 A4,4 0 1 1 8,12",
        };

        /// <summary>
        /// Which field holds the checkpoint look: the classic controller (dlcrel below 2) reads lcbs2 bits 0-4,
        /// the 2020 and v3 controllers only lcrscp (0 none, 1-5 the same looks, 6 checkpoint type 66).
        /// The Public Mission Creator edits lcrscp, so bits set there are not what its jobs use.
        /// Unknown release: both are written.
        /// </summary>
        private static int GotoLookRelease => WeaponPickups.ControllerRelease();

        private static Binding TrBinding(string key, string fallback) => new Binding("Translation[" + key + "]") { FallbackValue = fallback };

        private TextBlock FieldLabelOf(string key, string fallback)
        {
            var label = new TextBlock { Style = (Style)FindResource("FieldLabel") };
            label.SetBinding(TextBlock.TextProperty, TrBinding(key, fallback));
            return label;
        }

        private ToggleButton PictureTile(BindingBase text, string icon)
        {
            var panel = new StackPanel();
            var path = new System.Windows.Shapes.Path { Data = Geometry.Parse(icon), StrokeThickness = 1.5, Width = 30, Height = 24, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center };
            path.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new Binding("Foreground") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(ToggleButton), 1) });
            panel.Children.Add(path);
            var label = new TextBlock { FontSize = 13.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 4, 0, 0) };
            label.SetBinding(TextBlock.TextProperty, text);
            panel.Children.Add(label);
            return new ToggleButton { Style = (Style)FindResource("ChoiceTile"), Content = panel, Margin = new Thickness(0, 0, 6, 6) };
        }

        /// <summary>Removes <paramref name="control"/> and the field label right before it from their panel.</summary>
        private static void DetachWithLabel(FrameworkElement control)
        {
            if (control.Parent is Panel panel)
            {
                int at = panel.Children.IndexOf(control);
                if (at > 0 && panel.Children[at - 1] is TextBlock label)
                    panel.Children.Remove(label);
            }
            Detach(control);
        }

        /// <summary>The direct child of <paramref name="panel"/> that holds <paramref name="inside"/>.</summary>
        private static FrameworkElement RowIn(Panel panel, FrameworkElement inside)
        {
            DependencyObject at = inside;
            while (at != null && LogicalTreeHelper.GetParent(at) != panel)
                at = LogicalTreeHelper.GetParent(at);
            return at as FrameworkElement;
        }

        private static Panel ChipsOf(params CheckBox[] boxes)
        {
            var panel = new StackPanel();
            foreach (var box in boxes)
                if (box.Parent is Grid row)
                    panel.Children.Add(Detach(row));
            return panel;
        }

        /// <summary>
        /// Before the page is arranged: the checkpoint look (picture tiles), the flags, the vehicle switches and
        /// "show distance" leave the old "Other" card and become the first tabs of the options card.
        /// </summary>
        private (FrameworkElement Body, string Key, string Fallback)[] BuildGotoTabs()
        {
            var checkpoint = new StackPanel();
            checkpoint.Children.Add(FieldLabelOf("goto_cp_look", "Look"));
            var looks = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, -6, 6) };
            for (int i = 0; i < GotoLookIcons.Length; i++)
            {
                int pick = i;
                BindingBase text;
                if (i < ddgotocpvariation.Items.Count)
                {
                    var item = (ComboBoxItem)ddgotocpvariation.Items[i];
                    text = BindingOperations.GetBinding(item, ContentControl.ContentProperty) ?? new Binding { Source = item.Content };
                }
                else
                    // lcrscp 6: the creator's label FMMC_LOC_CHKW has no game text; the controller makes checkpoint type 66.
                    text = TrBinding("goto_cp_type66", "Type 66");
                var tile = PictureTile(text, GotoLookIcons[i]);
                tile.Click += (_, __) =>
                {
                    int index = ddgotono.SelectedIndex;
                    if (index >= 0 && m.IsProcOpen)
                    {
                        int rel = GotoLookRelease;
                        if (rel < 2 && pick < ddgotocpvariation.Items.Count)
                            ddgotocpvariation.SelectedIndex = pick;
                        if ((rel < 0 || rel >= 2) && GTA.Offsets.Editor.Locations.lcrscp != 0)
                            new Global(GTA.Offsets.Editor.Locations.lcrscp + GTA.Offsets.Editor.Locations.NEXT * index).SetInt(pick);
                    }
                    SyncGotoLooks();
                };
                _gotoLooks.Add(tile);
                looks.Children.Add(tile);
            }
            checkpoint.Children.Add(looks);
            // The dropdown stays (hidden) as the writer of lcbs2 bits 0-4; the tiles follow it.
            DetachWithLabel(ddgotocpvariation);
            ddgotocpvariation.Visibility = Visibility.Collapsed;
            ddgotocpvariation.SelectionChanged += (_, __) => SyncGotoLooks();
            checkpoint.Children.Add(ddgotocpvariation);
            checkpoint.Children.Add(FieldLabelOf("goto_flags", "Flags"));
            var flags = ChipsOf(cbgotocf, cbgotobf, cbgotosncp);
            RowsToChips(flags);
            checkpoint.Children.Add(flags);

            var vehicle = ChipsOf(cbgotoexitveh, cbgotostopveh);
            RowsToChips(vehicle);

            var display = new StackPanel();
            display.Children.Add(FieldLabelOf("gotosd", "Show Distance"));
            var teams = ChipsOf(cbgotosdt1, cbgotosdt2, cbgotosdt3, cbgotosdt4);
            RowsToChips(teams);
            display.Children.Add(teams);

            return new (FrameworkElement, string, string)[]
            {
                (checkpoint, "goto_tab_cp", "Checkpoint"),
                (vehicle, "goto_tab_vehicle", "Vehicle"),
                (display, "goto_tab_display", "Display"),
            };
        }

        /// <summary>
        /// After the page is arranged: the compact placement card becomes the "Location" card with the shape
        /// tiles, only the fields of the picked shape and a square map preview of the shape.
        /// </summary>
        private void FinishGotoShape()
        {
            var section = AncestorOf<SectionCard>(tbgotostartx);
            if (section == null || !(section.Content is Panel fields))
                return;
            // The card is wide enough for the label above the boxes; each label and its boxes become one unit.
            _gotoStartRow = LabelledUnit(fields, tbgotostartx);
            _gotoEndRow = LabelledUnit(fields, tbgotoendx);
            _gotoCentreRow = LabelledUnit(fields, tbgotolocx);
            if (_gotoStartRow == null || _gotoEndRow == null || _gotoCentreRow == null)
                return;
            if (_gotoCentreRow is Panel centre && centre.Children.OfType<TextBlock>().FirstOrDefault() is TextBlock centreLabel)
                centreLabel.SetBinding(TextBlock.TextProperty, TrBinding("goto_centre", "Centre"));

            // Radius and width are set with the sliders of the play area editor (AreaEditor); their boxes stay
            // hidden as the writers (radius: sz0, width: locaaw). The box editor also sets the length and the
            // height above the ground (the Z of the two points, like the creator's box height).
            _gotoRadius = new TextBox { Style = (Style)FindResource("Watermark"), IsEnabled = false };
            DetachWithLabel(tbgotowidth);
            var writers = new StackPanel { Visibility = Visibility.Collapsed };
            writers.Children.Add(_gotoRadius);
            writers.Children.Add(tbgotowidth);
            var sphereEditor = new AreaEditor { Kind = AreaShape.Sphere, Compact = true };
            // A sphere has one point; the editor wants two, so the centre stands for both.
            sphereEditor.Attach(tbgotolocx, tbgotolocy, tbgotolocz, tbgotolocx, tbgotolocy, tbgotolocz, _gotoRadius);
            var boxEditor = new AreaEditor { Kind = AreaShape.AngledBox, Compact = true };
            boxEditor.Attach(tbgotostartx, tbgotostarty, tbgotostartz, tbgotoendx, tbgotoendy, tbgotoendz, tbgotowidth);
            Btngotogetstart.Click += (_, __) => boxEditor.StartPicked();
            Btngotogetend.Click += (_, __) => boxEditor.EndPicked();
            _gotoRadiusRow = sphereEditor;
            _gotoWidthRow = boxEditor;

            fields.Children.Clear();
            foreach (var row in new[] { _gotoCentreRow, _gotoStartRow, _gotoEndRow })
                fields.Children.Add(row);

            var body = new StackPanel();
            section.Content = null;
            section.SetBinding(SectionCard.TitleProperty, TrBinding("loc", "Location"));
            body.Children.Add(FieldLabelOf("goto_shape", "Shape"));
            var tiles = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, -6, 6) };
            _gotoSphere = PictureTile(TrBinding("sphere", "Sphere"), IconSphere);
            _gotoBox = PictureTile(TrBinding("goto_box", "Angled box"), IconAngledBox);
            tiles.Children.Add(_gotoSphere);
            tiles.Children.Add(_gotoBox);
            body.Children.Add(tiles);
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.Children.Add(fields);
            Grid.SetColumn(_gotoMap, 2);
            grid.Children.Add(_gotoMap);
            body.Children.Add(grid);
            sphereEditor.Margin = boxEditor.Margin = new Thickness(0, 6, 0, 0);
            body.Children.Add(sphereEditor);
            body.Children.Add(boxEditor);
            body.Children.Add(writers);
            // The dropdown stays (hidden) as the writer of the creator's area type; the tiles follow it.
            DetachWithLabel(ddgotovariation);
            ddgotovariation.Visibility = Visibility.Collapsed;
            body.Children.Add(ddgotovariation);
            section.Content = body;
            CompactPlacement(section, fields, _gotoMap);
            // Fit the whole shape instead of following one point.
            _gotoMap.FollowLargest = false;
            _gotoMap.MinSpan = 3;

            _gotoSphere.Click += (_, __) => PickGotoShape(false);
            _gotoBox.Click += (_, __) => PickGotoShape(true);
            ddgotovariation.SelectionChanged += (_, __) => ShowGotoShape();
            _gotoRadius.TextChanged += (_, __) =>
            {
                int index = ddgotono.SelectedIndex;
                if (_gotoLoading || index < 0 || !m.IsProcOpen)
                    return;
                // Like the creator: the sphere radius is the first team's entry (sz0).
                new Global(GTA.Offsets.Editor.Locations.sz + GTA.Offsets.Editor.Locations.NEXT * index).SetFloat(_gotoRadius.Text);
                QueueGotoMap();
            };
            foreach (var box in new[] { tbgotostartx, tbgotostarty, tbgotostartz, tbgotoendx, tbgotoendy, tbgotoendz })
                box.TextChanged += (_, __) =>
                {
                    if (!_gotoLoading && ddgotovariation.SelectedIndex == 1)
                        _gotoCentreFor = ddgotono.SelectedIndex;
                    QueueGotoMap();
                };
            foreach (var box in new[] { tbgotolocx, tbgotolocy, tbgotowidth })
                box.TextChanged += (_, __) => QueueGotoMap();
            ShowGotoShape();
        }

        private float GotoFloat(long field) =>
            new Global(field + GTA.Offsets.Editor.Locations.NEXT * ddgotono.SelectedIndex).Get<float>();

        /// <summary>
        /// Box points and width of a location set to sphere in this session, so switching back restores the
        /// box (the sphere has to clear the points). Kept with the centre at that time: after locations are
        /// added or deleted the same index can be another location, which then gets no restore.
        /// </summary>
        private readonly Dictionary<int, (float CentreX, float CentreY, float[] Box)> _gotoBoxBackup = new Dictionary<int, (float, float, float[])>();

        private TextBox[] GotoBoxFields() => new[] { tbgotostartx, tbgotostarty, tbgotostartz, tbgotoendx, tbgotoendy, tbgotoendz, tbgotowidth };

        private void PickGotoShape(bool box)
        {
            if (ddgotono.SelectedIndex < 0 || !m.IsProcOpen)
            {
                ShowGotoShape();
                return;
            }
            if (!box)
            {
                int index = ddgotono.SelectedIndex;
                var points = new[] { Locations.locaa1x, Locations.locaa1y, Locations.locaa1z, Locations.locaa2x, Locations.locaa2y, Locations.locaa2z, Locations.locaaw }
                    .Select(GotoFloat).ToArray();
                if (points[0] != 0 || points[1] != 0 || points[3] != 0 || points[4] != 0)
                    _gotoBoxBackup[index] = (GotoFloat(Locations.locx), GotoFloat(Locations.locy), points);
                ddgotovariation.SelectedIndex = 0;
                // The creator clears both box points for a sphere: the controller treats any location
                // whose two points are set as a box, whatever the area type says.
                _gotoLoading = true;
                foreach (var tb in GotoBoxFields().Take(6))
                    tb.Text = "0";
                _gotoLoading = false;
                if (GotoFloat(Locations.sz) <= 0)
                    _gotoRadius.Text = "5";
            }
            else
            {
                ddgotovariation.SelectedIndex = 1;
                int index = ddgotono.SelectedIndex;
                bool noPoints = GotoFloat(Locations.locaa1x) == 0 && GotoFloat(Locations.locaa1y) == 0 && GotoFloat(Locations.locaa2x) == 0 && GotoFloat(Locations.locaa2y) == 0;
                _gotoLoading = true;
                if (noPoints && _gotoBoxBackup.TryGetValue(index, out var backup)
                    && Math.Abs(backup.CentreX - GotoFloat(Locations.locx)) < 0.01f && Math.Abs(backup.CentreY - GotoFloat(Locations.locy)) < 0.01f)
                {
                    // Back to the box this location had before it was made a sphere.
                    var fields = GotoBoxFields();
                    for (int i = 0; i < fields.Length; i++)
                        fields[i].Text = backup.Box[i].ToString();
                }
                else if (noPoints)
                {
                    // A box has to have two points to count in game; start with one as long as the sphere
                    // was wide, along X through its centre (the creator raises the end at least 1.5 m).
                    float cx = GotoFloat(Locations.locx), cy = GotoFloat(Locations.locy), cz = GotoFloat(Locations.locz);
                    float size = Math.Max(GotoFloat(Locations.sz), 5f);
                    tbgotostartx.Text = (cx - size).ToString();
                    tbgotostarty.Text = cy.ToString();
                    tbgotostartz.Text = cz.ToString();
                    tbgotoendx.Text = (cx + size).ToString();
                    tbgotoendy.Text = cy.ToString();
                    tbgotoendz.Text = (cz + 3f).ToString();
                    if (GotoFloat(Locations.locaaw) <= 0)
                        tbgotowidth.Text = (size * 2).ToString();
                }
                // Centre to the middle once all points are written, not after each single field.
                _gotoLoading = false;
                SyncGotoCentre();
            }
            ShowGotoShape();
        }

        /// <summary>For a box the creator keeps the location point in the middle of the two box points (blip, GPS).</summary>
        private void SyncGotoCentre()
        {
            if (_gotoLoading || ddgotovariation.SelectedIndex != 1 || ddgotono.SelectedIndex < 0 || !m.IsProcOpen)
                return;
            float x1 = GotoFloat(Locations.locaa1x), y1 = GotoFloat(Locations.locaa1y), z1 = GotoFloat(Locations.locaa1z);
            float x2 = GotoFloat(Locations.locaa2x), y2 = GotoFloat(Locations.locaa2y), z2 = GotoFloat(Locations.locaa2z);
            if ((x1 == 0 && y1 == 0) || (x2 == 0 && y2 == 0))
                return;
            tbgotolocx.Text = ((x1 + x2) / 2).ToString();
            tbgotolocy.Text = ((y1 + y2) / 2).ToString();
            tbgotolocz.Text = ((z1 + z2) / 2).ToString();
        }

        /// <summary>After GetGoto: the radius, the picked shape and the look tiles of the selected location.</summary>
        private void LoadGotoShape()
        {
            if (_gotoRadius == null)
                return;
            int index = ddgotono.SelectedIndex;
            _gotoLoading = true;
            _gotoRadius.IsEnabled = index >= 0;
            _gotoRadius.Text = index >= 0 && m.IsProcOpen ? GotoFloat(GTA.Offsets.Editor.Locations.sz).ToString() : "";
            _gotoLoading = false;
            _gotoCentreFor = -1;
            ShowGotoShape();
            SyncGotoLooks();
            QueueGotoMap();
        }

        private void ShowGotoShape()
        {
            if (_gotoSphere == null)
                return;
            bool enabled = ddgotono.SelectedIndex >= 0;
            bool box = ddgotovariation.SelectedIndex == 1;
            _gotoSphere.IsEnabled = _gotoBox.IsEnabled = enabled;
            _gotoSphere.IsChecked = enabled && !box;
            _gotoBox.IsChecked = enabled && box;
            var sphereRows = box ? Visibility.Collapsed : Visibility.Visible;
            var boxRows = box ? Visibility.Visible : Visibility.Collapsed;
            _gotoCentreRow.Visibility = _gotoRadiusRow.Visibility = sphereRows;
            _gotoStartRow.Visibility = _gotoEndRow.Visibility = _gotoWidthRow.Visibility = boxRows;
            QueueGotoMap();
        }

        private void SyncGotoLooks()
        {
            int index = ddgotono.SelectedIndex;
            bool enabled = index >= 0;
            int rel = GotoLookRelease;
            bool newField = rel >= 2 && GTA.Offsets.Editor.Locations.lcrscp != 0;
            int look = ddgotocpvariation.SelectedIndex;
            if (newField && enabled && m.IsProcOpen)
                look = new Global(GTA.Offsets.Editor.Locations.lcrscp + GTA.Offsets.Editor.Locations.NEXT * index).Get<int>();
            for (int i = 0; i < _gotoLooks.Count; i++)
            {
                _gotoLooks[i].IsEnabled = enabled;
                _gotoLooks[i].IsChecked = enabled && look == i;
                // Type 66 exists only for the 2020 and v3 controllers.
                if (i >= ddgotocpvariation.Items.Count)
                    _gotoLooks[i].Visibility = rel < 2 && rel >= 0 ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        private void QueueGotoMap()
        {
            if (_gotoSphere == null)
                return;
            if (_gotoSettle == null)
            {
                _gotoSettle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
                _gotoSettle.Tick += (_, __) =>
                {
                    _gotoSettle.Stop();
                    // Only for the location whose points were edited (not one selected since).
                    if (_gotoCentreFor >= 0 && _gotoCentreFor == ddgotono.SelectedIndex)
                        SyncGotoCentre();
                    _gotoCentreFor = -1;
                    UpdateGotoMap();
                };
            }
            _gotoSettle.Stop();
            _gotoSettle.Start();
        }

        /// <summary>Label and boxes of one point (label above): a unit in <paramref name="fields"/>, without the X/Y/Z captions.</summary>
        private FrameworkElement LabelledUnit(Panel fields, FrameworkElement inside)
        {
            var row = RowIn(fields, inside);
            if (row == null)
                return null;
            int at = fields.Children.IndexOf(row);
            var unit = new StackPanel();
            var label = at > 0 ? fields.Children[at - 1] as TextBlock : null;
            if (label != null)
            {
                fields.Children.Remove(label);
                unit.Children.Add(label);
            }
            fields.Children.Remove(row);
            row.Margin = new Thickness(0, 0, 0, 10);
            unit.Children.Add(row);
            var axis = TryFindResource("FieldAxis");
            foreach (var caption in LogicalDescendants(row).OfType<TextBlock>().Where(t => t.Style == axis))
                caption.Visibility = Visibility.Collapsed;
            return unit;
        }

        /// <summary>The selected location's shape on the map: a circle as wide as the radius, or the box as a band as wide as its width.</summary>
        private void UpdateGotoMap()
        {
            var markers = new List<JobMap.Marker>();
            var bands = new List<JobMap.Band>();
            if (m.IsProcOpen && ddgotono.SelectedIndex >= 0 && Locations.locx != 0)
            {
                var accent = ThemeBrush("AccentBrush");
                var none = Brushes.Transparent;
                if (ddgotovariation.SelectedIndex == 1)
                {
                    float x1 = GotoFloat(Locations.locaa1x), y1 = GotoFloat(Locations.locaa1y), x2 = GotoFloat(Locations.locaa2x), y2 = GotoFloat(Locations.locaa2y);
                    float half = Math.Max(GotoFloat(Locations.locaaw), 1f) / 2;
                    bands.Add(new JobMap.Band(x1, y1, x2, y2, half * 2, accent));
                    markers.Add(new JobMap.Marker(x1, y1, accent, 6));
                    markers.Add(new JobMap.Marker(x2, y2, accent, 6));
                    // Invisible points at the edges, so the view fits the whole band.
                    foreach (var (x, y) in new[] { (x1, y1), (x2, y2) })
                    {
                        markers.Add(new JobMap.Marker(x - half, y - half, none, 0));
                        markers.Add(new JobMap.Marker(x + half, y + half, none, 0));
                    }
                }
                else
                {
                    float cx = GotoFloat(Locations.locx), cy = GotoFloat(Locations.locy);
                    float radius = Math.Max(GotoFloat(Locations.sz), 1f);
                    bands.Add(new JobMap.Band(cx, cy, cx + 0.01, cy, radius * 2, accent, round: true));
                    markers.Add(new JobMap.Marker(cx, cy, accent, 6));
                    markers.Add(new JobMap.Marker(cx - radius, cy - radius, none, 0));
                    markers.Add(new JobMap.Marker(cx + radius, cy + radius, none, 0));
                }
            }
            _gotoMap.SetBands(bands);
            _gotoMap.SetMarkers(markers);
        }
    }
}
