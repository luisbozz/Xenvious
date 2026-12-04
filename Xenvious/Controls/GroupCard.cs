using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Xenvious
{
    /// <summary>
    /// A card with a row of topic tabs and one topic shown at a time: the options card of the
    /// edit pages (and "Advanced" on the actors page). A tab can be hidden (a model tab for another
    /// model) or come first and selected (the model tab of the model shown). Until a tab is clicked
    /// the first tab is shown, so a page always opens on its first topic.
    /// </summary>
    public class GroupCard : SectionCard
    {
        private sealed class Group
        {
            public string Key, Label;
            public ToggleButton Tab;
            public FrameworkElement Content;
        }

        private readonly WrapPanel _tabs = new WrapPanel();
        // Every tab's content stays in the card (only the picked one visible), so the side list
        // search finds fields on tabs that are not open.
        private readonly Grid _host = new Grid();
        private readonly List<Group> _groups = new List<Group>();
        private Group _shown;
        private bool _picked;

        public GroupCard()
        {
            Style = (Style)MainWindow.Instance.FindResource(typeof(SectionCard));
            CanCollapse = true;
            var body = new StackPanel();
            // Same dark box as the header navigation.
            var box = new Border { Child = _tabs, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 12) };
            box.SetResourceReference(StyleProperty, "NavGroup");
            body.Children.Add(box);
            body.Children.Add(_host);
            Content = body;
        }

        /// <summary>Adds a tab; <paramref name="first"/> puts it before the others (model tabs).</summary>
        public void Add(string key, string fallback, FrameworkElement content, bool first = false)
        {
            var g = new Group { Key = key, Label = MainWindow.Instance.TranslateOr(key, fallback), Content = content };
            g.Tab = new ToggleButton { Style = (Style)MainWindow.Instance.FindResource("NavTab"), Content = g.Label, FontSize = 13, Padding = new Thickness(9, 5, 9, 5) };
            g.Tab.Click += (_, __) => { _picked = true; Select(g); };
            content.Visibility = Visibility.Collapsed;
            _host.Children.Add(content);
            if (first)
            {
                _groups.Insert(0, g);
                _tabs.Children.Insert(0, g.Tab);
            }
            else
            {
                _groups.Add(g);
                _tabs.Children.Add(g.Tab);
            }
            if (!_picked)
                Select(_groups.Find(x => x.Tab.Visibility == Visibility.Visible) ?? g);
        }

        /// <summary>Shows or hides a tab; a model tab that appears is picked, a hidden tab gives way to the first shown one.</summary>
        public void SetShown(FrameworkElement content, bool shown, bool pickWhenShown = false)
        {
            var g = _groups.Find(x => x.Content == content);
            if (g == null)
                return;
            bool was = g.Tab.Visibility == Visibility.Visible;
            g.Tab.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            if (shown && !was && pickWhenShown)
                Select(g);
            else if (!shown && _shown == g)
            {
                var next = _groups.Find(x => x.Tab.Visibility == Visibility.Visible);
                if (next != null)
                    Select(next);
            }
        }

        /// <summary>Shows the tab that holds <paramref name="content"/> (search hits, jumps).</summary>
        public void Show(FrameworkElement content)
        {
            var g = _groups.Find(x => x.Content == content);
            if (g == null)
                return;
            IsExpanded = true;
            Select(g);
            BringIntoView();
        }

        /// <summary>Picks the tab that holds <paramref name="element"/> (a search hit); false when it is on none.</summary>
        public bool ShowFor(DependencyObject element)
        {
            for (var at = element; at != null; at = LogicalTreeHelper.GetParent(at))
            {
                var g = _groups.Find(x => x.Content == at);
                if (g != null)
                {
                    IsExpanded = true;
                    Select(g);
                    return true;
                }
            }
            return false;
        }

        private void Select(Group g)
        {
            _shown = g;
            foreach (var x in _groups)
            {
                x.Tab.IsChecked = x == g;
                x.Content.Visibility = x == g ? Visibility.Visible : Visibility.Collapsed;
            }
            Summary = g.Label;
        }
    }
}
