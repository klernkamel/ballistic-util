using System.Text.Json;

namespace SquadOverlay.App;

internal sealed class ScreenRect
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public bool IsUsable => Width >= 4 && Height >= 4;

    public override string ToString() => IsUsable ? $"{X},{Y} {Width}×{Height}" : "не задана";
}

internal sealed class OverlaySettings
{
    public string MapId { get; set; } = "demo";
    public string WeaponId { get; set; } = "standard-mortar";
    public double LeadSpeedKph { get; set; } = 30;
    public string ToggleHotkey { get; set; } = "F9";
    public string CollapseHotkey { get; set; } = "F10";
    public string OcrHotkey { get; set; } = "F8";
    public ScreenRect Cursor { get; set; } = new();
    public ScreenRect Title { get; set; } = new();
    public ScreenRect Rangefinder { get; set; } = new();

    public static OverlaySettings Load()
    {
        try
        {
            if (File.Exists(Path))
            {
                return JsonSerializer.Deserialize<OverlaySettings>(File.ReadAllText(Path)) ?? new OverlaySettings();
            }
        }
        catch (JsonException)
        {
        }
        catch (IOException)
        {
        }

        return new OverlaySettings();
    }

    public void Save()
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        File.WriteAllText(Path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static string Path => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SquadOverlay",
        "settings.json");
}
