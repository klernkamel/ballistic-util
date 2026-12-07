using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.IO.Path;
using SquadOverlay.Core;

namespace SquadOverlay.App;

internal sealed class SightBoard : Canvas
{
    public SightBoard()
    {
        Width = 168;
        Height = 240;
        Background = new SolidColorBrush(Color.FromRgb(18, 20, 24));
        ClipToBounds = true;
    }

    public void Show(WeaponDefinition? weapon, double? distance, string? assetsDirectory)
    {
        Children.Clear();
        if (weapon == null)
            return;

        string? imagePath = FindImage(weapon, assetsDirectory);
        if (imagePath != null)
        {
            var bitmap = new System.Windows.Media.Imaging.BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(imagePath);
            bitmap.EndInit();
            bitmap.Freeze();
            Children.Add(new Image
            {
                Source = bitmap,
                Width = Width,
                Height = Height,
                Stretch = Stretch.Uniform
            });
        }

        if (weapon.Marks.Count == 0)
        {
            if (imagePath == null)
            {
                Children.Add(new TextBlock
                {
                    Text = "Шкала угла,\nне риски прицела",
                    Foreground = Brushes.White,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Width = Width - 16,
                    Margin = new Thickness(8, 16, 8, 0)
                });
            }

            return;
        }

        var ordered = weapon.Marks.OrderBy(mark => mark.Range).ToList();
        double min = ordered[0].Range;
        double max = Math.Max(ordered[^1].Range, min + 1);
        double MarkY(double range)
        {
            double t = Math.Clamp((range - min) / (max - min), 0, 1);
            return 18 + t * (Height - 36);
        }

        if (imagePath == null)
        {
            Children.Add(new Line
            {
                X1 = 36,
                Y1 = 12,
                X2 = 36,
                Y2 = Height - 12,
                Stroke = Brushes.White,
                StrokeThickness = 2
            });
            foreach (var mark in ordered)
            {
                double y = MarkY(mark.Range);
                Children.Add(new Line
                {
                    X1 = 24,
                    Y1 = y,
                    X2 = 48,
                    Y2 = y,
                    Stroke = new SolidColorBrush(Color.FromRgb(226, 168, 75)),
                    StrokeThickness = 2
                });
                Children.Add(new TextBlock
                {
                    Text = mark.Label,
                    Foreground = Brushes.White,
                    FontSize = 12
                });
                var caption = (TextBlock)Children[^1];
                SetLeft(caption, 56);
                SetTop(caption, y - 8);
            }
        }

        if (imagePath == null && distance is double meters)
        {
            double y = MarkY(meters);
            var dot = new Ellipse
            {
                Width = 10,
                Height = 10,
                Fill = new SolidColorBrush(Color.FromRgb(255, 90, 90))
            };
            SetLeft(dot, 31);
            SetTop(dot, y - 5);
            Children.Add(dot);
        }
    }

    private static string? FindImage(WeaponDefinition weapon, string? assetsDirectory)
    {
        if (string.IsNullOrWhiteSpace(assetsDirectory))
            return null;
        foreach (var extension in new[] { ".png", ".jpg", ".jpeg" })
        {
            string path = Path.Combine(assetsDirectory, "sights", weapon.Id + extension);
            if (File.Exists(path))
                return path;
        }

        return null;
    }
}
