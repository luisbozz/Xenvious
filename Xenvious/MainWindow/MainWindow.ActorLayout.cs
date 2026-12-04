using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Xenvious
{
    // Part of MainWindow: Actors page layout in the shared page grid (MainWindow.PageLayout.cs): left model,
    // placement, combat and goto points; middle the options tabs; right rules and lifecycle.
    public partial class MainWindow
    {
        private GotoRouteView _actorRoute;

        /// <summary>
        /// Rearranges the existing actor cards into three columns. The page's controls and their
        /// handlers stay; only their place changes. Runs after InitCatalogPages (placement card
        /// already under the model card).
        /// </summary>
        /// <summary>
        /// Turns the label + switch rows (FormRow with FormLabel and FormToggle) of a panel into chips,
        /// so a tab reads like the option chips around it. The switches keep their names and handlers;
        /// rows in a row become one chip row. Uid "search" keeps them in the side list search.
        /// </summary>
        private void RowsToChips(Panel panel)
        {
            var formRow = TryFindResource("FormRow");
            var chipStyle = (Style)FindResource("ChipToggle");
            WrapPanel chips = null;
            foreach (var child in panel.Children.Cast<UIElement>().ToList())
            {
                var box = child is Grid row && row.Style == formRow ? row.Children.OfType<CheckBox>().FirstOrDefault() : null;
                var label = box == null ? null : ((Grid)child).Children.OfType<TextBlock>().FirstOrDefault();
                if (box == null || label == null)
                {
                    chips = null;
                    continue;
                }
                int at = panel.Children.IndexOf(child);
                panel.Children.Remove(child);
                ((Grid)child).Children.Remove(box);
                var text = System.Windows.Data.BindingOperations.GetBinding(label, TextBlock.TextProperty);
                if (text != null)
                    box.SetBinding(ContentControl.ContentProperty, text);
                else
                    box.Content = label.Text;
                box.Style = chipStyle;
                box.Uid = "search";
                box.ClearValue(Grid.ColumnProperty);
                box.ClearValue(FrameworkElement.HorizontalAlignmentProperty);
                if (chips == null)
                {
                    chips = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
                    panel.Children.Insert(at, chips);
                }
                chips.Children.Add(box);
            }
        }

        private void InitActorLayout()
        {
            var dashCard = (Style)FindResource("DashCard");
            Border CardOf(FrameworkElement c)
            {
                while (c != null && !(c is Border b && b.Style == dashCard))
                    c = c.Parent as FrameworkElement;
                return (Border)c;
            }
            Panel BodyOf(Border card) => ((DockPanel)card.Child).Children.OfType<Panel>().Last();
            // The row a field sits in: past the grid cells around it.
            FrameworkElement RowOf(FrameworkElement c)
            {
                while (c.Parent is Grid || c.Parent is StackPanel cell && cell.Children.Count <= 2 && cell.Parent is Grid)
                    c = (FrameworkElement)c.Parent;
                return c;
            }
            T Detach<T>(T e) where T : FrameworkElement
            {
                if (e.Parent is Panel p) p.Children.Remove(e);
                else if (e.Parent is ContentControl cc) cc.Content = null;
                else if (e.Parent is Decorator d) d.Child = null;
                return e;
            }

            FrameworkElement start = ActorModelCard;
            while (start != null && !(start is MasonryPanel))
                start = start.Parent as FrameworkElement;
            if (!(start is MasonryPanel masonry) || !(ActorModelCard.Parent is StackPanel who))
                return;
            var allCards = masonry.Children.OfType<Panel>().SelectMany(p => p.Children.OfType<Border>()).Where(b => b.Style == dashCard).ToList();

            var combat = CardOf(ddActorweap);
            var behaviour = CardOf(cbactorstationary);
            var proofs = CardOf(cbactorbulletproof);
            var respawn = CardOf(ddActorrsp);
            var gotoCard = CardOf(ddActorgoto);
            var oldRule = CardOf(ddactorspawnon);
            var placement = CardOf(tbactorlocx);

            // Advanced groups: relations and vehicle come out of the combat card, the rest are
            // whole card bodies.
            var combatBody = BodyOf(combat);
            var carLabelAt = combatBody.Children.IndexOf(ddActorcar) - 1;
            var vehicle = new StackPanel();
            var relations = new StackPanel();
            var moved = combatBody.Children.Cast<UIElement>().Skip(carLabelAt).ToList();
            foreach (FrameworkElement e in moved)
            {
                Detach(e);
                if (e == ddActorcar || moved.IndexOf(e) == 0)
                    vehicle.Children.Add(e);
                else if (!(e is System.Windows.Shapes.Rectangle))
                    relations.Children.Add(e);
            }
            // The icon size shares a row with the cash; it goes to the map icon group with "blip off".
            var mapIcon = new StackPanel();
            var iconSize = Detach((FrameworkElement)tbactorblipsize.Parent);
            iconSize.Margin = new Thickness(0, 0, 0, 4);
            mapIcon.Children.Add(iconSize);
            mapIcon.Children.Add(Detach(RowOf(cbactorblipoff)));
            var death = new StackPanel();
            death.Children.Add(Detach(RowOf(tbactorpcash)));
            foreach (FrameworkElement e in BodyOf(proofs).Children.Cast<FrameworkElement>().ToList())
                death.Children.Add(Detach(e));

            // The options card of the page grid (MainWindow.PageLayout.cs): every topic a tab.
            var advanced = NewOptionsCard();
            advanced.Add("ag_relations", "Relations", relations);
            var behaviourBody = (Panel)Detach(BodyOf(behaviour));
            advanced.Add("ag_behaviour", "Behaviour", behaviourBody);
            advanced.Add("ag_vehicle", "Vehicle", vehicle);
            advanced.Add("ag_death", "Proofs & death", death);
            advanced.Add("ag_mapicon", "Map icon", mapIcon);
            // Tabs for the ped options that have no place on the page yet (Controls/PedOptionsCard.cs).
            var aggroTab = new StackPanel();
            advanced.Add("pdo_g_aggro", "Aggro", aggroTab);
            var combatTab = new StackPanel();
            advanced.Add("pdo_g_combat", "Combat", combatTab);

            // When: lifecycle with respawn and "action on", then the rules card.
            var lifecycle = new LifecycleCard();
            lifecycle.Attach(ddactorspawnon, ddactorspawnteam, tbactorspawnrule, ddactorteamclear, tbactorclearrule, true);
            Detach(lifecycle);
            lifecycle.Margin = new Thickness(0, 0, 0, 12);
            lifecycle.AddSection("asrlactionon", "Action on", "AccentBrush", "M5,12 L19,12 M13,6 L19,12 L13,18", Detach(RowOf(ddactoractionon)));
            var respawnBody = (Panel)Detach(BodyOf(respawn));
            lifecycle.AddSection("actorrsp", "Respawn", "AccentBrush", "M4,12 A8,8 0 0 1 18,7 L20,9 M20,12 A8,8 0 0 1 6,17 L4,15 M20,4 L20,9 L15,9 M4,20 L4,15 L9,15", respawnBody);
            // The old rule card keeps its raw fields (priority bits, rule per team) as a group.
            oldRule.Visibility = Visibility.Visible;
            var raw = BodyOf(oldRule);
            advanced.Add("ag_raw", "Raw rule data", Detach(raw));

            // Goto: the route view gets the page's own fields, regrouped. Route-wide settings
            // (loop, vehicle speed, hover/rappel) go on top; the point's fields under its step.
            var gotoBody = BodyOf(gotoCard);
            ((FrameworkElement)ddActorgoto.Parent).Visibility = Visibility.Collapsed;
            FrameworkElement CellOf(FrameworkElement box, string key = null, string fallback = null)
            {
                var cell = box.Parent is StackPanel c && c.Children.Count <= 2 ? (FrameworkElement)c : box;
                if (key != null && cell is StackPanel sc && sc.Children.Count == 2 && sc.Children[0] is TextBlock label)
                {
                    label.Text = TranslateOr(key, fallback);
                    label.SetResourceReference(StyleProperty, "FieldLabel");
                }
                return Detach(cell);
            }
            Grid Pair(FrameworkElement a, FrameworkElement b)
            {
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                // The cells keep the column they had in the page's grid; reset it.
                Grid.SetColumn(a, 0);
                g.Children.Add(a);
                if (b != null) { Grid.SetColumn(b, 2); g.Children.Add(b); }
                return g;
            }
            var routeOptions = new StackPanel();
            foreach (var flag in new FrameworkElement[] { cbactoractvloop, cbactoractvhadest, cbactoractvradest, cbactoractvrpadest })
                routeOptions.Children.Add(Detach(RowOf(flag)));
            var vehSpeed = CellOf(tbactoractvvehspeed, "gr_vehspeed", "Vehicle speed (whole route)");
            var sizeCell = CellOf(tbactoractvsize, "gr_radius", "Arrival radius");
            routeOptions.Children.Add(Pair(vehSpeed, null));
            routeOptions.Children.Add(BuildGotoCopyPanel(() => _actorRoute?.Refresh()));

            TextBlock Heading(string key, string fallback)
            {
                var t = new TextBlock { Text = TranslateOr(key, fallback) };
                t.SetResourceReference(StyleProperty, "FieldLabel");
                return t;
            }
            TextBlock Note(string key, string fallback)
            {
                var t = new TextBlock { Text = TranslateOr(key, fallback), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
                t.SetResourceReference(TextBlock.ForegroundProperty, "FaintTextBrush");
                return t;
            }
            var details = new StackPanel();
            details.Children.Add(Heading("gr_pos", "Position"));
            details.Children.Add(Detach(RowOf(tbactoractvx)));
            details.Children.Add(Pair(sizeCell, CellOf(tbactoractvspeed, "gr_speed", "Speed")));
            details.Children.Add(Pair(CellOf(tbactoractvawt, "gr_waitms", "Wait (ms)"), null));
            // Trigger area (FMMC_AOGT_TAP / _TAR): position and radius belong together.
            details.Children.Add(Heading("gr_trigger", "Trigger area"));
            details.Children.Add(Note("gr_trigger_hint", "Optional. Position 0,0,0 = no trigger area."));
            details.Children.Add(Detach(RowOf(tbactoractvawlx)));
            details.Children.Add(Pair(CellOf(tbactoractvawlr, "gr_trigr", "Trigger radius"), null));
            var rawGoto = new Expander { Header = TranslateOr("gr_raw", "Raw values"), IsExpanded = false, Margin = new Thickness(0, 4, 0, 0) };
            rawGoto.SetResourceReference(StyleProperty, "CardExpander");
            var rawPanel = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            rawPanel.Children.Add(Pair(CellOf(tbactoractvachf), CellOf(tbactoractvawr)));
            rawPanel.Children.Add(Pair(CellOf(tbactoractvags), CellOf(tbactoractvbs)));
            rawGoto.Content = rawPanel;
            details.Children.Add(rawGoto);
            // Whatever is left of the old card body (separators, labels) stays out of sight.
            gotoBody.Visibility = Visibility.Collapsed;

            long Point(long field, int i) => field + GTA.Offsets.Editor.Actor.NEXT * ddactorno.SelectedIndex + i * GTA.Offsets.Editor.Actor.actv_NEXT;
            bool GotoLive() => m.IsProcOpen && ddactorno.SelectedIndex >= 0 && GTA.Offsets.Editor.Actor.actv_NEXT > 0;
            _actorRoute = new GotoRouteView(ddActorgoto, GotoLive,
                i => new GotoPoint
                {
                    X = new Global(Point(GTA.Offsets.Editor.Actor.actvx, i)).Get<float>(),
                    Y = new Global(Point(GTA.Offsets.Editor.Actor.actvy, i)).Get<float>(),
                    Z = new Global(Point(GTA.Offsets.Editor.Actor.actvz, i)).Get<float>(),
                    WaitMs = new Global(Point(GTA.Offsets.Editor.Actor.awt, i)).Get<int>(),
                    Bits = new Global(Point(GTA.Offsets.Editor.Actor.actv_bs, i)).Get<int>(),
                    Radius = GTA.Offsets.Editor.Actor.agrd == 0 ? 0f : new Global(Point(GTA.Offsets.Editor.Actor.agrd, i)).Get<float>(),
                },
                () => (new Global(GTA.Offsets.Editor.Actor.locx + GTA.Offsets.Editor.Actor.NEXT * ddactorno.SelectedIndex).Get<float>(),
                       new Global(GTA.Offsets.Editor.Actor.locy + GTA.Offsets.Editor.Actor.NEXT * ddactorno.SelectedIndex).Get<float>()),
                i =>
                {
                    ddActorgoto.SelectedIndex = i;
                    Btnactorgetlocgoto.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                },
                (a, b) =>
                {
                    // A point is 28 slots from f_0 (the one-int bit array's size slot, left alone) on.
                    long start = GTA.Offsets.Editor.Actor.actv_bs - 1;
                    for (int f = 1; f < GTA.Offsets.Editor.Actor.actv_NEXT; f++)
                    {
                        var ga = new Global(Point(start + f, a));
                        var gb = new Global(Point(start + f, b));
                        int va = ga.Get<int>(), vb = gb.Get<int>();
                        ga.SetInt(vb);
                        gb.SetInt(va);
                    }
                    GetActorACTVValues();
                },
                (i, bit, on) =>
                {
                    var g = new Global(Point(GTA.Offsets.Editor.Actor.actv_bs, i));
                    int v = g.Get<int>();
                    g.SetInt(on ? v | (1 << bit) : v & ~(1 << bit));
                    GetActorACTVValues();
                },
                routeOptions, details)
            {
                DeleteLast = i =>
                {
                    foreach (var f in new[] { GTA.Offsets.Editor.Actor.actvx, GTA.Offsets.Editor.Actor.actvy, GTA.Offsets.Editor.Actor.actvz })
                        new Global(Point(f, i)).SetFloat(0f);
                    GetActorACTVValues();
                },
            };
            gotoBody = new StackPanel();
            gotoBody.Children.Add(_actorRoute);
            // Goto points in a collapsible card, closed by default: most actors never move.
            var gotoSection = new SectionCard
            {
                Style = (Style)FindResource(typeof(SectionCard)),
                Title = TranslateOr("actorgoto", "Goto Points"),
                Icon = System.Windows.Media.Geometry.Parse("M5,19 L9,11 L14,14 L19,5"),
                CanCollapse = true,
                IsExpanded = false,
                Margin = new Thickness(0, 0, 0, 12),
            };
            // Another actor: the card opens when it has goto points and closes when not; while the
            // same actor stays, the user's choice holds.
            int routeActor = -2;
            _actorRoute.Changed += n =>
            {
                gotoSection.Summary = n == 0 ? TranslateOr("gr_none", "none") : string.Format(TranslateOr("gr_count", "{0} points"), n);
                if (m.IsProcOpen && ddactorno.SelectedIndex != routeActor)
                {
                    routeActor = ddactorno.SelectedIndex;
                    gotoSection.IsExpanded = n > 0;
                }
            };

            // Combat like the mockup: style as tiles, accuracy and health as stepped sliders.
            TextBlock LabelOf(ComboBox box) => box.Parent is Panel p && p.Children.IndexOf(box) > 0 ? p.Children[p.Children.IndexOf(box) - 1] as TextBlock : null;
            ComboViews.Tiles(ddActorcombat, 3);
            // Combat style first and full width; idle then gets its row alone.
            if (ddActorcombat.Parent is StackPanel styleCell && styleCell.Parent is Grid styleGrid)
            {
                styleGrid.Children.Remove(styleCell);
                Grid.SetColumn(styleCell, 0);
                combatBody.Children.Insert(0, styleCell);
                foreach (FrameworkElement rest in styleGrid.Children)
                {
                    Grid.SetColumn(rest, 0);
                    Grid.SetColumnSpan(rest, Math.Max(1, styleGrid.ColumnDefinitions.Count));
                }
            }
            ComboViews.Steps(ddActoraccu, LabelOf(ddActoraccu));
            ComboViews.Steps(ddActorhealth, LabelOf(ddActorhealth));
            foreach (var box in new[] { tbactoractvx, tbactoractvy, tbactoractvz, tbactorlocx, tbactorlocy, tbactoractvawt, tbactoractvbs })
                box.TextChanged += (_, __) => { if (!box.IsKeyboardFocused) _actorRoute.Refresh(); };
            ddactorno.SelectionChanged += (_, __) => _actorRoute.Refresh();

            // Columns. Cards not placed above go into the advanced card, so nothing gets lost.
            var handled = new HashSet<Border> { combat, behaviour, proofs, respawn, gotoCard, oldRule, placement };
            foreach (var card in allCards)
                Detach(card);
            foreach (var card in allCards.Where(c => !handled.Contains(c)))
                advanced.Add("ag_more", ((card.Child as DockPanel)?.Children.OfType<Border>().FirstOrDefault()?.Child as TextBlock)?.Text ?? "…", card);
            Detach(ActorExtraRules);
            masonry.Children.Clear();

            // The page grid: left model, placement, combat and goto points; middle the options; right rules and lifecycle.
            // Goto points: the first tab of the options card.
            advanced.Add("actorgoto", "Goto Points", gotoBody, first: true);
            var placementCard = ToSection(placement, "M12,21 C12,21 5,14.8 5,9.5 A7,7 0 0 1 19,9.5 C19,14.8 12,21 12,21 Z", hero: true);
            if (placementCard.Content is Panel placementFields)
                CompactPlacement(placementCard, placementFields, null);
            var combatCard = ToSection(combat, "M5,19 L19,5 M15,5 L19,5 L19,9 M9,15 L5,19 M8,12 L12,16");
            ActorModelCard.Compact = true;
            ActorModelCard.IsHero = false;
            ActorModelCard.HeaderIcon = System.Windows.Media.Geometry.Parse("M12,4 A3,3 0 1 0 12,10 A3,3 0 1 0 12,4 M6,21 C6,16 8,13 12,13 C16,13 18,16 18,21");
            var page = new PageColumns { Margin = masonry.Margin };
            page.Add(ColMain, Prepared(ActorModelCard));
            page.Add(ColMain, placementCard);
            page.Add(ColMain, combatCard);
            page.Add(ColOptions, Prepared(advanced));
            page.Add(ColMission, Prepared(ActorExtraRules));
            page.Add(ColMission, Prepared(lifecycle));
            if (masonry.Parent is ScrollViewer scroll)
                scroll.Content = page;

            // The switches of the advanced tabs as chips, like the ped options below them.
            foreach (var tab in new Panel[] { relations, behaviourBody, vehicle, death, mapIcon })
                RowsToChips(tab);

            // The ped options go into the tabs of the same topic; spawn and Mission Flags into the lifecycle card.
            PedOptions.Host("pdo_g_aggro", aggroTab, () => advanced.Show(aggroTab));
            PedOptions.Host("pdo_g_combat", combatTab, () => advanced.Show(combatTab));
            PedOptions.Host("pdo_g_weapons", combatTab, () => advanced.Show(combatTab), heading: true);
            PedOptions.Host("pdo_g_damage", death, () => advanced.Show(death), heading: true);
            PedOptions.Host("pdo_g_vehicle", vehicle, () => advanced.Show(vehicle), heading: true);
            PedOptions.Host("pdo_g_moves", behaviourBody, () => advanced.Show(behaviourBody), heading: true);
            PedOptions.Host("pdo_g_hud", mapIcon, () => advanced.Show(mapIcon), heading: true);
            PedOptions.Host("po_g_appear", lifecycle.AppearExtras, () => lifecycle.IsExpanded = true);
            PedOptions.Host("pdo_g_respawn", respawnBody, () => lifecycle.IsExpanded = true);
            PedOptions.Host("po_g_cleanup", lifecycle.DisappearExtras, () => lifecycle.IsExpanded = true);
            PedOptions.Place = (key, title, content) =>
            {
                lifecycle.AddSection(key, title, "AccentBrush", OptionIcons.Flag, content);
                return () => lifecycle.BringIntoView();
            };
            PedOptions.Mount();
        }
    }
}
