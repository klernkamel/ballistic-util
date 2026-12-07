using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Path = System.IO.Path;
using SquadOverlay.Core;

namespace SquadOverlay.App;

public partial class MainWindow : Window
{
    private readonly string _dataDirectory = Path.Combine(AppContext.BaseDirectory, "data");
    private readonly string _assetsDirectory = Path.Combine(AppContext.BaseDirectory, "assets");
    private readonly OverlaySettings _settings = OverlaySettings.Load();
    private readonly MapBoard _board = new();
    private readonly SightBoard _sight = new();
    private readonly List<MapDefinition> _maps = new();
    private readonly List<WeaponDefinition> _weapons = new();
    private OcrEngine? _ocr;
    private HeightGrid? _heights;
    private WorldPoint? _shooter;
    private WorldPoint? _target;
    private double? _rangefinder;
    private bool _preferRangefinder;
    private bool _suspend;
    private bool _collapsed;
    private IntPtr _hwnd;
    private double _expandedWidth = 1080;
    private double _expandedHeight = 720;

    public MainWindow()
    {
        InitializeComponent();
        MapHost.Children.Add(_board);
        SightHost.Children.Add(_sight);
        _board.MapClicked += OnMapClicked;
        SpeedSlider.Value = _settings.LeadSpeedKph;
        ToggleKeyBox.Text = _settings.ToggleHotkey;
        CollapseKeyBox.Text = _settings.CollapseHotkey;
        OcrKeyBox.Text = _settings.OcrHotkey;
        LoadContent();
        _ocr = new OcrEngine(Path.Combine(_assetsDirectory, "ocr"));
        if (_ocr.Fault != null)
            StatusText.Text = _ocr.Fault;
        RefreshRegionLabels();
        Closed += (_, _) =>
        {
            if (_hwnd != IntPtr.Zero)
                OverlayNative.UnregisterAll(_hwnd);
            _ocr?.Dispose();
            _settings.Save();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var source = (HwndSource)PresentationSource.FromVisual(this)!;
        _hwnd = source.Handle;
        source.AddHook(WndProc);
        OverlayNative.ExcludeFromCapture(_hwnd);
        RegisterHotkeys();
    }

    private void LoadContent()
    {
        _maps.AddRange(ContentCatalog.LoadMaps(Path.Combine(_dataDirectory, "maps.json"), Path.Combine(_assetsDirectory, "heightgrids")));
        _weapons.AddRange(ContentCatalog.LoadWeapons(Path.Combine(_dataDirectory, "weapons")));
        _suspend = true;
        MapCombo.ItemsSource = _maps;
        WeaponCombo.ItemsSource = _weapons;
        MapCombo.SelectedItem = _maps.FirstOrDefault(map => map.Id == _settings.MapId) ?? _maps.FirstOrDefault();
        WeaponCombo.SelectedItem = _weapons.FirstOrDefault(weapon => weapon.Id == _settings.WeaponId) ?? _weapons.FirstOrDefault();
        _suspend = false;
        ApplySelectedMap();
        Recompute();
    }

    private void ApplySelectedMap()
    {
        if (MapCombo.SelectedItem is not MapDefinition map)
            return;

        _settings.MapId = map.Id;
        _heights = null;
        if (!string.IsNullOrWhiteSpace(map.HeightGrid))
        {
            string path = Path.Combine(_assetsDirectory, "heightgrids", map.HeightGrid);
            if (File.Exists(path))
            {
                try
                {
                    _heights = HeightGrid.Load(path);
                }
                catch (InvalidDataException ex)
                {
                    StatusText.Text = ex.Message;
                }
            }
        }

        _board.SetMap(_heights, map.ToGrid(), LoadImage(map));
        _board.Redraw();
    }

    private BitmapImage? LoadImage(MapDefinition map)
    {
        foreach (var candidate in ImageCandidates(map))
        {
            if (!File.Exists(candidate))
                continue;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource = new Uri(candidate);
            image.EndInit();
            image.Freeze();
            return image;
        }

        return null;
    }

    private IEnumerable<string> ImageCandidates(MapDefinition map)
    {
        if (!string.IsNullOrWhiteSpace(map.Image))
            yield return Path.Combine(_assetsDirectory, "maps", map.Image);
        foreach (var extension in new[] { ".jpg", ".jpeg", ".png" })
            yield return Path.Combine(_assetsDirectory, "maps", map.Id + extension);
    }

    private void OnMapClicked(object? sender, MapClickEventArgs e)
    {
        if (e.Right)
            _target = e.Point;
        else if (e.Shift || _shooter == null)
            _shooter = e.Point;
        else
            _target = e.Point;

        _preferRangefinder = false;
        _board.Shooter = _shooter;
        _board.Target = _target;
        _board.Redraw();
        Recompute();
    }

    private void Recompute()
    {
        SpeedLabel.Text = $"{SpeedSlider.Value:0} км/ч";
        if (WeaponCombo.SelectedItem is not WeaponDefinition weapon)
        {
            ClearCard("Нет ствола в data/weapons.");
            return;
        }

        _settings.WeaponId = weapon.Id;
        _settings.LeadSpeedKph = SpeedSlider.Value;
        var solution = ShotSolution.Build(new SolutionRequest
        {
            Weapon = weapon,
            Shooter = _shooter,
            Target = _target,
            Heights = _heights,
            RangefinderMeters = _rangefinder,
            PreferRangefinder = _preferRangefinder,
            LeadSpeedKph = SpeedSlider.Value
        });
        Show(solution, weapon);
    }

    private void Show(ShotSolution solution, WeaponDefinition weapon)
    {
        DistanceText.Text = solution.DistanceMeters is double distance
            ? $"Дистанция {distance.ToString("0", CultureInfo.InvariantCulture)} м"
            : "Дистанция —";
        BearingText.Text = solution.BearingDegrees is double bearing
            ? $"Азимут {bearing.ToString("0.0", CultureInfo.InvariantCulture)}°"
            : "Азимут —";
        HeightText.Text = solution.HeightDelta is double delta && solution.ShooterHeight is double shooter && solution.TargetHeight is double target
            ? $"Высота: стрелок {shooter.ToString("0", CultureInfo.InvariantCulture)} м, цель {target.ToString("0", CultureInfo.InvariantCulture)} м, перепад {delta.ToString("+0;-0;0", CultureInfo.InvariantCulture)} м"
            : "Высота —";
        ElevationText.Text = solution.Elevation is double elevation
            ? $"Угол {elevation.ToString(solution.ElevationUnit == "degrees" ? "0.0" : "0", CultureInfo.InvariantCulture)} {(solution.ElevationUnit == "degrees" ? "°" : "тыс.")}"
            : "Угол —";
        SightText.Text = string.IsNullOrWhiteSpace(solution.SightText) ? "Риска —" : solution.SightText;
        LeadText.Text = string.IsNullOrWhiteSpace(solution.LeadText) ? "Упреждение —" : solution.LeadText;
        FlightText.Text = solution.FlightSeconds is double flight
            ? $"Полёт {flight.ToString("0.0", CultureInfo.InvariantCulture)} с"
            : "Полёт —";
        WarningText.Text = solution.Warning;
        NotesText.Text = weapon.Notes;
        _sight.Show(weapon, solution.DistanceMeters, _assetsDirectory);
    }

    private void ClearCard(string warning)
    {
        DistanceText.Text = "Дистанция —";
        BearingText.Text = "Азимут —";
        HeightText.Text = "Высота —";
        ElevationText.Text = "Угол —";
        SightText.Text = "Риска —";
        LeadText.Text = "Упреждение —";
        FlightText.Text = "Полёт —";
        WarningText.Text = warning;
        NotesText.Text = "";
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == OverlayNative.WmHotkey)
        {
            OnHotkey(wParam.ToInt32());
            handled = true;
        }

        return IntPtr.Zero;
    }

