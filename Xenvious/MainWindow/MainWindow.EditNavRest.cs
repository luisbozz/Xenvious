using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Xenvious
{
    // Part of MainWindow: ending and resting the side list search. × and Esc end it; jumping to a hit or
    // clicking into the page lets it rest (list back, query grey, a chip brings the hits back).
    public partial class MainWindow
    {
        private bool _editNavResting;
        private int _editNavHitCount;
        private Button _editNavClear;

        private void InitEditNavSearch()
        {
            if (!(tbEditNavSearch.Parent is Grid box))
                return;
            _editNavClear = new Button
            {
                Content = "×", Width = 22, Height = 22, Padding = new Thickness(0), FontSize = 14,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 2, 0), Visibility = Visibility.Collapsed, Focusable = false,
                ToolTip = TranslateOr("editnav_clear", "End the search (Esc)"),
            };
            _editNavClear.SetResourceReference(StyleProperty, "FormButton");
            _editNavClear.Click += (_, __) => tbEditNavSearch.Text = "";
            box.Children.Add(_editNavClear);
            tbEditNavSearch.Padding = new Thickness(4, 6, 28, 6);
            tbEditNavSearch.PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape && tbEditNavSearch.Text.Length > 0)
                {
                    tbEditNavSearch.Text = "";
                    e.Handled = true;
                }
            };
            // Back into the field: the resting hits come back.
            tbEditNavSearch.GotKeyboardFocus += (_, __) => WakeEditNavSearch();
            // The field can still have the focus (a click into the page does not always take it).
            tbEditNavSearch.PreviewMouseDown += (_, __) => WakeEditNavSearch();
            // A click anywhere outside the side list lets an open search rest.
            PreviewMouseDown += (_, e) =>
            {
                if (_editNavResting || tbEditNavSearch.Text.Trim().Length == 0 || !(e.OriginalSource is DependencyObject source))
                    return;
                var list = AncestorOf<Border>(EditNavResults);
                while (list != null && !(list.Parent is Grid))
                    list = AncestorOf<Border>(list);
                for (var at = source; at != null; at = at is Visual || at is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(at) : LogicalTreeHelper.GetParent(at))
                    if (at == list)
                        return;
                RestEditNavSearch();
            };
        }

        /// <summary>The list comes back, the query stays (grey) with a chip that shows the hits again.</summary>
        private void RestEditNavSearch()
        {
            if (tbEditNavSearch.Text.Trim().Length == 0)
                return;
            _editNavResting = true;
            tbEditNavSearch.SetResourceReference(ForegroundProperty, "FaintTextBrush");
            EditNavResults.Children.Clear();
            var back = new Button
            {
                Content = "↺  " + string.Format(TranslateOr("editnav_backtohits", "Back to {0} hits"), _editNavHitCount),
                Height = 26, Padding = new Thickness(10, 0, 10, 0), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(6, 2, 0, 6), Focusable = false,
            };
            back.SetResourceReference(StyleProperty, "FormButton");
            back.Click += (_, __) => WakeEditNavSearch();
            EditNavResults.Children.Add(back);
            EditNavList.Visibility = Visibility.Visible;
        }

        private void WakeEditNavSearch()
        {
            if (!_editNavResting)
                return;
            _editNavResting = false;
            tbEditNavSearch.SetResourceReference(ForegroundProperty, "TextColor");
            tbEditNavSearch_TextChanged(tbEditNavSearch, null);
        }
    }
}
