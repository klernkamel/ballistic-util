using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using SquadOverlay.Core;

namespace SquadOverlay.App;

internal sealed class MapClickEventArgs : EventArgs
{
    public required WorldPoint Point { get; init; }
    public bool Shift { get; init; }
    public bool Right { get; init; }
}

internal sealed class MapBoard : Canvas
{
    private HeightGrid? _grid;
    private MapGrid _keypad = new();
    private ImageSource? _image;
    private Rect _fit;

    public WorldPoint? Shooter { get; set; }
    public WorldPoint? Target { get; set; }
    public event EventHandler<MapClickEventArgs>? MapClicked;

    public MapBoard()
    {
        Background = new SolidColorBrush(Color.FromRgb(18, 20, 24));
        ClipToBounds = true;
        MouseLeftButtonDown += OnMouse;
        MouseRightButtonDown += OnMouse;
        SizeChanged += (_, _) => Redraw();
    }

    public void SetMap(HeightGrid? grid, MapGrid keypad, ImageSource? image)
    {
        _grid = grid;
        _keypad = keypad;
        _image = image;
        Redraw();
    }

    public void Redraw()
    {
        Children.Clear();
        if (_grid == null || ActualWidth < 8 || ActualHeight < 8)
            return;

        double scale = Math.Min(ActualWidth / _grid.WidthMeters, ActualHeight / _grid.HeightMeters);
        double width = _grid.WidthMeters * scale;
        double height = _grid.HeightMeters * scale;
        _fit = new Rect((ActualWidth - width) / 2, (ActualHeight - height) / 2, width, height);

        if (_image != null)
        {
            var picture = new Image
            {
                Source = _image,
                Width = _fit.Width,
                Height = _fit.Height,
                Stretch = Stretch.Fill,
                IsHitTestVisible = false
            };
            SetLeft(picture, _fit.X);
            SetTop(picture, _fit.Y);
            Children.Add(picture);
        }

        DrawGrid();
        DrawMarker(Shooter, Color.FromRgb(61, 220, 151), "С");
        DrawMarker(Target, Color.FromRgb(255, 90, 90), "Ц");
    }

    private void DrawGrid()
    {
        if (_grid == null)
            return;

        var faint = new SolidColorBrush(Color.FromArgb(70, 232, 230, 227));
        var strong = new SolidColorBrush(Color.FromArgb(140, 226, 168, 75));
        faint.Freeze();
        strong.Freeze();
        double north = _grid.OriginY + _grid.HeightMeters;
        double west = _grid.OriginX;
        double east = _grid.OriginX + _grid.WidthMeters;
        double south = _grid.OriginY;

        for (double x = Snap(west, 100); x <= east; x += 100)
            Line(x, south, x, north, Math.Abs(x % 300) < 0.1 ? strong : faint);
        for (double y = Snap(south, 100); y <= north; y += 100)
            Line(west, y, east, y, Math.Abs(y % 300) < 0.1 ? strong : faint);

        double square = _keypad.SquareMeters <= 0 ? 300 : _keypad.SquareMeters;
        for (double x = _keypad.OriginX; x < east; x += square)
        {
            int column = (int)Math.Round((x - _keypad.OriginX) / square);
            if (column < 0 || column > 25)
                continue;
            for (double yNorth = _keypad.NorthY; yNorth > south; yNorth -= square)
            {
                int row = _keypad.RowStart + (int)Math.Round((_keypad.NorthY - yNorth) / square);
                double centerX = x + square / 2;
                double centerY = yNorth - square / 2;
                if (centerX < west || centerX > east || centerY < south || centerY > north)
                    continue;
                if (!TryWorldToScreen(centerX, centerY, out var point))
                    continue;
                var label = new TextBlock
                {
                    Text = $"{(char)('A' + column)}{row}",
                    Foreground = new SolidColorBrush(Color.FromArgb(120, 232, 230, 227)),
                    FontSize = 11,
                    IsHitTestVisible = false
                };
                SetLeft(label, point.X - 10);
                SetTop(label, point.Y - 8);
                Children.Add(label);
            }
        }
    }

    private static double Snap(double value, double step)
    {
        double snapped = Math.Ceiling(value / step) * step;
        return snapped < value ? snapped + step : snapped;
    }

    private void Line(double x1, double y1, double x2, double y2, Brush brush)
    {
        if (!TryWorldToScreen(x1, y1, out var a) || !TryWorldToScreen(x2, y2, out var b))
            return;
        Children.Add(new Line
        {
            X1 = a.X,
            Y1 = a.Y,
            X2 = b.X,
            Y2 = b.Y,
            Stroke = brush,
            StrokeThickness = 1,
            IsHitTestVisible = false
        });
    }

    private void DrawMarker(WorldPoint? point, Color color, string caption)
    {
        if (point is not WorldPoint world || !TryWorldToScreen(world.X, world.Y, out var screen))
            return;
        var dot = new Ellipse
        {
            Width = 14,
            Height = 14,
            Fill = new SolidColorBrush(color),
            IsHitTestVisible = false
        };
        SetLeft(dot, screen.X - 7);
        SetTop(dot, screen.Y - 7);
        Children.Add(dot);
        var text = new TextBlock
        {
            Text = caption,
            Foreground = Brushes.Black,
            FontSize = 9,
            FontWeight = FontWeights.Bold,
            IsHitTestVisible = false
        };
        SetLeft(text, screen.X - 4);
        SetTop(text, screen.Y - 6);
        Children.Add(text);
    }

    private bool TryWorldToScreen(double x, double y, out Point point)
    {
        point = default;
        if (_grid == null || _fit.Width <= 0)
            return false;
        double u = (x - _grid.OriginX) / _grid.WidthMeters;
        double v = 1 - (y - _grid.OriginY) / _grid.HeightMeters;
        point = new Point(_fit.X + u * _fit.Width, _fit.Y + v * _fit.Height);
        return true;
    }

    private bool TryScreenToWorld(Point screen, out WorldPoint point)
    {
        point = default;
        if (_grid == null || _fit.Width <= 0 || !_fit.Contains(screen))
            return false;
        double u = (screen.X - _fit.X) / _fit.Width;
        double v = (screen.Y - _fit.Y) / _fit.Height;
        point = new WorldPoint(
            _grid.OriginX + u * _grid.WidthMeters,
            _grid.OriginY + (1 - v) * _grid.HeightMeters);
        return true;
    }

    private void OnMouse(object sender, MouseButtonEventArgs e)
    {
        if (!TryScreenToWorld(e.GetPosition(this), out var world))
            return;
        MapClicked?.Invoke(this, new MapClickEventArgs
        {
            Point = world,
            Shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift),
            Right = e.ChangedButton == MouseButton.Right
        });
        e.Handled = true;
    }
}