    private void OnHotkey(int id)
    {
        switch (id)
        {
            case OverlayNative.HotkeyToggle:
                if (IsVisible)
                    Hide();
                else
                {
                    Show();
                    Topmost = true;
                    OverlayNative.ExcludeFromCapture(_hwnd);
                }
                break;
            case OverlayNative.HotkeyCollapse:
                if (!IsVisible)
                    Show();
                _collapsed = !_collapsed;
                ApplyChrome();
                break;
            case OverlayNative.HotkeyOcrTarget:
                ReadKeypad(shooter: false);
                break;
            case OverlayNative.HotkeyOcrShooter:
                ReadKeypad(shooter: true);
                break;
            case OverlayNative.HotkeyOcrRange:
                ReadRangefinder();
                break;
        }
    }

    private void ReadKeypad(bool shooter)
    {
        SwitchMapFromTitle();
        if (_ocr == null || !_settings.Cursor.IsUsable)
        {
            StatusText.Text = "Обведи область координаты на карте.";
            return;
        }

        if (!_ocr.TryRead(_settings.Cursor, out string text, out string error))
        {
            StatusText.Text = error;
            OcrRawText.Text = text;
            return;
        }

        OcrRawText.Text = text;
        if (!KeypadParser.TryParse(text, out var keypad))
        {
            StatusText.Text = "Координата не разобрана.";
            return;
        }

        if (MapCombo.SelectedItem is not MapDefinition map)
            return;

        var point = KeypadGrid.ToWorld(keypad, map.ToGrid());
        if (shooter)
            _shooter = point;
        else
            _target = point;
        _preferRangefinder = false;
        _board.Shooter = _shooter;
        _board.Target = _target;
        _board.Redraw();
        Recompute();
        StatusText.Text = shooter ? "Стрелок с экрана." : "Цель с экрана.";
    }

