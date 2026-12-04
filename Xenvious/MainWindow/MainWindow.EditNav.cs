using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Xenvious
{
    // Part of MainWindow: the Edit side list (pages per creator, sub-pages, search, back, script patch status).
    public partial class MainWindow
    {
        // Creator letters: R race, L LTS, C capture, D deathmatch, S survival, M other missions.
        private const string AllCreators = "RLCDSM";

        /// <summary>One entry of the side list. A sub-page opens through the button that used
        /// to switch it on the page itself, so whatever that click did still happens.</summary>
        private sealed class EditNavEntry
        {
            public string Key;
            public string Fallback;
            public string Icon;
            public int Group;               // 0 place, 1 job type
            public string Creators;
            public TabItem Page;
            public Action Open;
            public List<EditNavSub> Subs = new List<EditNavSub>();
        }

        private sealed class EditNavSub
        {
            public string Label;            // null: take the button's own text
            public Button Button;           // the page's own switch button, clicked for us
            public Action Open;             // instead of Button, e.g. a page of its own
            public TabItem Page;            // for Open: the page that counts as this sub-page
            public Func<int> Count;         // entries of this sub-page in the job, shown as a badge
            public string Icon;             // geometry key; null: no icon (the parent's in favourites)
            public string Id;               // Mission: place in the layouts below, and the favourite id
        }

        private List<EditNavEntry> _editNav;
        private string _editNavCreator;

        /// <summary>Script name of the creator the player is in ("fm_lts_creator" ...), null outside.</summary>
        internal string CurrentCreatorScript => _editNavCreator;
        private EditNavEntry _editNavEntry;
        private EditNavSub _editNavSub;
        private (EditNavEntry Entry, EditNavSub Sub)? _editNavBack;
        private bool _editNavCollapsed;
        // Entries whose sub-pages are shown: opening another page leaves them open.
        private readonly HashSet<EditNavEntry> _editNavOpen = new HashSet<EditNavEntry>();

        private List<EditNavEntry> EditNav => _editNav ?? (_editNav = BuildEditNav());

        private List<EditNavEntry> BuildEditNav()
        {
            EditNavEntry Page(string key, string fallback, string icon, int group, string creators, TabItem page, Action open, params EditNavSub[] subs)
            {
                var entry = new EditNavEntry { Key = key, Fallback = fallback, Icon = icon, Group = group, Creators = creators, Page = page, Open = open };
                entry.Subs.AddRange(subs);
                return entry;
            }
            EditNavSub Sub(Button button, string icon = null) => new EditNavSub { Button = button, Icon = icon };
            EditNavSub Mission(string id, Button button, string icon, Func<int> count = null) => new EditNavSub { Id = id, Button = button, Icon = icon, Count = count };
            EditNavSub CapturePage(string id, Button button, string key, string fallback) => new EditNavSub
            {
                Id = id, Button = button, Page = PageCapture, Icon = "EditIconCapture",
                Label = key == null ? null : TranslateOr(key, fallback),
                Open = () => { BtnSectionObj_Click(null, null); ClickButton(button); },
            };

            return new List<EditNavEntry>
            {
                Page("props", "Props", "EditIconProps", 0, AllCreators, PageProps, () => BtnSectionProps_Click(null, null),
                    Sub(BtnNormalProps), Sub(BtnDynamicProps),
                    // Fixtures have a page of their own; they belong with the props.
                    new EditNavSub { Label = TranslateOr("editnav_fixtures", "Fixtures"), Open = () => BtnSectioncentity_Click(null, null), Page = Pagecentity },
                    Sub(BtnModdedProps), Sub(BtnAdvancedPropPlacement)),
                Page("vehicles", "Vehicles", "EditIconVehicle", 0, AllCreators, PageVehicle, () => BtnSectionVeh_Click(null, null)),
                Page("weapons", "Weapons", "EditIconWeapon", 0, AllCreators, PageWeapon, () => BtnSectionWeap_Click(null, null)),
                // Actors and doors exist in every creator except the race creator.
                Page("actor", "Actors", "EditIconActor", 0, "LCDSM", PageActor, () => BtnSectionActor_Click(null, null)),
                Page("doors", "Doors", "EditIconDoor", 0, "LCDSM", PageDoors, () => BtnSectionDoors_Click(null, null)),
                Page("zones", "Zones", "EditIconZone", 0, AllCreators, PageZone, () => BtnSectionZone_Click(null, null)),

                Page("mission", "Mission", "EditIconMission", 1, "LCM", PageMission, () => BtnSectionMission_Click(null, null),
                    new EditNavSub { Id = "rules", Label = TranslateOr("rl_page", "Rules"), Open = OpenRules, Page = PageMission, Icon = "EditIconRules" },
                    Mission("general", BtnMissionGeneral, "EditIconGeneral"), Mission("teams", BtnMissionTeamSettings, "EditIconTeams"),
                    Mission("players", BtnMissionPlayerSettings, "EditIconPlayer"),
                    Mission("pa", BtnMissionPA, "EditIconPlayArea"), Mission("tp", BtnMissionTPM, "EditIconTeleportMarker"),
                    Mission("kill", BtnMissionKill, "EditIconKill", () => GlobalCount(GTA.Offsets.Editor.Kill.number)),
                    Mission("gc", BtnMissionGC, "EditIconGangChase", GangChaseRuleCount),
                    Mission("ot", BtnMissionotzone, "EditIconOvertime", () => GlobalCount(GTA.Offsets.Editor.otzone.number)),
                    Mission("blips", BtnMissionBlips, "EditIconBlip", () => GlobalCount(GTA.Offsets.Editor.ddblip.number)),
                    Mission("inv", BtnSectionInventory, "EditIconInventory"), Mission("sms", BtnSectionSMS, "EditIconSms", SmsCount),
                    Mission("goto", BtnSectionGoto, "EditIconGoto", () => GlobalCount(GTA.Offsets.Editor.Locations.number)),
                    Mission("test", BtnSectionTest, "EditIconTest"),
                    // The capture objects work in the LTS and mission controllers too, so the
                    // Capture page is part of Mission instead of a page of its own.
                    CapturePage("capture", BtnCaptureGeneral, "editnav_capture_settings", "Capture Settings"),
                    CapturePage("objects", BtnCaptureObjects, "editnav_objects", "Objects"),
                    CapturePage("delivery", BtnCaptureDelivery, null, null),
                    new EditNavSub { Id = "ipl", Button = BtnMissionInterior, Icon = "EditIconInterior", Label = TranslateOr("editnav_interiors", "Interiors (IPL)") },
                    new EditNavSub { Id = "menubs", Button = BtnMissionMenubs, Icon = "EditIconBits", Label = TranslateOr("editnav_menubits", "Menu bits (raw)") }),
                Page("race", "Race", "EditIconRace", 1, "R", PageRace, () => BtnSectionRace_Click(null, null),
                    Sub(BtnRaceGeneral), Sub(BtnRaceCheckpoints), Sub(BtnRaceAVEH), Sub(BtnRaceTune, "EditIconVehicle"), Sub(BtnRaceArena)),
                Page("deathmatch", "Deathmatch", "EditIconDeathmatch", 1, "D", PageDeathmatch, () => BtnSectionDeathmatch_Click(null, null)),
                Page("survival", "Survival", "EditIconSurvival", 1, "S", PageSurvival, () => BtnSectionSurvival_Click(null, null)),
            };
        }

        private static void ClickButton(Button button)
        {
            button?.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
        }

        private static string CreatorLetter(string creator)
        {
            switch (creator)
            {
                case "fm_race_creator": return "R";
                case "fm_lts_creator": return "L";
                case "fm_capture_creator": return "C";
                case "fm_deathmatch_creator": return "D";
                case "fm_survival_creator": return "S";
                case "public_mission_creator": return "M";
                default: return "";
            }
        }

        private string CreatorNames(string letters)
        {
            var names = new List<string>();
            foreach (char c in letters)
            {
                switch (c)
                {
                    case 'R': names.Add(TranslateOr("race", "Race")); break;
                    case 'L': names.Add("LTS"); break;
                    case 'C': names.Add(TranslateOr("jobsubtype_mission_capture", "Capture")); break;
                    case 'D': names.Add(TranslateOr("deathmatch", "Deathmatch")); break;
                    case 'S': names.Add(TranslateOr("survival", "Survival")); break;
                    case 'M': names.Add(TranslateOr("mission", "Mission")); break;
                }
            }
            return string.Join(", ", names);
        }

        // Outside a creator every page fits; inside, only the ones this creator has.
        private bool EditNavFits(EditNavEntry entry)
        {
            string letter = CreatorLetter(_editNavCreator ?? "");
            return letter.Length == 0 || entry.Creators.Contains(letter);
        }

        // The race creator has no mission menu, but the mission options (team, kill, gang chase ...)
        // are job data that still works there; they are listed greyed out.
        private bool EditNavGreyed(EditNavEntry entry)
            => CreatorLetter(_editNavCreator ?? "") == "R" && entry.Key == "mission";

        /// <summary>Called once a second from the dashboard status; rebuilds when the creator changes.</summary>
        private void UpdateEditNav(string creator)
        {
            if (_editNavCreator == creator && EditNavList.Children.Count > 0)
            {
                string counts = EditNavCountKey();
                if (counts != _editNavCounts)
                {
                    _editNavCounts = counts;
                    RenderEditNav();
                }
                UpdateEditScriptStatus();
                return;
            }
            _editNavCreator = creator;
            _editNavUnusedOpen = false;
            OpenOwnJobType(creator);
            HideInnerSwitchers();
            RenderEditNav();
            UpdateEditScriptStatus();
        }

        // The job type page of the open creator shows its sub-pages from the start; the one
        // opened for the previous creator folds away again. Capture has its own page besides
        // Mission, so the page made for fewer creators wins.
        private EditNavEntry _editNavOwnType;

        private void OpenOwnJobType(string creator)
        {
            string letter = CreatorLetter(creator ?? "");
            var own = letter.Length == 0 ? null : EditNav
                .Where(e => e.Group == 1 && e.Creators.Contains(letter))
                .OrderBy(e => e.Creators.Length)
                .FirstOrDefault();
            if (_editNavOwnType != null && _editNavOwnType != own && _editNavOwnType != _editNavEntry)
                _editNavOpen.Remove(_editNavOwnType);
            if (own != null)
                _editNavOpen.Add(own);
            _editNavOwnType = own;
        }

        // The pages still carry their own list of sub-page buttons on the left; the side
        // list replaces it, so that column is folded away (the buttons stay usable from code).
        private bool _innerSwitchersHidden;

        private void HideInnerSwitchers()
        {
            if (_innerSwitchersHidden)
                return;
            _innerSwitchersHidden = true;
            foreach (var inner in new[] { PageInnerProps, PageInnerRace, PageInnerMission, PageInnerCapture, PageInnerDM, PageInnerSurvival })
            {
                // The page grid is the first ancestor with the three columns (buttons, line, pages);
                // on Mission the TabControl sits one Grid deeper.
                FrameworkElement element = inner;
                Grid grid = null;
                while (element?.Parent is FrameworkElement parent)
                {
                    if (parent is Grid candidate && candidate.ColumnDefinitions.Count >= 3 && Grid.GetColumn(element) == 2)
                    {
                        grid = candidate;
                        break;
                    }
                    element = parent;
                }
                if (grid == null)
                    continue;
                grid.ColumnDefinitions[0].Width = new GridLength(0);
                grid.ColumnDefinitions[1].Width = new GridLength(0);
                element.Margin = new Thickness(0);
                foreach (UIElement child in grid.Children)
                {
                    if (Grid.GetColumn(child) < 2)
                        child.Visibility = Visibility.Collapsed;
                }
            }
        }

        private void RenderEditNav()
        {
            EditNavList.Children.Clear();
            string[] groups =
            {
                TranslateOr("editnav_grp_place", "Place"),
                TranslateOr("editnav_grp_rules", "Job type"),
            };
            RenderFavorites();
            for (int group = 0; group < groups.Length; group++)
            {
                // Pages of other creators stay listed and usable, only greyed, so the list does
                // not change shape between creators.
                var entries = EditNav.Where(e => e.Group == group).ToList();
                if (entries.Count == 0)
                    continue;
                if (!_editNavCollapsed)
                    EditNavList.Children.Add(new TextBlock { Text = groups[group], Style = (Style)FindResource("SideNavGroup") });
                else
                    EditNavList.Children.Add(CollapsedGroupHead(Geometry.Parse(GroupIcons[group]), groups[group]));

                foreach (var entry in entries)
                {
                    var button = NavEntryButton(entry);
                    if (EditNavGreyed(entry))
                    {
                        button.Opacity = 0.5;
                        button.ToolTip = TranslateOr("editnav_other_creator", "Not part of this creator's menu; the values still work.");
                    }
                    else if (!EditNavFits(entry))
                    {
                        button.Opacity = 0.5;
                        button.ToolTip = string.Format(CultureInfo.CurrentCulture,
                            TranslateOr("editnav_for_creator", "Settings for another creator: {0}."), CreatorNames(entry.Creators));
                    }
                    EditNavList.Children.Add(WithStar(button, FavoriteId(entry, null)));
                    if (!_editNavCollapsed && _editNavOpen.Contains(entry) && entry.Subs.Count > 0)
                        EditNavList.Children.Add(NavSubList(entry));
                }
            }
        }

        private Button NavEntryButton(EditNavEntry entry)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(NavIcon(entry.Icon));
            string label = TranslateOr(entry.Key, entry.Fallback);
            if (!_editNavCollapsed)
                content.Children.Add(new TextBlock { Text = label, Style = (Style)FindResource("NavLabel") });

            var button = new Button
            {
                Style = (Style)FindResource("SideNavButton"),
                Content = content,
                Tag = entry == _editNavEntry && (_editNavSub == null || _editNavCollapsed) ? "active" : null,
                ToolTip = _editNavCollapsed ? label : null,
            };
            if (_editNavCollapsed)
                CenterCollapsed(button);
            button.Click += (_, __) =>
            {
                // A second click on the open page folds its sub-pages away (and back).
                if (entry == _editNavEntry && entry.Subs.Count > 0 && !_editNavCollapsed)
                {
                    if (!_editNavOpen.Remove(entry))
                        _editNavOpen.Add(entry);
                    RenderEditNav();
                    return;
                }
                OpenEditNav(entry, null, rememberBack: false);
            };
            return button;
        }

        private FrameworkElement NavIcon(string key)
        {
            return new Viewbox
            {
                Style = (Style)FindResource("NavIconBox"),
                Child = new Canvas
                {
                    Width = 24,
                    Height = 24,
                    Children = { new Path { Style = (Style)FindResource("NavIcon"), Data = (Geometry)FindResource(key) } }
                }
            };
        }

        // Folded list: the icons of the groups "Place" (map) and "Job type" (trophy), as in the mockup.
        private static readonly string[] GroupIcons =
        {
            "M3,6 L9,3 L15,6 L21,3 L21,18 L15,21 L9,18 L3,21 Z M9,3 L9,18 M15,6 L15,21",
            "M7,4 L17,4 L17,9 A5,5 0 0 1 7,9 Z M12,14 L12,18 M8,20 L16,20 M7,6 L4,6 L4,8 A3,3 0 0 0 7,11 M17,6 L20,6 L20,8 A3,3 0 0 1 17,11",
        };

        /// <summary>Head of a group in the folded list: a small accent icon and a line, the group's name as tool tip.</summary>
        private FrameworkElement CollapsedGroupHead(Geometry icon, string name)
        {
            var path = new Path { Data = icon, Stretch = Stretch.Uniform, Width = 13, Height = 13, StrokeThickness = 1.6,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, VerticalAlignment = VerticalAlignment.Center };
            path.SetResourceReference(Shape.StrokeProperty, "AccentBrush");
            var line = new Border { Height = 1, Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            line.SetResourceReference(Border.BackgroundProperty, "LineBrush");
            var head = new DockPanel { Margin = new Thickness(4, 10, 4, 3), Background = Brushes.Transparent, ToolTip = name };
            DockPanel.SetDock(path, Dock.Left);
            head.Children.Add(path);
            head.Children.Add(line);
            return head;
        }

        /// <summary>Folded list: the icon alone, on the same middle axis as every other icon.</summary>
        private static void CenterCollapsed(Button button, bool tight = false)
        {
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            button.Padding = new Thickness(0, tight ? 6 : 8, 3, tight ? 6 : 8);
            if (tight)
                button.Margin = new Thickness(0);
            if (button.Content is Panel content)
                foreach (var icon in content.Children.OfType<Viewbox>())
                    icon.Margin = new Thickness(0);
        }

        private FrameworkElement SmallNavIcon(string key)
        {
            var icon = NavIcon(key);
            icon.Width = icon.Height = 14;
            return icon;
        }

        // Mission per creator: the pages that make this job type first, the rest by task, and
        // the pages that are not part of this job type folded away at the end (still usable).
        private sealed class MissionLayout
        {
            public string[] Key;
            public (string Title, string[] Ids)[] Sections;
            public string[] Unused;
        }

        private MissionLayout MissionLayoutFor(string letter)
        {
            (string, string[]) Section(string key, string fallback, params string[] ids) => (TranslateOr(key, fallback), ids);
            // Setup: the job as a whole. Flow: what happens per rule. Objectives: what the
            // players do. Map: places and markers. Advanced: testing and raw data.
            var setup = Section("editnav_sec_setup", "Setup", "general", "ipl", "teams", "players", "inv");
            var flow = Section("editnav_sec_flow", "Flow", "rules", "gc", "sms");
            var map = Section("editnav_sec_map", "Map", "pa", "ot", "blips", "tp");
            var advanced = Section("editnav_sec_advanced", "Advanced", "test", "menubs");
            switch (letter)
            {
                case "L":
                    return new MissionLayout
                    {
                        Key = new[] { "kill", "pa", "teams" },
                        Sections = new[] { setup, flow, Section("editnav_sec_goals", "Objectives", "kill", "objects", "delivery", "goto"), map, advanced },
                        // The capture index only exists in the capture creator.
                        Unused = new[] { "capture" },
                    };
                case "C":
                    return new MissionLayout
                    {
                        Key = new[] { "capture", "objects", "delivery" },
                        Sections = new[] { setup, flow, Section("editnav_sec_goals", "Objectives", "capture", "objects", "delivery", "goto"), map, advanced },
                        // The capture creator does not force a kill rule.
                        Unused = new[] { "kill" },
                    };
                case "M":
                    return new MissionLayout
                    {
                        // Rules lead the Flow section; one page alone on top would only split it off.
                        Key = new string[0],
                        Sections = new[]
                        {
                            setup, flow, Section("editnav_sec_goals", "Objectives", "objects", "delivery", "goto"),
                            Section("editnav_sec_map", "Map", "blips", "tp"), Section("editnav_sec_advanced", "Advanced", "menubs"),
                        },
                        // public_mission_controller reads rule bounds instead of the team play areas,
                        // and the test patches only exist for the LTS and capture controllers.
                        Unused = new[] { "pa", "ot", "test", "capture", "kill" },
                    };
                default:
                    // Outside a creator (and in race, deathmatch, survival): every page, by task.
                    return new MissionLayout
                    {
                        Key = new string[0],
                        Sections = new[] { setup, flow, Section("editnav_sec_goals", "Objectives", "kill", "capture", "objects", "delivery", "goto"), map, advanced },
                        Unused = new string[0],
                    };
            }
        }

        private bool _editNavUnusedOpen;

        // The sub-pages in the order the side list shows them; the first one opens with the page.
        private List<EditNavSub> OrderedSubs(EditNavEntry entry)
        {
            var visible = entry.Subs.Where(s => s.Button == null || s.Button.Visibility == Visibility.Visible).ToList();
            if (entry.Key != "mission")
                return visible;
            var layout = MissionLayoutFor(CreatorLetter(_editNavCreator ?? ""));
            var ids = layout.Key.Concat(layout.Sections.SelectMany(x => x.Ids)).Concat(layout.Unused).Distinct();
            return ids.Select(id => visible.FirstOrDefault(s => s.Id == id)).Where(s => s != null).ToList();
        }

        private FrameworkElement NavSubList(EditNavEntry entry)
        {
            var list = new StackPanel { Margin = new Thickness(28, 0, 0, 6) };
            var visible = OrderedSubs(entry);
            void Add(EditNavSub sub, bool unused = false)
            {
                var button = new Button
                {
                    Style = (Style)FindResource("SideNavButton"),
                    FontSize = 13,
                    Padding = new Thickness(10, 5, 10, 5),
                    Content = SubContent(sub),
                    Tag = sub == _editNavSub ? "active" : null,
                };
                if (unused)
                {
                    button.Opacity = 0.5;
                    button.ToolTip = TranslateOr("editnav_unused_tip", "Not part of this job type; the values stay in the job.");
                }
                button.Click += (_, __) => OpenEditNav(entry, sub, rememberBack: false);
                list.Children.Add(WithStar(button, FavoriteId(entry, sub)));
            }
            if (entry.Key != "mission")
            {
                foreach (var sub in visible)
                    Add(sub);
                return list;
            }

            var layout = MissionLayoutFor(CreatorLetter(_editNavCreator ?? ""));
            EditNavSub ById(string id) => visible.FirstOrDefault(s => s.Id == id);
            foreach (var sub in layout.Key.Select(ById).Where(s => s != null))
                Add(sub);
            foreach (var (title, ids) in layout.Sections)
            {
                var subs = ids.Where(id => !layout.Key.Contains(id)).Select(ById).Where(s => s != null).ToList();
                if (subs.Count == 0)
                    continue;
                var header = new TextBlock { Text = title.ToUpper(CultureInfo.CurrentCulture), FontSize = 11, FontWeight = FontWeights.Bold,
                    Margin = new Thickness(10, 12, 0, 3) };
                header.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
                list.Children.Add(header);
                foreach (var sub in subs)
                    Add(sub);
            }
            var unusedSubs = layout.Unused.Select(ById).Where(s => s != null).ToList();
            if (unusedSubs.Count > 0)
            {
                var more = new Button
                {
                    Style = (Style)FindResource("SideNavButton"),
                    FontSize = 12,
                    Padding = new Thickness(10, 6, 10, 4),
                    Margin = new Thickness(0, 6, 0, 0),
                    Content = new TextBlock { Text = (_editNavUnusedOpen ? "\u25BE " : "\u25B8 ") + string.Format(CultureInfo.CurrentCulture,
                        TranslateOr("editnav_unused", "Not used here ({0})"), unusedSubs.Count), Foreground = (Brush)FindResource("NavMutedBrush") },
                };
                more.Click += (_, __) => { _editNavUnusedOpen = !_editNavUnusedOpen; RenderEditNav(); };
                list.Children.Add(more);
                // The open page stays in sight even when the fold is closed.
                foreach (var sub in unusedSubs.Where(s => _editNavUnusedOpen || s == _editNavSub))
                    Add(sub, unused: true);
            }
            return list;
        }

        // Label plus a green badge with how many entries the job has on that sub-page.
        private object SubContent(EditNavSub sub)
        {
            var label = new TextBlock { Text = SubLabel(sub), Style = (Style)FindResource("NavLabel") };
            int count = SafeCount(sub);
            var row = new DockPanel { LastChildFill = true };
            if (sub.Icon != null)
            {
                var icon = SmallNavIcon(sub.Icon);
                DockPanel.SetDock(icon, Dock.Left);
                row.Children.Add(icon);
            }
            if (count <= 0)
            {
                row.Children.Add(label);
                return row;
            }
            var badge = new Border
            {
                CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 0, 7, 1), Margin = new Thickness(8, 0, 0, 0),
                Background = ThemeBrush("DeepBrush"), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = count.ToString(CultureInfo.CurrentCulture), FontSize = 11, FontWeight = FontWeights.Bold,
                    Foreground = ThemeBrush("OkBrush") },
            };
            DockPanel.SetDock(badge, Dock.Right);
            row.Children.Add(badge);
            row.Children.Add(label);
            return row;
        }

        private int SafeCount(EditNavSub sub)
        {
            if (sub.Count == null || _editNavCreator == null || _editNavCreator.Length == 0 || m == null || !m.IsProcOpen)
                return 0;
            try { return sub.Count(); }
            catch { return 0; }
        }

        // Counts of all sub-pages; the side list is drawn again when one of them changes.
        private string EditNavCountKey()
            => string.Join(",", EditNav.SelectMany(e => e.Subs).Select(SafeCount));

        private string _editNavCounts;

        private static int GlobalCount(long offset) => offset == 0 ? 0 : new Global(offset).Get<int>();

        // Messages that have a text and a rule.
        private int SmsCount()
        {
            if (GTA.Offsets.Editor.SMS.txt == 0 || GTA.Offsets.Editor.SMS.rule == 0)
                return 0;
            int count = 0;
            for (int i = 0; i < ddsmsno.Items.Count; i++)
            {
                long next = GTA.Offsets.Editor.SMS.NEXT * i;
                if (new Global(GTA.Offsets.Editor.SMS.rule + next).Get<int>() >= 0
                    && !string.IsNullOrWhiteSpace(new Global(GTA.Offsets.Editor.SMS.txt + next).GetString()))
                    count++;
            }
            return count;
        }

        // Rules of any team that have a gang chase type set.
        private static int GangChaseRuleCount()
        {
            if (GTA.Offsets.Editor.gbtp == 0 || GTA.Offsets.Editor.nrl == 0)
                return 0;
            int count = 0;
            for (int team = 0; team < 4; team++)
            {
                int rules = Math.Min(new Global(GTA.Offsets.Editor.nrl + team * GTA.Offsets.Editor.team_NEXT).Get<int>(), 30);
                for (int rule = 0; rule < rules; rule++)
                    if (new Global(GTA.Offsets.Editor.gbtp + rule + team * GTA.Offsets.Editor.team_NEXT).Get<int>() > 0)
                        count++;
            }
            return count;
        }

        private static string SubLabel(EditNavSub sub)
        {
            return sub.Label ?? (sub.Button?.Content as string ?? sub.Button?.Content?.ToString() ?? "");
        }

        private void OpenEditNav(EditNavEntry entry, EditNavSub sub, bool rememberBack)
        {
            _editNavBack = null;
            if (rememberBack && _editNavEntry != null)
                _editNavBack = (_editNavEntry, _editNavSub);

            _editNavEntry = entry;
            _editNavOpen.Add(entry);
            _editNavSub = sub ?? OrderedSubs(entry).FirstOrDefault();
            CountEditNav(entry, _editNavSub);
            _openingFromNav = true;
            try
            {
                // The first sub-page can be one of its own too (Rules, the capture pages).
                if (_editNavSub?.Open != null)
                    _editNavSub.Open();
                else
                {
                    entry.Open();
                    if (_editNavSub?.Button != null)
                        ClickButton(_editNavSub.Button);
                }
            }
            finally
            {
                _openingFromNav = false;
            }
            UpdateEditHeader();
            RenderEditNav();
        }

        /// <summary>
        /// Opens <paramref name="page"/> as the menu would: its entry, or the sub page that has
        /// this page or <paramref name="subButton"/>. Falls back to selecting the page.
        /// </summary>
        private void OpenEditNavPage(TabItem page, Button subButton = null)
        {
            foreach (var entry in EditNav)
            {
                var sub = entry.Subs.FirstOrDefault(s => subButton != null ? s.Button == subButton : s.Page == page && s.Open != null);
                if (sub != null || (subButton == null && entry.Page == page))
                {
                    OpenEditNav(entry, sub, false);
                    return;
                }
            }
            EditPages.SelectedItem = page;
        }

        private bool _openingFromNav;

        // A page opened some other way (dashboard tiles, restrictions, code): follow it.
        private void OnEditPageChanged()
        {
            if (_openingFromNav)
                return;
            var page = EditPages.SelectedItem as TabItem;
            var entry = EditNav.FirstOrDefault(e => e.Page == page)
                ?? EditNav.FirstOrDefault(e => e.Subs.Any(s => s.Page == page));
            if (entry == null)
                return;
            _editNavEntry = entry;
            _editNavOpen.Add(entry);
            _editNavSub = entry.Subs.FirstOrDefault(s => s.Page == page)
                ?? entry.Subs.FirstOrDefault(s => s.Button != null && s.Button.Visibility == Visibility.Visible);
            CountEditNav(entry, _editNavSub);
            _editNavBack = null;
            UpdateEditHeader();
            RenderEditNav();
        }

        private void UpdateEditHeader()
        {
            if (_editNavEntry == null)
                return;
            string page = TranslateOr(_editNavEntry.Key, _editNavEntry.Fallback);
            // "Props › Props" says nothing twice; the parent only shows when the sub page has its own name.
            bool hasSub = _editNavSub != null && _editNavEntry.Subs.Count > 1 && SubLabel(_editNavSub) != page;
            EditCrumbParent.Text = hasSub ? page + "  ›  " : "";
            HeaderLabel.Text = hasSub ? SubLabel(_editNavSub) : page;
            BtnEditBack.Visibility = _editNavBack.HasValue ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BtnEditBack_Click(object sender, RoutedEventArgs e)
        {
            if (!_editNavBack.HasValue)
                return;
            var (entry, sub) = _editNavBack.Value;
            OpenEditNav(entry, sub, rememberBack: false);
        }

        private void BtnEditNavCollapse_Click(object sender, RoutedEventArgs e)
        {
            _editNavCollapsed = !_editNavCollapsed;
            EditNavColumn.Width = new GridLength(_editNavCollapsed ? 74 : 250);
            ((FrameworkElement)((FrameworkElement)tbEditNavSearch.Parent).Parent).Visibility = _editNavCollapsed ? Visibility.Collapsed : Visibility.Visible;
            EditScriptLabel.Visibility = EditScriptSummary.Visibility = _editNavCollapsed ? Visibility.Collapsed : Visibility.Visible;
            EditNavCollapseIcon.Data = (Geometry)FindResource(_editNavCollapsed ? "EditIconForward" : "EditIconBack");
            // Folded, the arrow sits on the icons' middle axis.
            DockPanel.SetDock(BtnEditNavCollapse, _editNavCollapsed ? Dock.Top : Dock.Left);
            BtnEditNavCollapse.HorizontalAlignment = _editNavCollapsed ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
            BtnEditNavCollapse.Margin = new Thickness(0, 0, _editNavCollapsed ? 0 : 6, 0);
            // The search is kept: folded, it rests (the icons show), unfolded its "back to hits" chip is there again.
            if (_editNavCollapsed)
                RestEditNavSearch();
            EditNavResults.Visibility = _editNavCollapsed ? Visibility.Collapsed : Visibility.Visible;
            RenderEditNav();
        }

        // ----- favourites: pages and sub-pages the user starred, kept in config.ini -----

        private List<string> _editNavFavorites;

        private List<string> EditNavFavorites
        {
            get
            {
                if (_editNavFavorites == null)
                {
                    string raw = new ini_reader(Functions.getRoamingConfigFilePath()).ReadString("Settings", "editnavfav", "");
                    _editNavFavorites = raw.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(id => OldFavoriteIds.TryGetValue(id, out string now) ? now : id).Distinct().ToList();
                }
                return _editNavFavorites;
            }
        }

        // Entry key, or entry key + "#" + sub id or index (labels change with the language, these do not).
        private static string FavoriteId(EditNavEntry entry, EditNavSub sub)
            => sub == null ? entry.Key : entry.Key + "#" + (sub.Id ?? entry.Subs.IndexOf(sub).ToString(CultureInfo.InvariantCulture));

        // Favourites saved before Mission had sub ids, and of the pages that moved into Mission.
        private static readonly Dictionary<string, string> OldFavoriteIds = new Dictionary<string, string>
        {
            { "mission#0", "mission#rules" }, { "mission#1", "mission#general" }, { "mission#2", "mission#teams" },
            { "mission#3", "mission#players" }, { "mission#4", "mission#pa" }, { "mission#5", "mission#tp" },
            { "mission#6", "mission#kill" }, { "mission#7", "mission#gc" }, { "mission#8", "mission#ot" },
            { "mission#9", "mission#blips" }, { "mission#10", "mission#inv" }, { "mission#11", "mission#sms" },
            { "mission#12", "mission#goto" }, { "mission#13", "mission#test" },
            { "jobsubtype_mission_capture", "mission#capture" }, { "jobsubtype_mission_capture#0", "mission#capture" },
            { "jobsubtype_mission_capture#1", "mission#objects" }, { "jobsubtype_mission_capture#2", "mission#delivery" },
            { "editnav_interiors", "mission#ipl" }, { "editnav_menubits", "mission#menubs" },
        };

        private (EditNavEntry Entry, EditNavSub Sub) FromFavoriteId(string id)
        {
            string[] parts = id.Split('#');
            var entry = EditNav.FirstOrDefault(e => e.Key == parts[0]);
            if (entry == null || parts.Length == 1)
                return (entry, null);
            var byId = entry.Subs.FirstOrDefault(sub => sub.Id == parts[1]);
            if (byId != null)
                return (entry, byId);
            return int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) && i >= 0 && i < entry.Subs.Count
                ? (entry, entry.Subs[i]) : (null, null);
        }

        private void ToggleFavorite(string id)
        {
            if (!EditNavFavorites.Remove(id))
                EditNavFavorites.Add(id);
            new ini_reader(Functions.getRoamingConfigFilePath()).Write("Settings", "editnavfav", string.Join("|", EditNavFavorites));
            RenderEditNav();
        }

        private List<(EditNavEntry Entry, EditNavSub Sub)> ShownFavorites()
            => EditNavFavorites.Select(FromFavoriteId)
                .Where(f => f.Entry != null && EditNavFits(f.Entry) && (f.Sub?.Button == null || f.Sub.Button.Visibility == Visibility.Visible))
                .ToList();

        /// <summary>The first time Edit opens: the first favourite, so the list starts where the
        /// player works. Without favourites the props page shows, its sub-pages folded.</summary>
        private void OpenFirstEditPage()
        {
            if (_editNavEntry != null)
                return;
            var first = ShownFavorites().FirstOrDefault();
            if (first.Entry != null)
                OpenEditNav(first.Entry, first.Sub, rememberBack: false);
        }

        private void RenderFavorites()
        {
            var favorites = ShownFavorites();
            if (favorites.Count == 0)
                return;
            if (!_editNavCollapsed)
            {
                var star = new Path { Data = (Geometry)FindResource("EditIconFavorite"), Stretch = Stretch.Uniform, Width = 11, Height = 11, StrokeThickness = 1.6,
                    StrokeLineJoin = PenLineJoin.Round, Margin = new Thickness(10, 14, 6, 4), VerticalAlignment = VerticalAlignment.Center };
                star.SetResourceReference(Shape.StrokeProperty, "AccentBrush");
                star.SetResourceReference(Shape.FillProperty, "AccentBrush");
                var title = new TextBlock { Text = TranslateOr("editnav_grp_fav", "Favourites"), Style = (Style)FindResource("SideNavGroup"), Margin = new Thickness(0, 14, 0, 4) };
                EditNavList.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { star, title },
                    ToolTip = TranslateOr("editnav_fav_drag", "Drag a favourite to change the order.") });
            }
            // Folded, the favourites sit in a darker box of their own (the groups below have their icon heads).
            Panel target = EditNavList;
            if (_editNavCollapsed)
            {
                EditNavList.Children.Add(CollapsedGroupHead((Geometry)FindResource("EditIconFavorite"), TranslateOr("editnav_grp_fav", "Favourites")));
                target = new StackPanel();
                var box = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(0, 2, 0, 2), Margin = new Thickness(0, 0, 0, 2), Child = target };
                box.SetResourceReference(Border.BackgroundProperty, "DeepBrush");
                EditNavList.Children.Add(box);
            }
            foreach (var (entry, sub) in favorites)
            {
                // Compact like the sub-page rows: one line, the parent page after it in grey.
                string page = TranslateOr(entry.Key, entry.Fallback);
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                content.Children.Add(_editNavCollapsed ? NavIcon(sub?.Icon ?? entry.Icon) : SmallNavIcon(sub?.Icon ?? entry.Icon));
                if (!_editNavCollapsed)
                {
                    content.Children.Add(new TextBlock { Text = sub == null ? page : SubLabel(sub), Style = (Style)FindResource("NavLabel") });
                    if (sub != null)
                        content.Children.Add(new TextBlock { Text = page, FontSize = 11, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("NavMutedBrush") });
                }
                bool active = entry == _editNavEntry && (sub == null ? _editNavSub == null || entry.Subs.Count == 0 : sub == _editNavSub);
                var button = new Button
                {
                    Style = (Style)FindResource("SideNavButton"),
                    FontSize = 13,
                    Padding = new Thickness(10, 4, 10, 4),
                    Content = content,
                    Tag = active ? "active" : null,
                    ToolTip = _editNavCollapsed ? (sub == null ? page : SubLabel(sub)) : null,
                };
                if (_editNavCollapsed)
                    CenterCollapsed(button, tight: true);
                button.Click += (_, __) => OpenEditNav(entry, sub, rememberBack: false);
                target.Children.Add(Draggable(WithStar(button, FavoriteId(entry, sub)), button, FavoriteId(entry, sub)));
            }
        }

        private const string FavoriteDragFormat = "XenviousEditNavFavorite";

        // A favourite row that can be dragged onto another one; the line shows where it lands.
        private FrameworkElement Draggable(FrameworkElement row, Button button, string id)
        {
            var holder = new Border { BorderThickness = new Thickness(0, 2, 0, 2), BorderBrush = Brushes.Transparent, Child = row, AllowDrop = true };
            Point? down = null;
            holder.PreviewMouseLeftButtonDown += (_, e) => down = e.GetPosition(holder);
            holder.PreviewMouseLeftButtonUp += (_, __) => down = null;
            holder.PreviewMouseMove += (_, e) =>
            {
                if (down == null || e.LeftButton != MouseButtonState.Pressed)
                    return;
                var at = e.GetPosition(holder);
                if (Math.Abs(at.Y - down.Value.Y) < SystemParameters.MinimumVerticalDragDistance)
                    return;
                down = null;
                // The button holds the mouse since the press; without letting go it would click on release.
                button.ReleaseMouseCapture();
                DragDrop.DoDragDrop(holder, new DataObject(FavoriteDragFormat, id), DragDropEffects.Move);
            };
            bool Below(DragEventArgs e) => e.GetPosition(holder).Y > holder.ActualHeight / 2;
            holder.DragOver += (_, e) =>
            {
                if (!e.Data.GetDataPresent(FavoriteDragFormat))
                {
                    e.Effects = DragDropEffects.None;
                    e.Handled = true;
                    return;
                }
                // One brush for both edges: its upper half paints the top line, the lower half the bottom one.
                var accent = (ThemeBrush("AccentBrush") as SolidColorBrush)?.Color ?? Colors.SteelBlue;
                var top = Below(e) ? Colors.Transparent : accent;
                var bottom = Below(e) ? accent : Colors.Transparent;
                holder.BorderBrush = new LinearGradientBrush(new GradientStopCollection
                {
                    new GradientStop(top, 0), new GradientStop(top, 0.5), new GradientStop(bottom, 0.5), new GradientStop(bottom, 1),
                }, new Point(0, 0), new Point(0, 1));
                e.Effects = DragDropEffects.Move;
                e.Handled = true;
            };
            holder.DragLeave += (_, __) => holder.BorderBrush = Brushes.Transparent;
            holder.Drop += (_, e) =>
            {
                holder.BorderBrush = Brushes.Transparent;
                if (!(e.Data.GetData(FavoriteDragFormat) is string moved) || moved == id)
                    return;
                var list = EditNavFavorites;
                if (!list.Remove(moved))
                    return;
                int to = list.IndexOf(id);
                list.Insert(to < 0 ? list.Count : Below(e) ? to + 1 : to, moved);
                new ini_reader(Functions.getRoamingConfigFilePath()).Write("Settings", "editnavfav", string.Join("|", list));
                Dispatcher.BeginInvoke(new Action(RenderEditNav));
            };
            return holder;
        }

        private static ControlTemplate _starTemplate;

        // The row's button with a star on its right: filled for favourites, shown on hover otherwise.
        private FrameworkElement WithStar(Button button, string id)
        {
            if (_editNavCollapsed)
                return button;
            bool favorite = EditNavFavorites.Contains(id);
            if (_starTemplate == null)
                _starTemplate = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                    "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>" +
                    "<Border Background='Transparent' Padding='6,0'><ContentPresenter VerticalAlignment='Center'/></Border></ControlTemplate>");
            var glyph = new TextBlock { Text = favorite ? "\u2605" : "\u2606", FontSize = 14 };
            glyph.SetResourceReference(TextBlock.ForegroundProperty, favorite ? "AccentBrush" : "NavMutedBrush");
            var star = new Button
            {
                Template = _starTemplate,
                Content = glyph,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Stretch,
                Margin = new Thickness(0, 0, 4, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = TranslateOr(favorite ? "editnav_unfav" : "editnav_fav", favorite ? "Remove from favourites" : "Add to favourites"),
                Opacity = favorite ? 1 : 0,
            };
            star.Click += (_, __) => ToggleFavorite(id);
            var row = new Grid();
            row.Children.Add(button);
            row.Children.Add(star);
            if (!favorite)
            {
                row.MouseEnter += (_, __) => star.Opacity = 1;
                row.MouseLeave += (_, __) => star.Opacity = 0;
            }
            return row;
        }

        // ----- search: pages and sub-pages of the open creator, then fields (MainWindow.EditSearch.cs) -----

        private void tbEditNavSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            EditNavResults.Children.Clear();
            string query = tbEditNavSearch.Text.Trim();
            // Typing (or clearing) always ends a resting search.
            _editNavResting = false;
            tbEditNavSearch.SetResourceReference(ForegroundProperty, "TextColor");
            if (_editNavClear != null)
                _editNavClear.Visibility = query.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            EditNavList.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (query.Length == 0)
                return;

            var ranked = new List<(int Score, string Title, string Path, EditNavEntry Entry, EditNavSub Sub)>();
            foreach (var entry in EditNav.Where(EditNavFits))
            {
                string page = TranslateOr(entry.Key, entry.Fallback);
                int score = SmartSearch.Score(query, page);
                if (score > 0)
                    ranked.Add((score, page, "", entry, null));
                foreach (var sub in entry.Subs.Where(s => s.Button == null || s.Button.Visibility == Visibility.Visible))
                {
                    string label = SubLabel(sub);
                    score = SmartSearch.Score(query, label, page);
                    if (score > 0)
                        ranked.Add((score, label, page, entry, sub));
                }
            }
            var hits = ranked.OrderByDescending(h => h.Score).Select(h => (h.Title, h.Path, h.Entry, h.Sub)).ToList();

            var fields = SearchFields(query, 25);
            _editNavHitCount = hits.Count + fields.Count;
            if (hits.Count == 0 && fields.Count == 0)
            {
                EditNavResults.Children.Add(new TextBlock
                {
                    Text = TranslateOr("editnav_nohits", "Nothing found."),
                    Margin = new Thickness(10, 6, 0, 0),
                    FontSize = 13,
                    Foreground = (Brush)FindResource("NavMutedBrush"),
                });
                return;
            }

            // Fields of the page that is open first, under its own heading; then pages, then fields elsewhere.
            var hereFields = fields.Where(f => f.Here).ToList();
            if (hereFields.Count > 0)
            {
                EditNavResults.Children.Add(new TextBlock { Text = TranslateOr("editnav_grp_here", "On this page"), Style = (Style)FindResource("SideNavGroup") });
                foreach (var field in hereFields)
                    EditNavResults.Children.Add(FieldHitButton(field.Title, field.Path, field.Open, query));
            }

            foreach (var hit in hits)
            {
                var text = new StackPanel();
                text.Children.Add(Highlighted(hit.Title, query));
                if (hit.Path.Length > 0)
                    text.Children.Add(new TextBlock { Text = hit.Path, FontSize = 11, Foreground = (Brush)FindResource("NavMutedBrush") });
                var button = new Button { Style = (Style)FindResource("SideNavButton"), Content = text };
                button.Click += (_, __) =>
                {
                    RestEditNavSearch();
                    OpenEditNav(hit.Entry, hit.Sub, rememberBack: true);
                };
                EditNavResults.Children.Add(button);
            }

            var otherFields = fields.Where(f => !f.Here).ToList();
            if (otherFields.Count == 0)
                return;
            EditNavResults.Children.Add(new TextBlock { Text = TranslateOr(hereFields.Count > 0 ? "editnav_grp_other" : "editnav_grp_fields", hereFields.Count > 0 ? "On other pages" : "On the pages"),
                Style = (Style)FindResource("SideNavGroup") });
            foreach (var field in otherFields)
                EditNavResults.Children.Add(FieldHitButton(field.Title, field.Path, field.Open, query));
        }

        private Button FieldHitButton(string titleText, string path, Action open, string query)
        {
            var text = new StackPanel();
            var title = Highlighted(titleText, query);
            title.FontSize = 13;
            title.FontWeight = FontWeights.SemiBold;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            text.Children.Add(title);
            text.Children.Add(new TextBlock { Text = path, FontSize = 11, Foreground = (Brush)FindResource("NavMutedBrush"), TextTrimming = TextTrimming.CharacterEllipsis });
            var button = new Button { Style = (Style)FindResource("SideNavButton"), Content = text, Padding = new Thickness(10, 5, 10, 5) };
            button.Click += (_, __) =>
            {
                RestEditNavSearch();
                open();
            };
            return button;
        }


        // The matching part in the accent colour.
        private TextBlock Highlighted(string text, string query)
        {
            var block = new TextBlock { FontSize = 14, FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("TextColor") };
            // Every query word that appears as typed; typo and umlaut matches stay plain.
            int pos = 0;
            foreach (var (start, length) in SmartSearch.Spans(text, query))
            {
                if (start < pos)
                    continue;
                block.Inlines.Add(new System.Windows.Documents.Run(text.Substring(pos, start - pos)));
                block.Inlines.Add(new System.Windows.Documents.Run(text.Substring(start, length)) { Foreground = DotWarn });
                pos = start + length;
            }
            block.Inlines.Add(new System.Windows.Documents.Run(text.Substring(pos)));
            return block;
        }

        // ----- script patches of the open creator -----

        // Green: written into the creator script. Yellow: switched on but not (yet) found in
        // the script -- after a game update the pattern may no longer match. Grey: off.
        private void UpdateEditScriptStatus()
        {
            string creator = _editNavCreator ?? "";
            if (creator.Length == 0)
            {
                EditScriptDot.Fill = DotOff;
                EditScriptSummary.Text = "–";
                return;
            }
            if (_scrPatchGroups.Count == 0)
                LoadScrPatchesPage();

            var states = EditScriptStates(creator);
            int on = states.Count(s => s.State == 2), waiting = states.Count(s => s.State == 1);
            EditScriptDot.Fill = states.Count == 0 ? DotOff : waiting > 0 ? DotWarn : on == states.Count ? DotOk : DotOff;
            EditScriptSummary.Text = string.Format(CultureInfo.CurrentCulture, "{0}/{1}", on, states.Count);
            if (EditScriptPopup.IsOpen)
                FillEditScriptPopup(states);
        }

        // State: 0 off, 1 on but not in the script, 2 applied.
        private List<(string Name, string Description, int State)> EditScriptStates(string creator)
        {
            var result = new List<(string, string, int)>();
            foreach (var group in _scrPatchGroups)
            {
                var patches = group.Patches.Where(p => p.script_name == creator).ToList();
                if (patches.Count == 0)
                    continue;
                int state = !patches.All(p => p.enabled) ? 0 : patches.Any(ScrPatchesRunner.IsApplied) ? 2 : 1;
                result.Add((group.Name, group.Description, state));
            }
            return result;
        }

        private void BtnEditScriptStatus_Click(object sender, RoutedEventArgs e)
        {
            string creator = _editNavCreator ?? "";
            EditScriptPopupTitle.Text = creator.Length == 0
                ? TranslateOr("dash_creator_none", "No creator")
                : TranslateOr("adv_features_label", "Script features") + " · " + CreatorDisplayName(creator);
            FillEditScriptPopup(creator.Length == 0 ? new List<(string, string, int)>() : EditScriptStates(creator));
            EditScriptPopup.IsOpen = true;
        }

        private void FillEditScriptPopup(List<(string Name, string Description, int State)> states)
        {
            EditScriptList.Children.Clear();
            string[] reasons =
            {
                TranslateOr("editnav_patch_off", "Off"),
                TranslateOr("editnav_patch_waiting", "On, not found in the script yet"),
                TranslateOr("editnav_patch_on", "Active"),
            };
            Brush[] dots = { DotOff, DotWarn, DotOk };
            foreach (var (name, description, state) in states)
            {
                var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3), ToolTip = string.IsNullOrEmpty(description) ? null : description };
                var dot = new Ellipse { Width = 8, Height = 8, Fill = dots[state], Margin = new Thickness(0, 5, 9, 0), VerticalAlignment = VerticalAlignment.Top };
                DockPanel.SetDock(dot, Dock.Left);
                row.Children.Add(dot);
                var text = new StackPanel();
                text.Children.Add(new TextBlock { Text = name, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("TextColor"), TextWrapping = TextWrapping.Wrap });
                text.Children.Add(new TextBlock { Text = reasons[state], FontSize = 11, Foreground = state == 1 ? DotWarn : (Brush)FindResource("NavMutedBrush") });
                row.Children.Add(text);
                EditScriptList.Children.Add(row);
            }
            if (states.Count == 0)
                EditScriptList.Children.Add(new TextBlock { Text = TranslateOr("editnav_patch_none", "No script patches for this creator."), FontSize = 13, Foreground = (Brush)FindResource("NavMutedBrush") });
        }

        private void BtnEditScriptRefresh_Click(object sender, RoutedEventArgs e)
        {
            // The runner scans every quarter second on its own; this only reads the result again.
            UpdateEditScriptStatus();
            FillEditScriptPopup(EditScriptStates(_editNavCreator ?? ""));
        }

        private void BtnEditScriptMisc_Click(object sender, RoutedEventArgs e)
        {
            EditScriptPopup.IsOpen = false;
            MainPages.SelectedItem = PageMod;
            BtnModScrPatches_Click(sender, e);
        }
    }
}
