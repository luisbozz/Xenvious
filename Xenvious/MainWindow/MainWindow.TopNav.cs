using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Xenvious
{
    // Part of MainWindow: the top navigation shows only its icons (names as tool tips) when the window is too narrow for the names.
    public partial class MainWindow
    {
        private double _navFullWidth;

        private void InitTopNav()
        {
            // No scroll bar under the buttons: they get narrower instead.
            panelTopSwitcher.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
            panelTopSwitcher.SizeChanged += (_, __) => UpdateTopNav();
            Dispatcher.BeginInvoke(new Action(UpdateTopNav), DispatcherPriority.Loaded);
        }

        private void UpdateTopNav()
        {
            var navLabel = TryFindResource("NavLabel");
            var labels = LogicalDescendants(panelTopSwitcher).OfType<TextBlock>().Where(t => t.Style == navLabel).ToList();
            if (labels.Count == 0)
                return;
            bool compact = labels.Any(l => l.Visibility != Visibility.Visible);
            // The width the buttons need with their names, measured while the names show.
            if (!compact)
                _navFullWidth = panelTopSwitcher.ExtentWidth;
            bool want = _navFullWidth > panelTopSwitcher.ViewportWidth + 1;
            if (want == compact)
                return;
            foreach (var label in labels)
            {
                label.Visibility = want ? Visibility.Collapsed : Visibility.Visible;
                for (var at = LogicalTreeHelper.GetParent(label); at != null; at = LogicalTreeHelper.GetParent(at))
                    if (at is Button button)
                    {
                        button.ToolTip = want ? label.Text : null;
                        break;
                    }
            }
        }
    }
}