    private void ReadRangefinder()
    {
        if (_ocr == null || !_settings.Rangefinder.IsUsable)
        {
            StatusText.Text = "Обведи область дальномера.";
            return;
        }

        if (!_ocr.TryRead(_settings.Rangefinder, out string text, out string error))
        {
            StatusText.Text = error;
            OcrRawText.Text = text;
            return;
        }

        OcrRawText.Text = text;
        if (!RangeReader.TryParseMeters(text, out double meters))
        {
            StatusText.Text = "Число дальности не разобрано.";
            return;
        }

        _rangefinder = meters;
        _preferRangefinder = true;
        Recompute();
        StatusText.Text = $"Дальномер {meters:0} м.";
    }

    private void SwitchMapFromTitle()
    {
        if (_ocr == null || !_settings.Title.IsUsable)
            return;
        if (!_ocr.TryRead(_settings.Title, out string text, out _))
            return;
        var match = ContentCatalog.MatchTitle(_maps, text);
        if (match == null || MapCombo.SelectedItem == match)
            return;
        _suspend = true;
        MapCombo.SelectedItem = match;
        _suspend = false;
        ApplySelectedMap();
    }

    private void RegisterHotkeys()
    {
        if (_hwnd == IntPtr.Zero)
            return;

        OverlayNative.UnregisterAll(_hwnd);
        var failures = new List<string>();
        RegisterOne(_settings.ToggleHotkey, OverlayNative.HotkeyToggle, failures);
        RegisterOne(_settings.CollapseHotkey, OverlayNative.HotkeyCollapse, failures);
        if (!HotkeyParser.TryParse(_settings.OcrHotkey, out var ocr))
            failures.Add(_settings.OcrHotkey);
        else
        {
            if (!OverlayNative.Register(_hwnd, OverlayNative.HotkeyOcrTarget, ocr.Modifiers, ocr.VirtualKey))
                failures.Add(_settings.OcrHotkey);
            if (!OverlayNative.Register(_hwnd, OverlayNative.HotkeyOcrShooter, ocr.Modifiers | HotkeyParser.ModShift, ocr.VirtualKey))
                failures.Add("Shift+" + _settings.OcrHotkey);
            if (!OverlayNative.Register(_hwnd, OverlayNative.HotkeyOcrRange, ocr.Modifiers | HotkeyParser.ModControl, ocr.VirtualKey))
                failures.Add("Ctrl+" + _settings.OcrHotkey);
        }

        StatusText.Text = failures.Count == 0
            ? "Окно поверх игры. В Squad нужен borderless."
            : "Не встали клавиши: " + string.Join(", ", failures);
        HotkeyHint.Text = $"{_settings.ToggleHotkey} показать, {_settings.CollapseHotkey} свернуть сквозь клики, {_settings.OcrHotkey} цель с карты, Shift+{_settings.OcrHotkey} стрелок, Ctrl+{_settings.OcrHotkey} дальномер.";
    }

