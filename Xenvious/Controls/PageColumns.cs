using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace Xenvious
{
    /// <summary>
    /// The card columns of the edit pages: main (model, placement), options, mission (rules,
    /// lifecycle). Each card stays in the column it was given (PageColumns.Column), so folding a card
    /// only moves the cards below it, never cards into another column (MasonryPanel re-sorted them on
    /// every height change). Narrow: two columns, the last one under the first; very narrow: one
    /// column in the same order.
    /// </summary>
    public class PageColumns : Panel
    {
        public static readonly DependencyProperty ColumnProperty = DependencyProperty.RegisterAttached(
            "Column", typeof(int), typeof(PageColumns), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsParentMeasure));

        public static int GetColumn(UIElement e) => (int)e.GetValue(ColumnProperty);
        public static void SetColumn(UIElement e, int column) => e.SetValue(ColumnProperty, column);

        /// <summary>Columns the page has (2 for pages without a mission column).</summary>
        public int Columns { get; set; } = 3;
        public double MinColumnWidth { get; set; } = 330;
        public double Spacing { get; set; } = 14;

        private readonly List<Rect> _slots = new List<Rect>();

        public void Add(int column, UIElement card)
        {
            SetColumn(card, column);
            Children.Add(card);
        }

        // Which visual column a card's column lands in for the number of columns that fit.
        private int Slot(int column, int fit)
        {
            column = Math.Max(0, Math.Min(Columns - 1, column));
            if (fit >= Columns)
                return column;
            if (fit == 1)
                return 0;
            // Two columns: the last column (options) goes under the first.
            return column == Columns - 1 ? 0 : Math.Min(column, fit - 1);
        }

        protected override Size MeasureOverride(Size available)
        {
            double width = double.IsInfinity(available.Width) ? (MinColumnWidth + Spacing) * Columns - Spacing : available.Width;
            int fit = Math.Max(1, Math.Min(Columns, (int)((width + Spacing) / (MinColumnWidth + Spacing))));
            double columnWidth = Math.Max(0, (width - Spacing * (fit - 1)) / fit);
            var heights = new double[fit];
            _slots.Clear();
            // In two-column mode the options come after the properties: lay out by logical column, then order.
            var order = new List<(UIElement Child, int Index)>();
            for (int i = 0; i < InternalChildren.Count; i++)
                order.Add((InternalChildren[i], i));
            order.Sort((a, b) =>
            {
                int ca = GetColumn(a.Child), cb = GetColumn(b.Child);
                return ca != cb ? ca.CompareTo(cb) : a.Index.CompareTo(b.Index);
            });
            var rects = new Rect[InternalChildren.Count];
            foreach (var (child, index) in order)
            {
                child.Measure(new Size(columnWidth, double.PositiveInfinity));
                if (child.Visibility == Visibility.Collapsed)
                {
                    rects[index] = Rect.Empty;
                    continue;
                }
                int slot = Slot(GetColumn(child), fit);
                double top = heights[slot] > 0 ? heights[slot] + Spacing : 0;
                rects[index] = new Rect(slot * (columnWidth + Spacing), top, columnWidth, child.DesiredSize.Height);
                heights[slot] = top + child.DesiredSize.Height;
            }
            _slots.AddRange(rects);
            double height = 0;
            foreach (double h in heights)
                height = Math.Max(height, h);
            return new Size(width, height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            for (int i = 0; i < InternalChildren.Count && i < _slots.Count; i++)
            {
                var r = _slots[i];
                InternalChildren[i].Arrange(r.IsEmpty ? new Rect(0, 0, 0, 0) : r);
            }
            return finalSize;
        }
    }
}
