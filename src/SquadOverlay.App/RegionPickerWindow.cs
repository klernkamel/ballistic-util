using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace SquadOverlay.App;

internal sealed class RegionPickerWindow : Window
{
    private readonly Canvas _canvas = new();
    private readonly Rectangle _band = new()
    {
        Stroke = new SolidColorBrush(Color.FromRgb(226, 168, 75)),
        StrokeThickness = 2,
        Fill = new SolidColorBrush(Color.FromArgb(40, 226, 168, 75)),
        Visibility = Visibility.Collapsed
    };
    private Point _start;
    private bool _dragging;
    public ScreenRect? Selected { get; private set; }

    public RegionPickerWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = new SolidColorBrush(Color.FromArgb(48, 0, 0, 0));
        Topmost = true;
        ShowInTaskbar = false;
        Cursor = Cursors.Cross;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
        _canvas.Children.Add(_band);
        _canvas.Children.Add(new TextBlock
        {
            Text = "Протяни рамку. Esc — отмена.",
            Foreground = Brushes.White,
            FontSize = 18,
            Margin = new Thickness(24)
        });
        Content = _canvas;
        Focusable = true;
        Loaded += (_, _) => Focus();
        MouseLeftButtonDown += (_, e) =>
        {
            _start = e.GetPosition(this);
            _dragging = true;
            CaptureMouse();
        };
        MouseMove += (_, e) =>
        {
            if (!_dragging)
                return;
            var end = e.GetPosition(this);
            double x = Math.Min(_start.X, end.X);
            double y = Math.Min(_start.Y, end.Y);
            _band.Visibility = Visibility.Visible;
            _band.Width = Math.Abs(end.X - _start.X);
            _band.Height = Math.Abs(end.Y - _start.Y);
            Canvas.SetLeft(_band, x);
            Canvas.SetTop(_band, y);
        };
        MouseLeftButtonUp += (_, e) => Finish(e.GetPosition(this));
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = false;
                Close();
            }
        };
    }

    private void Finish(Point end)
    {
        if (!_dragging)
            return;
        _dragging = false;
        ReleaseMouseCapture();
        var source = PresentationSource.FromVisual(this);
        double scaleX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1;
        double scaleY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1;
        double left = Left + Math.Min(_start.X, end.X);
        double top = Top + Math.Min(_start.Y, end.Y);
        double width = Math.Abs(end.X - _start.X);
        double height = Math.Abs(end.Y - _start.Y);
        var rect = new ScreenRect
        {
            X = (int)Math.Round(left * scaleX),
            Y = (int)Math.Round(top * scaleY),
            Width = (int)Math.Round(width * scaleX),
            Height = (int)Math.Round(height * scaleY)
        };
        if (!rect.IsUsable)
        {
            DialogResult = false;
            Close();
            return;
        }

        Selected = rect;
        DialogResult = true;
        Close();
    }
}
