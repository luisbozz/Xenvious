using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Xenvious
{
    // Part of MainWindow: the shared layout of the edit pages (mockup "Einheitliches Seiten-Design"):
    // three fixed columns. Left: model, placement and the most used card; middle: one options card
    // whose topics are tabs; right: rules and lifecycle. Pages move their own controls here; names
    // and handlers stay.
    public partial class MainWindow
    {
        private const int ColMain = 0, ColOptions = 1, ColMission = 2;

        private static readonly string OptionsIcon = "M4,7 L20,7 M4,17 L20,17 M9,4 L9,10 M15,14 L15,20";

        private static T Detach<T>(T e) where T : FrameworkElement
        {
            if (e.Parent is Panel p) p.Children.Remove(e);
            else if (e.Parent is ContentControl cc) cc.Content = null;
            else if (e.Parent is Decorator d) d.Child = null;
            return e;
        }

        private static T AncestorOf<T>(DependencyObject e) where T : class
        {
            for (var at = LogicalTreeHelper.GetParent(e); at != null; at = LogicalTreeHelper.GetParent(at))
                if (at is T t)
                    return t;
            return null;
        }

        /// <summary>The options card of a page: topic tabs, the last one "Raw values".</summary>
        private GroupCard NewOptionsCard() => new GroupCard
        {
            Title = TranslateOr("po_options", "Options"),
            Icon = Geometry.Parse(OptionsIcon),
            IsExpanded = true,
            Margin = new Thickness(0),
        };

        /// <summary>
        /// Puts every group of <paramref name="card"/> that has no host into <paramref name="tabs"/>:
        /// one tab per group, the number of set options on it, hidden while the group has nothing to
        /// show; a model group (auto-open) comes first and is picked when it appears.
        /// </summary>
        private static void TabOptions(EntityOptionsCard card, GroupCard tabs)
        {
            card.Place = (key, title, content) =>
            {
                tabs.Add(key, title, content, card.AutoOpens(key));
                tabs.SetShown(content, false);
                return () => tabs.Show(content);
            };
            card.SectionShown = (key, content, count, visible) => tabs.SetShown(content, visible, card.AutoOpens(key));
        }

        /// <summary>A card's content, taken out of the card (it becomes a tab of the options card).</summary>
        private static FrameworkElement CardBody(SectionCard card)
        {
            var body = card.Content as FrameworkElement;
            card.Content = null;
            card.Visibility = Visibility.Collapsed;
            return body;
        }

        /// <summary>Moves a card's content into the options card as the last tab, "Raw values".</summary>
        private void RawTab(GroupCard tabs, SectionCard advanced)
        {
            if (advanced?.Content is FrameworkElement raw)
            {
                advanced.Content = null;
                tabs.Add("po_tab_raw", "Raw values", raw);
            }
            if (advanced != null)
                advanced.Visibility = Visibility.Collapsed;
        }

        /// <summary>
        /// Placement in less room: each label (Location, Rotation ...) goes in front of its row
        /// instead of above it, the X/Y/Z captions go, and the map becomes a small preview next to
        /// the fields that a button makes large under them.
        /// </summary>
        private void CompactPlacement(SectionCard card, Panel fields, FrameworkElement map)
        {
            foreach (var label in fields.Children.OfType<TextBlock>().Where(t => t.Visibility == Visibility.Visible).ToList())
            {
                int at = fields.Children.IndexOf(label);
                if (at + 1 >= fields.Children.Count || !(fields.Children[at + 1] is Grid boxes))
                    continue;
                foreach (var axis in LogicalDescendants(boxes).OfType<TextBlock>().Where(t => t.Style == TryFindResource("FieldAxis")))
                    axis.Visibility = Visibility.Collapsed;
                fields.Children.Remove(label);
                fields.Children.Remove(boxes);
                var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                label.Margin = new Thickness(0, 0, 8, 0);
                label.VerticalAlignment = VerticalAlignment.Center;
                boxes.Margin = new Thickness(0);
                Grid.SetColumn(boxes, 1);
                row.Children.Add(label);
                row.Children.Add(boxes);
                fields.Children.Insert(at, row);
            }
            // Heading: one row like the others ("Heading" in front, the box shows the degrees); the old
            // label row the slider left behind goes.
            foreach (var heading in fields.Children.OfType<HeadingSlider>())
                heading.Inline(70);
            foreach (var row in fields.Children.OfType<Grid>())
                if (row.Children.OfType<Grid>().FirstOrDefault() is Grid boxes && boxes.Children.Cast<UIElement>().All(c => c.Visibility != Visibility.Visible))
                    row.Visibility = Visibility.Collapsed;
            if (map == null || !(map.Parent is Grid grid) || grid.ColumnDefinitions.Count < 3)
                return;
            // Square preview on the right, close around the selected entry; the button in the card header
            // switches to a large square map under the fields.
            const double small = 118, big = 300;
            grid.ColumnDefinitions[2].Width = new GridLength(small);
            if (grid.RowDefinitions.Count == 0)
            {
                grid.RowDefinitions.Add(new RowDefinition());
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }
            if (map is JobMap job)
            {
                job.FollowLargest = true;
                job.MinSpan = 5;
            }
            map.Width = small;
            map.Height = small;
            map.VerticalAlignment = VerticalAlignment.Top;
            map.HorizontalAlignment = HorizontalAlignment.Right;
            bool large = false;
            var toggle = new Button { Content = TranslateOr("pl_map_large", "Large map"), Height = 24, Padding = new Thickness(8, 0, 8, 0), FontSize = 12 };
            toggle.SetResourceReference(StyleProperty, "FormButton");
            toggle.Click += (_, __) =>
            {
                large = !large;
                toggle.Content = large ? TranslateOr("pl_map_small", "Small map") : TranslateOr("pl_map_large", "Large map");
                Grid.SetRow(map, large ? 1 : 0);
                Grid.SetColumn(map, large ? 0 : 2);
                Grid.SetColumnSpan(map, large ? 3 : 1);
                map.Width = large ? big : small;
                map.Height = large ? big : small;
                map.HorizontalAlignment = large ? HorizontalAlignment.Center : HorizontalAlignment.Right;
                map.Margin = new Thickness(0, large ? 10 : 0, 0, 0);
            };
            card.HeaderRight = toggle;
        }

        /// <summary>Hides the row of <paramref name="inside"/> behind a small "Name ▸" button at the end of <paramref name="fields"/>.</summary>
        private void FoldRow(Panel fields, FrameworkElement inside, string key, string fallback)
        {
            DependencyObject at = inside;
            while (at != null && LogicalTreeHelper.GetParent(at) != fields)
                at = LogicalTreeHelper.GetParent(at);
            if (!(at is FrameworkElement row))
                return;
            string name = TranslateOr(key, fallback);
            fields.Children.Remove(row);
            row.Visibility = Visibility.Collapsed;
            var toggle = new Button { Content = name + "  ▸", Height = 24, Padding = new Thickness(8, 0, 8, 0), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
            toggle.SetResourceReference(StyleProperty, "FormButton");
            toggle.Click += (_, __) =>
            {
                bool open = row.Visibility != Visibility.Visible;
                row.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                toggle.Content = name + (open ? "  ▾" : "  ▸");
            };
            fields.Children.Add(toggle);
            fields.Children.Add(row);
        }

        // ----- vehicles -----

        private GroupCard _vehTabs;

        /// <summary>Before the options are mounted: where their groups go on the vehicles page.</summary>
        private void PrepareVehiclePage()
        {
            _vehTabs = NewOptionsCard();
            VehOptions.Host("vo_g_look", (Panel)VehLookCard.Content);
            // State, locks and doors become the first tabs of the options card; the lock and door options join them there.
            var state = CardBody(VehStateCard);
            var locks = CardBody(VehLocksCard);
            var doors = CardBody(VehDoorsCard);
            _vehTabs.Add("card_state", "State", state);
            _vehTabs.Add("card_locks", "Locks", locks);
            _vehTabs.Add("card_doors", "Doors", doors);
            if (locks is Panel lockPanel)
                VehOptions.Host("vo_g_locks", lockPanel, () => _vehTabs.Show(locks));
            if (doors is Panel doorPanel)
                VehOptions.Host("vo_g_doors", doorPanel, () => _vehTabs.Show(doors));
            // Spawn, respawn and Mission Flags belong to the lifecycle.
            if (VehLifecycle.Content is Panel life)
            {
                VehOptions.Host("vo_g_spawn", life, () => VehLifecycle.IsExpanded = true, heading: true);
                VehOptions.Host("vo_g_flags", life, () => VehLifecycle.IsExpanded = true, heading: true);
            }
            TabOptions(VehOptions, _vehTabs);
        }

        /// <summary>After mounting: the vehicles page in three columns.</summary>
        private void ArrangeVehiclePage()
        {
            var placement = AncestorOf<SectionCard>(tbvehlocx);
            if (!(VehModelCard.Parent is Grid top) || !(top.Parent is StackPanel root) || placement == null)
                return;
            RawTab(_vehTabs, VehAdvancedCard);
            var fields = AncestorOf<StackPanel>(tbvehlocx);
            while (fields != null && !(fields.Parent is Grid g && g == placement.Content))
                fields = AncestorOf<StackPanel>(fields);
            if (fields != null)
            {
                CompactPlacement(placement, fields, VehMap);
                // Vehicles are turned with the heading; the rotation is rarely needed, so it folds away.
                FoldRow(fields, tbvehrotx, "vrot", "Rotation");
            }

            VehModelCard.Compact = true;
            // No accent frame on model and placement: they are cards like the others.
            VehModelCard.IsHero = false;
            placement.IsHero = false;
            var page = new PageColumns();
            foreach (var card in new FrameworkElement[] { VehModelCard, placement, VehLookCard })
                page.Add(ColMain, Prepared(card));
            page.Add(ColOptions, _vehTabs);
            foreach (var card in new FrameworkElement[] { VehExtraRules, VehLifecycle, VehGotoRange })
                page.Add(ColMission, Prepared(card));
            root.Children.Clear();
            root.Children.Add(page);
        }

        /// <summary>
        /// An old DashCard as a folding SectionCard with an icon: its title (and translation binding)
        /// and its body move over; the DashCard is left behind, empty.
        /// </summary>
        private SectionCard ToSection(Border dash, string icon, bool hero = false)
        {
            // "hero" cards (placement, zone type) stay open; no accent frame (the user dropped the highlighting).
            var card = new SectionCard { Style = (Style)FindResource(typeof(SectionCard)), Icon = Geometry.Parse(icon), CanCollapse = !hero, IsExpanded = true };
            if (dash?.Child is DockPanel dock)
            {
                var head = dock.Children.OfType<Border>().FirstOrDefault(b => DockPanel.GetDock(b) == Dock.Top);
                var title = head?.Child as TextBlock ?? (head?.Child as Panel)?.Children.OfType<TextBlock>().FirstOrDefault();
                var binding = title == null ? null : System.Windows.Data.BindingOperations.GetBinding(title, TextBlock.TextProperty);
                if (binding != null)
                    card.SetBinding(SectionCard.TitleProperty, binding);
                else
                    card.Title = title?.Text;
                var body = dock.Children.OfType<FrameworkElement>().LastOrDefault(e => e != head);
                if (body != null)
                {
                    dock.Children.Remove(body);
                    body.Margin = new Thickness(0);
                    card.Content = body;
                }
            }
            return card;
        }

        /// <summary>The DashCard around <paramref name="inside"/>.</summary>
        private Border DashCardOf(FrameworkElement inside)
        {
            var dash = TryFindResource("DashCard");
            for (var at = inside; at != null; at = at.Parent as FrameworkElement)
                if (at is Border b && b.Style == dash)
                    return b;
            return null;
        }

        // ----- props and dynamic props (same page shape) -----

        private sealed class PropPage
        {
            public ModelCard Model;
            public TextBox LocX;
            public FrameworkElement LookInside, AdvancedInside;
            public CheckBox IgnoreVis;
            public LifecycleCard Life;
            public EntityOptionsCard Options;
            public GroupCard Tabs;
            public SectionCard Look;
        }

        private PropPage _propPage, _dpropPage;

        /// <summary>Before the options are mounted: look card, lifecycle extras, option tabs of a prop page.</summary>
        private PropPage PreparePropLike(string configKey, ModelCard model, TextBox locX, FrameworkElement lookInside, FrameworkElement advancedInside,
            CheckBox ignoreVis, LifecycleCard life, EntityOptionsCard options)
        {
            var p = new PropPage { Model = model, LocX = locX, LookInside = lookInside, AdvancedInside = advancedInside, IgnoreVis = ignoreVis, Life = life, Options = options };
            p.Tabs = NewOptionsCard();
            // Look is the first tab of the options card (before the option groups the mount adds).
            p.Look = ToSection(DashCardOf(lookInside), "M14,4 L20,10 L12,18 L6,18 L6,12 Z M4,20 L6,18");
            var lookBody = CardBody(p.Look);
            if (lookBody != null)
                p.Tabs.Add("card_look", "Look", lookBody);
            if (life != null)
            {
                options.Host("po_g_appear", life.AppearExtras, () => life.IsExpanded = true);
                options.Host("po_g_cleanup", life.DisappearExtras, () => life.IsExpanded = true);
                // "Ignore the visibility check on clean-up" sat in the old rule card, which the lifecycle card hides.
                if (ignoreVis?.Parent is Grid row)
                {
                    var holder = new StackPanel();
                    holder.Children.Add(Detach(row));
                    RowsToChips(holder);
                    var chips = new WrapPanel();
                    foreach (var chip in holder.Children.OfType<WrapPanel>().SelectMany(w => w.Children.OfType<UIElement>()).ToList())
                    {
                        ((Panel)LogicalTreeHelper.GetParent(chip)).Children.Remove(chip);
                        chips.Children.Add(chip);
                    }
                    life.DisappearExtras.Children.Add(chips);
                }
            }
            if (lookBody is Panel look)
                options.Host("po_g_lookx", look, () => p.Tabs.Show(lookBody));
            TabOptions(options, p.Tabs);
            return p;
        }

        /// <summary>After mounting: model, placement and look left, options in the middle, lifecycle right.</summary>
        private void ArrangePropLike(PropPage p)
        {
            if (p == null || !(p.Model.Parent is StackPanel modelColumn) || !(modelColumn.Parent is MasonryPanel masonry) || !(masonry.Parent is ScrollViewer scroll))
                return;
            var placementDash = DashCardOf(p.LocX);
            var placement = ToSection(placementDash, "M12,21 C12,21 5,14.8 5,9.5 A7,7 0 0 1 19,9.5 C19,14.8 12,21 12,21 Z", hero: true);
            if (placement.Content is Panel fields)
            {
                RowsToChips(fields);
                CompactPlacement(placement, fields, null);
            }
            var advanced = AncestorOf<Expander>(p.AdvancedInside);
            if (advanced?.Content is FrameworkElement raw)
            {
                advanced.Content = null;
                raw.Margin = new Thickness(0);
                p.Tabs.Add("po_tab_raw", "Raw values", raw);
            }

            p.Model.Compact = true;
            p.Model.IsHero = false;
            p.Model.HeaderIcon = Geometry.Parse("M4,8 L12,4 L20,8 L20,16 L12,20 L4,16 Z M4,8 L12,12 L20,8 M12,12 L12,20");
            var page = new PageColumns();
            // Model and the "add to the prop menu" button stay together.
            Detach(placementDash);
            Detach(modelColumn);
            modelColumn.Margin = new Thickness(0);
            page.Add(ColMain, modelColumn);
            page.Add(ColMain, placement);
            page.Add(ColOptions, p.Tabs);
            if (p.Life != null)
            {
                p.Life.IsExpanded = true;
                page.Add(ColMission, Prepared(p.Life));
            }
            masonry.Children.Clear();
            page.Margin = masonry.Margin;
            scroll.Content = page;
        }

        private void PreparePropPages()
        {
            _propPage = PreparePropLike("propoptions", PropModelCard, tbpropslocx, ddpropscolor, ddpropsteamrlprio, cb_props_ignorevscheck, _propLife, PropOptions);
            _dpropPage = PreparePropLike("dpropoptions", DPropModelCard, tbdpropslocx, dddpropscolor, dddpropsteamrlprio, cb_dprops_ignorevscheck, _dpropLife, DPropOptions);
        }

        private void ArrangePropPages()
        {
            ArrangePropLike(_propPage);
            ArrangePropLike(_dpropPage);
        }

        // ----- the other pages (DashCard pages: weapons, objects, locations, zones, doors, fixtures) -----

        private static readonly string IconPin = "M12,21 C12,21 5,14.8 5,9.5 A7,7 0 0 1 19,9.5 C19,14.8 12,21 12,21 Z";
        private static readonly string IconBox = "M4,8 L12,4 L20,8 L20,16 L12,20 L4,16 Z M4,8 L12,12 L20,8 M12,12 L12,20";
        private static readonly string IconSliders = "M4,7 L20,7 M4,17 L20,17 M9,4 L9,10 M15,14 L15,20";

        private readonly Dictionary<string, GroupCard> _pageTabs = new Dictionary<string, GroupCard>();

        /// <summary>Before the options are mounted: the options card of a page and its option groups as tabs.</summary>
        private GroupCard PageTabs(string configKey, EntityOptionsCard options = null)
        {
            if (!_pageTabs.TryGetValue(configKey, out var tabs))
                _pageTabs[configKey] = tabs = NewOptionsCard();
            if (options != null)
                TabOptions(options, tabs);
            return tabs;
        }

        /// <summary>A card of the left column: a control inside an old DashCard (made a SectionCard) or a card of its own.</summary>
        private struct LeftCard
        {
            public FrameworkElement Card;
            public string Icon;
            public bool Hero, Placement;
        }

        private static LeftCard OnLeft(FrameworkElement card, string icon = null, bool hero = false, bool placement = false) =>
            new LeftCard { Card = card, Icon = icon, Hero = hero, Placement = placement };

        /// <summary>
        /// Puts a page with old DashCards into the page grid: <paramref name="main"/> left (DashCards
        /// become SectionCards, a placement card gets compact), the DashCards around <paramref name="tabCards"/>
        /// first tabs of the options card, the "Advanced" expander around <paramref name="advancedInside"/>
        /// its last tab, <paramref name="mission"/> right.
        /// </summary>
        private void ArrangeDashPage(string configKey, LeftCard[] main, (FrameworkElement Inside, string Key, string Fallback)[] tabCards,
            FrameworkElement advancedInside, FrameworkElement[] mission)
        {
            var anchor = main.Select(m => m.Card).FirstOrDefault(c => c != null);
            var masonry = anchor == null ? null : AncestorOf<MasonryPanel>(anchor) ?? (anchor as MasonryPanel);
            if (masonry == null || !(masonry.Parent is ContentControl host))
                return;
            var tabs = PageTabs(configKey);
            var page = new PageColumns { Margin = masonry.Margin, Columns = mission.Length == 0 ? 2 : 3 };
            foreach (var m in main)
            {
                if (m.Card == null)
                    continue;
                FrameworkElement card;
                var dash = m.Icon == null ? null : DashCardOf(m.Card);
                if (dash != null)
                {
                    var section = ToSection(dash, m.Icon, m.Hero);
                    if (m.Placement && section.Content is Panel fields)
                    {
                        RowsToChips(fields);
                        CompactPlacement(section, fields, null);
                    }
                    Detach(dash);
                    card = section;
                }
                else
                {
                    card = Prepared(m.Card);
                    if (card is ModelCard model)
                    {
                        model.Compact = true;
                        model.IsHero = false;
                    }
                }
                page.Add(ColMain, card);
            }
            // The page's own topic cards become the first tabs, in their order.
            foreach (var (inside, key, fallback) in tabCards.Reverse())
            {
                var dash = DashCardOf(inside);
                if (dash == null)
                    continue;
                var body = CardBody(ToSection(dash, IconSliders));
                Detach(dash);
                if (body != null)
                    tabs.Add(key, fallback, body, first: true);
            }
            var advanced = advancedInside == null ? null : AncestorOf<Expander>(advancedInside);
            if (advanced?.Content is FrameworkElement raw)
            {
                advanced.Content = null;
                raw.Margin = new Thickness(0);
                tabs.Add("po_tab_raw", "Raw values", raw);
            }
            page.Add(ColOptions, tabs);
            foreach (var card in mission.Where(c => c != null))
                page.Add(ColMission, Prepared(card));
            masonry.Children.Clear();
            host.Content = page;
        }

        /// <summary>The first card of type T on the page around <paramref name="inside"/> (cards built in code, like lifecycle cards).</summary>
        private static T CardOn<T>(FrameworkElement inside) where T : FrameworkElement
        {
            var masonry = AncestorOf<MasonryPanel>(inside);
            return masonry == null ? null : LogicalDescendants(masonry).OfType<T>().FirstOrDefault();
        }

        private void PrepareOtherPages()
        {
            PageTabs("weapoptions");
            PageTabs("objoptions", ObjOptions);
            PageTabs("gotooptions", GotoOptions);
            PageTabs("zoneoptions", ZoneOptions);
            PageTabs("dooroptions");
            PageTabs("fixtureoptions");
        }

        private void ArrangeOtherPages()
        {
            ArrangeDashPage("weapoptions",
                new[] { OnLeft(WeapModelCard), OnLeft(tbweaplocx, IconPin, hero: true, placement: true) },
                new (FrameworkElement, string, string)[] { (WeapPickupCard, "wp_tab_ammo", "Ammo and attachments"), (tbweapdmgmlt, "options", "Options") },
                ddweaponteam, new FrameworkElement[] { CardOn<LifecycleCard>(ddweapspawnon) });
            ArrangeDashPage("objoptions",
                new[] { OnLeft(ObjModelCard), OnLeft(ObjTransformCard), OnLeft(tbobjmodel, IconBox) },
                new (FrameworkElement, string, string)[] { (tbobjrender, "other", "Other") },
                ddobjteam, new FrameworkElement[] { ObjExtraRules });
            // Location page: shape card left (variant A of the mockups), checkpoint, vehicle and display as the first tabs.
            var gotoTabs = BuildGotoTabs();
            ArrangeDashPage("gotooptions",
                new[] { OnLeft(tbgotostartx, IconPin, hero: true) },
                new (FrameworkElement, string, string)[0],
                ddgototeam, new FrameworkElement[] { GotoExtraRules });
            var gotoOptions = PageTabs("gotooptions");
            foreach (var (body, key, fallback) in gotoTabs.Reverse())
                gotoOptions.Add(key, fallback, body, first: true);
            FinishGotoShape();
            ArrangeDashPage("zoneoptions",
                new[] { OnLeft(ddzonetype, "M4,4 L20,4 L20,20 L4,20 Z M4,10 L20,10", hero: true), OnLeft(ZoneTypeSettingsCard) },
                new (FrameworkElement, string, string)[] { (ddzonevariation, "card_shape", "Shape and size") },
                ddzoneteam, new FrameworkElement[] { CardOn<ZoneLifecycleCard>(ddzonetype) });
            ArrangeDashPage("dooroptions",
                new[] { OnLeft(tbdoorslocx, IconPin, hero: true, placement: true), OnLeft(tbdoorsfopen, "M6,21 L6,4 L16,4 L18,6 L18,21 M6,21 L20,21 M13,13 L15,13") },
                new (FrameworkElement, string, string)[] { (tbdoorsudrle, "dr_updateon", "Update on") },
                tbdoorsbits, new FrameworkElement[0]);
            ArrangeDashPage("fixtureoptions",
                new[] { OnLeft(lblcdefhovered, IconBox, hero: true), OnLeft(cbcdefhide, IconSliders) },
                new (FrameworkElement, string, string)[0],
                tbcdefmnswap, new FrameworkElement[0]);
        }

        // A card for the page columns: out of its old place, no column margins of the old grid.
        private static FrameworkElement Prepared(FrameworkElement card)
        {
            Detach(card);
            card.ClearValue(Grid.ColumnProperty);
            card.Margin = new Thickness(0);
            card.VerticalAlignment = VerticalAlignment.Top;
            if (card is SectionCard s && !s.IsHero)
                s.CanCollapse = true;
            return card;
        }
    }
}
