using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Xenvious
{
    /// <summary>
    /// A top-down view of a job: the GTA map, zoomed to the placed objects, with one dot
    /// per object. Positions are world coordinates; the conversion to the map image is the
    /// one Map Mover uses (MainWindow.WorldToMap), so calibrating there fixes both.
    /// </summary>
    public class JobMap : Border
    {
        /// <summary>One dot: world X/Y, its colour and, when set, a tooltip.</summary>
        public readonly struct Marker
        {
            public Marker(double x, double y, Brush fill, double size = 4, string tip = null)
            {
                X = x;
                Y = y;
                Fill = fill;
                Size = size;
                Tip = tip;
            }

            public string Tip { get; }

            public double X { get; }
            public double Y { get; }
            public Brush Fill { get; }
            public double Size { get; }
        }

        // The map image is laid out on the same 420 x 578 surface as on the Map Mover page;
        // WorldToMap returns positions on that surface.
        private const double SurfaceWidth = 420;
        private const double SurfaceHeight = 578;
        /// <summary>
        /// Never zoom in further than this many surface pixels across, or a single prop would fill
        /// the whole view (and the map image gets blurry).
        /// </summary>
        public double MinSpan { get; set; } = 12;

        private static readonly ImageSource MapImage =
            new BitmapImage(new Uri("pack://application:,,,/Images/gtav_map.jpg", UriKind.Absolute));

        private readonly Canvas _surface = new Canvas { ClipToBounds = true };
        private readonly Image _image = new Image { Source = MapImage, Stretch = Stretch.Fill, Width = SurfaceWidth, Height = SurfaceHeight };
        private readonly Canvas _tiles = new Canvas { IsHitTestVisible = false };
        private readonly Canvas _dots = new Canvas();
        private List<Marker> _markers = new List<Marker>();
        // Zoom and pan on top of the fitted view (Interactive only): 1 = fitted, pan in surface pixels.
        private double _zoom = 1;
        private Vector _pan;
        private Point? _dragFrom;

        /// <summary>A band between two world points, <see cref="Width"/> metres wide (an angled box, a route).</summary>
        public readonly struct Band
        {
            public Band(double x1, double y1, double x2, double y2, double width, Brush stroke, bool round = false)
            {
                X1 = x1; Y1 = y1; X2 = x2; Y2 = y2; Width = width; Stroke = stroke; Round = round;
            }

            /// <summary>Round ends: a band from a point to itself is a circle <see cref="Width"/> metres across.</summary>
            public bool Round { get; }

            public double X1 { get; }
            public double Y1 { get; }
            public double X2 { get; }
            public double Y2 { get; }
            public double Width { get; }
            public Brush Stroke { get; }
        }

        private List<Band> _bands = new List<Band>();

        /// <summary>Bands drawn under the markers (they do not change the fitted view).</summary>
        public void SetBands(IEnumerable<Band> bands)
        {
            _bands = bands?.ToList() ?? new List<Band>();
            Redraw();
        }

        /// <summary>Centre on the largest marker (the selected entry) at MinSpan instead of fitting all markers (the small placement preview).</summary>
        public bool FollowLargest { get; set; }

        /// <summary>Mouse wheel zooms, dragging moves the map.</summary>
        public bool Interactive { get; set; }

        public double Zoom => _zoom;

        public JobMap()
        {
            Background = MainWindow.ThemeBrush("DeepBrush");
            // The built-in image is only for when the map tiles are off; under tiles still loading
            // it showed through as a second, blurrier map.
            _image.Visibility = SatelliteTiles.Enabled ? Visibility.Collapsed : Visibility.Visible;
            CornerRadius = new CornerRadius(8);
            RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
            _surface.Children.Add(_image);
            _surface.Children.Add(_tiles);
            _surface.Children.Add(_dots);
            SatelliteTiles.TileLoaded += () => Dispatcher.BeginInvoke(new Action(() => { if (IsVisible) Redraw(); }), System.Windows.Threading.DispatcherPriority.Background);
            Child = _surface;
            MouseWheel += (_, e) =>
            {
                if (!Interactive)
                    return;
                ZoomBy(e.Delta > 0 ? 1.25 : 0.8);
                e.Handled = true;
            };
            MouseLeftButtonDown += (_, e) =>
            {
                if (!Interactive)
                    return;
                _dragFrom = e.GetPosition(this);
                CaptureMouse();
            };
            MouseMove += (_, e) =>
            {
                if (_dragFrom == null)
                    return;
                var at = e.GetPosition(this);
                _pan -= (at - _dragFrom.Value) / _lastScale;
                _dragFrom = at;
                Redraw();
            };
            MouseLeftButtonUp += (_, __) =>
            {
                _dragFrom = null;
                ReleaseMouseCapture();
            };
            SizeChanged += (_, __) =>
            {
                // CornerRadius only rounds the background; the map on top is cut to the same shape.
                _surface.Clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), CornerRadius.TopLeft, CornerRadius.TopLeft);
                Redraw();
            };
        }

        public void SetMarkers(IEnumerable<Marker> markers, bool keepView = false)
        {
            _markers = markers?.ToList() ?? new List<Marker>();
            if (!keepView)
            {
                _zoom = 1;
                _pan = new Vector();
            }
            Redraw();
        }

        // The sharpest map tiles have about 11 pixels per metre; twice that is as far as a zoom
        // still shows something useful.
        private const double MaxPixelsPerMetre = 24;

        public void ZoomBy(double factor)
        {
            if (factor > 1 && _lastPixelsPerMetre > 0)
                factor = Math.Min(factor, MaxPixelsPerMetre / _lastPixelsPerMetre);
            if (factor > 1 || factor < 1)
                _zoom = Math.Max(1, Math.Min(60, _zoom * factor));
            Redraw();
        }

        private double _lastPixelsPerMetre;

        /// <summary>Back to the view that shows all markers.</summary>
        public void Fit()
        {
            _zoom = 1;
            _pan = new Vector();
            Redraw();
        }

        private double _lastScale = 1;

        private void Redraw()
        {
            _dots.Children.Clear();
            _tiles.Children.Clear();
            double width = ActualWidth, height = ActualHeight;
            if (width <= 0 || height <= 0)
                return;

            if (_markers.Count == 0)
            {
                // Nothing placed: the whole map.
                ApplyView(0, 0, SurfaceWidth, SurfaceHeight, width, height);
                return;
            }

            var points = _markers.Select(m => MainWindow.WorldToMap(m.X, m.Y)).ToList();
            double minX = points.Min(p => p.X), maxX = points.Max(p => p.X);
            double minY = points.Min(p => p.Y), maxY = points.Max(p => p.Y);
            if (FollowLargest)
            {
                var focus = points[_markers.IndexOf(_markers.OrderByDescending(m => m.Size).First())];
                minX = maxX = focus.X;
                minY = maxY = focus.Y;
            }
            double span = Math.Max(MinSpan, Math.Max(maxX - minX, maxY - minY)) * 1.25 / _zoom;
            double cx = (minX + maxX) / 2 + _pan.X, cy = (minY + maxY) / 2 + _pan.Y;
            double scale = ApplyView(cx - span / 2, cy - span / 2, span, span, width, height);
            _lastScale = scale;
            double offsetX = (width - span * scale) / 2 - (cx - span / 2) * scale;
            double offsetY = (height - span * scale) / 2 - (cy - span / 2) * scale;
            DrawTiles(width, height, cx, cy, scale);

            // Bands: a line as thick as the width in metres (at least 2 px), half transparent.
            foreach (var band in _bands)
            {
                var a = MainWindow.WorldToMap(band.X1, band.Y1);
                var b = MainWindow.WorldToMap(band.X2, band.Y2);
                var oneMetre = MainWindow.WorldToMap(band.X1 + 1, band.Y1);
                double pixelsPerMetre = Math.Abs(oneMetre.X - a.X) * scale;
                var line = new Line
                {
                    X1 = a.X * scale + offsetX, Y1 = a.Y * scale + offsetY, X2 = b.X * scale + offsetX, Y2 = b.Y * scale + offsetY,
                    Stroke = band.Stroke, StrokeThickness = Math.Max(2, band.Width * pixelsPerMetre), Opacity = 0.55,
                    StrokeStartLineCap = band.Round ? PenLineCap.Round : PenLineCap.Flat,
                    StrokeEndLineCap = band.Round ? PenLineCap.Round : PenLineCap.Flat, IsHitTestVisible = false,
                };
                _dots.Children.Add(line);
            }

            for (int i = 0; i < points.Count; i++)
            {
                var marker = _markers[i];
                double x = points[i].X * scale + offsetX, y = points[i].Y * scale + offsetY;
                if (x < -10 || y < -10 || x > width + 10 || y > height + 10)
                    continue;
                var dot = new Ellipse { Width = marker.Size, Height = marker.Size, Fill = marker.Fill };
                FrameworkElement element = dot;
                if (marker.Tip != null)
                {
                    // A few pixels around the dot catch the mouse too.
                    double hit = Math.Max(marker.Size, 10);
                    element = new Border { Width = hit, Height = hit, Background = Brushes.Transparent, Child = dot, ToolTip = marker.Tip };
                    ToolTipService.SetInitialShowDelay(element, 0);
                }
                Canvas.SetLeft(element, x - element.Width / 2);
                Canvas.SetTop(element, y - element.Height / 2);
                _dots.Children.Add(element);
            }
        }

        // The Pleb Masters map over the built-in image where its tiles are loaded. The surface is
        // linear in the world (MainWindow.WorldToMap), so its centre and scale give the world view.
        private void DrawTiles(double width, double height, double surfaceX, double surfaceY, double scale)
        {
            Point origin = MainWindow.WorldToMap(0, 0), step = MainWindow.WorldToMap(1000, -1000);
            double kx = (step.X - origin.X) / 1000, ky = (step.Y - origin.Y) / 1000;
            if (kx <= 0 || ky <= 0)
                return;
            _lastPixelsPerMetre = scale * kx;
            double worldX = (surfaceX - origin.X) / kx, worldY = -(surfaceY - origin.Y) / ky;
            SatelliteTiles.Draw(_tiles, width, height, worldX, worldY, scale * kx, 0);
        }

        // Scales and moves the map so the given part of the surface fills the view, centred;
        // returns the scale. The dots are placed in view coordinates, so they keep their size.
        private double ApplyView(double left, double top, double spanX, double spanY, double width, double height)
        {
            double scale = Math.Min(width / spanX, height / spanY);
            double offsetX = (width - spanX * scale) / 2 - left * scale;
            double offsetY = (height - spanY * scale) / 2 - top * scale;
            var transform = new TransformGroup();
            transform.Children.Add(new ScaleTransform(scale, scale));
            transform.Children.Add(new TranslateTransform(offsetX, offsetY));
            _image.RenderTransform = transform;
            return scale;
        }
    }
}