    private void RegisterOne(string text, int id, List<string> failures)
    {
        if (!HotkeyParser.TryParse(text, out var chord) || !OverlayNative.Register(_hwnd, id, chord.Modifiers, chord.VirtualKey))
            failures.Add(text);
    }

    private void ApplyChrome()
    {
        if (_collapsed)
        {
            _expandedWidth = Width;
            _expandedHeight = Height;
            MapColumn.Width = new GridLength(0);
            Width = 400;
            Height = 520;
            TitleText.Text = $"{_settings.CollapseHotkey} — развернуть, клики идут в игру";
            CollapseButton.Content = "Развернуть";
            if (_hwnd != IntPtr.Zero)
                OverlayNative.SetClickThrough(_hwnd, true);
        }
        else
        {
            MapColumn.Width = new GridLength(1, GridUnitType.Star);
            Width = _expandedWidth;
            Height = _expandedHeight;
            TitleText.Text = "Squad Overlay";
            CollapseButton.Content = "Свернуть";
            if (_hwnd != IntPtr.Zero)
            {
                OverlayNative.SetClickThrough(_hwnd, false);
                OverlayNative.ExcludeFromCapture(_hwnd);
            }
        }

        Topmost = true;
    }

    private void RefreshRegionLabels()
    {
        CursorRectText.Text = "Координата: " + _settings.Cursor;
        TitleRectText.Text = "Название: " + _settings.Title;
        RangeRectText.Text = "Дальномер: " + _settings.Rangefinder;
    }

    private void Pick(Action<ScreenRect> assign)
    {
        var picker = new RegionPickerWindow();
        if (picker.ShowDialog() == true && picker.Selected != null)
        {
            assign(picker.Selected);
            _settings.Save();
            RefreshRegionLabels();
        }
    }

    private void DragHeader(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed && !_collapsed)
            DragMove();
    }

    private void CollapseClick(object sender, RoutedEventArgs e)
    {
        _collapsed = !_collapsed;
        ApplyChrome();
    }

    private void CloseClick(object sender, RoutedEventArgs e) => Close();

    private void ResetClick(object sender, RoutedEventArgs e)
    {
        _shooter = null;
        _target = null;
        _preferRangefinder = false;
        _board.Shooter = null;
        _board.Target = null;
        _board.Redraw();
        Recompute();
    }

    private void RecalculateClick(object sender, RoutedEventArgs e) => Recompute();

    private void SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_suspend)
            return;
        if (sender == MapCombo)
            ApplySelectedMap();
        Recompute();
        _settings.Save();
    }

    private void SpeedChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded || _suspend)
            return;
        Recompute();
    }

    private void PickCursor(object sender, RoutedEventArgs e) => Pick(rect => _settings.Cursor = rect);

    private void PickTitle(object sender, RoutedEventArgs e) => Pick(rect => _settings.Title = rect);

    private void PickRange(object sender, RoutedEventArgs e) => Pick(rect => _settings.Rangefinder = rect);

    private void TestOcr(object sender, RoutedEventArgs e)
    {
        if (_ocr == null)
            return;
        var lines = new List<string>();
        Probe(_settings.Title, "название", lines);
        Probe(_settings.Cursor, "координата", lines);
        Probe(_settings.Rangefinder, "дальномер", lines);
        OcrRawText.Text = string.Join("\n", lines);
    }

    private void Probe(ScreenRect rect, string name, List<string> lines)
    {
        if (_ocr == null || !rect.IsUsable)
        {
            lines.Add(name + ": область не задана");
            return;
        }

        if (_ocr.TryRead(rect, out string text, out string error))
            lines.Add($"{name}: {text}");
        else
            lines.Add($"{name}: {error}");
    }

    private void UseMap(object sender, RoutedEventArgs e)
    {
        _preferRangefinder = false;
        Recompute();
    }

    private void ApplyKeys(object sender, RoutedEventArgs e)
    {
        _settings.ToggleHotkey = ToggleKeyBox.Text.Trim();
        _settings.CollapseHotkey = CollapseKeyBox.Text.Trim();
        _settings.OcrHotkey = OcrKeyBox.Text.Trim();
        _settings.Save();
        RegisterHotkeys();
    }
}
