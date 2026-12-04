using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Xenvious
{
    /// <summary>
    /// Compact model display for the Props, Dynamic Props and Actor pages (replaces the old
    /// category / list column). The page tells it the current model with SetModel; it raises
    /// CatalogRequested for the catalog and Picked when a chip is clicked.
    /// </summary>
    public partial class ModelCard : UserControl
    {
        private uint _hash;
        private bool _hasModel;

        public ModelCard()
        {
            InitializeComponent();
            ModelCatalogStore.ShowOnPageChanged += (_, __) => RefreshChips();
        }

        /// <summary>Accent frame for the page's main card (the Vehicles page).</summary>
        public bool IsHero
        {
            set
            {
                if (value) Frame.SetResourceReference(System.Windows.Controls.Border.BorderBrushProperty, "AccentBrush");
                else Frame.BorderBrush = System.Windows.Media.Brushes.Transparent;
                Ring.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        /// <summary>A smaller picture and name, for the first column of the edit pages (MainWindow.PageLayout.cs).</summary>
        public bool Compact
        {
            set
            {
                PictureButton.Width = value ? 96 : 150;
                PictureButton.Height = value ? 72 : 112;
                NameText.FontSize = value ? 15 : 16;
            }
        }

        /// <summary>Icon in the header, like the SectionCard cards next to it.</summary>
        public System.Windows.Media.Geometry HeaderIcon
        {
            set
            {
                IconPath.Data = value;
                IconTile.Visibility = value == null ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        /// <summary>Chips under the name that say what the entity does in the mission.</summary>
        public void SetInfo(IEnumerable<UIElement> chips)
        {
            InfoChips.Children.Clear();
            foreach (var chip in chips)
                InfoChips.Children.Add(chip);
        }

        /// <summary>
        /// A warning under the model with models to switch to (clicking one picks it); null
        /// text hides it.
        /// </summary>
        public void SetWarning(string text, IEnumerable<uint> suggestions = null)
        {
            WarnPanel.Visibility = text == null ? Visibility.Collapsed : Visibility.Visible;
            WarnText.Text = text ?? "";
            WarnChips.Children.Clear();
            if (text == null || suggestions == null)
                return;
            var items = Items?.Invoke();
            foreach (uint hash in suggestions)
            {
                var item = items?.FirstOrDefault(i => i.Hash == hash);
                if (item == null)
                    continue;
                var chip = new Button { Style = (Style)FindResource("Chip"), Content = item.Name, ToolTip = item.Detail };
                chip.Click += (_, __) => Picked?.Invoke(this, item);
                WarnChips.Children.Add(chip);
            }
        }

        /// <summary>The list the card looks models up in ("prop" or "actor" items).</summary>
        public Func<IReadOnlyList<CatalogItem>> Items { get; set; }

        public event EventHandler CatalogRequested;
        public event EventHandler<CatalogItem> Picked;

        /// <summary>
        /// Replaces the model with a hint while there is nothing to show: nothing of this kind
        /// is placed yet, or no entry is selected. The next SetModel shows the model again.
        /// </summary>
        public void ShowEmpty(bool nothingPlaced)
        {
            _hasModel = false;
            EmptyPanel.Visibility = Visibility.Visible;
            ContentPanel.Visibility = Visibility.Collapsed;
            NothingPlaced.Visibility = nothingPlaced ? Visibility.Visible : Visibility.Collapsed;
            NothingSelected.Visibility = nothingPlaced ? Visibility.Collapsed : Visibility.Visible;
            CatalogButton.IsEnabled = false;
        }

        /// <summary>Shows a model; called by the page refresh, so it only redraws on a change.</summary>
        public void SetModel(uint hash)
        {
            if (_hasModel && hash == _hash)
                return;
            _hasModel = true;
            EmptyPanel.Visibility = Visibility.Collapsed;
            ContentPanel.Visibility = Visibility.Visible;
            CatalogButton.IsEnabled = true;
            _hash = hash;
            var item = Items?.Invoke()?.FirstOrDefault(i => i.Hash == hash);
            NameText.Text = item?.Name ?? (hash == 0 ? "–" : hash.ToString(CultureInfo.InvariantCulture));
            // Native and hash on their own lines beside the big picture.
            DetailText.Text = (item?.Detail ?? "0x" + hash.ToString("X8", CultureInfo.InvariantCulture)).Replace(" · ", "\n");
            CategoryText.Text = item?.Category ?? "";
            Thumb.Source = item?.Thumb;
            if (item != null)
                item.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(CatalogItem.Thumb) && _hash == item.Hash) Thumb.Source = item.Thumb; };
            RefreshChips();
        }

        // Double-click takes the whole line (native name or hash), not just the word between the
        // underscores, and copies it.
        private void DetailText_PreviewMouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            int at = DetailText.GetCharacterIndexFromPoint(e.GetPosition(DetailText), true);
            if (at < 0)
                return;
            // The text's own lines; a long native name may wrap on screen.
            string all = DetailText.Text;
            int start = all.LastIndexOf('\n', Math.Max(0, Math.Min(at, all.Length) - 1)) + 1;
            int end = all.IndexOf('\n', start);
            string text = all.Substring(start, (end < 0 ? all.Length : end) - start);
            DetailText.Select(start, text.Length);
            e.Handled = true;
            try
            {
                System.Windows.Clipboard.SetText(text);
            }
            catch (System.Runtime.InteropServices.COMException)
            {
                // Another program holds the clipboard; the line stays selected for Ctrl+C.
            }
        }

        /// <summary>Rebuilds the recent and favourite chips (after a pick or a favourite change).</summary>
        public void RefreshChips()
        {
            if (!ModelCatalogStore.ShowOnPage)
            {
                RecentChips.Children.Clear();
                FavoriteChips.Children.Clear();
                RecentLabel.Visibility = FavoriteLabel.Visibility = Visibility.Collapsed;
                return;
            }
            var items = Items?.Invoke();
            if (items == null || items.Count == 0)
                return;
            string kind = items[0].ImageKind;
            var byHash = new Dictionary<uint, CatalogItem>();
            foreach (var item in items)
                byHash[item.Hash] = item;

            Fill(RecentChips, RecentLabel, ModelCatalogStore.RecentHashes(kind).Take(6), byHash);
            Fill(FavoriteChips, FavoriteLabel, ModelCatalogStore.FavoriteHashes(kind).Take(12), byHash);
        }

        private void Fill(Panel panel, FrameworkElement label, IEnumerable<uint> hashes, Dictionary<uint, CatalogItem> byHash)
        {
            panel.Children.Clear();
            foreach (uint hash in hashes)
            {
                if (!byHash.TryGetValue(hash, out var item))
                    continue;
                var chip = new Button { Style = (Style)FindResource("Chip"), Content = item.Name, ToolTip = item.Detail };
                chip.Click += (_, __) => Picked?.Invoke(this, item);
                panel.Children.Add(chip);
            }
            label.Visibility = panel.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void CatalogButton_Click(object sender, RoutedEventArgs e) => CatalogRequested?.Invoke(this, EventArgs.Empty);
    }
}
