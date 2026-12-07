using System.Text.Json;

namespace SquadOverlay.Core;

public static class ContentCatalog
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static IReadOnlyList<WeaponDefinition> LoadWeapons(string directory)
    {
        if (!Directory.Exists(directory))
            return Array.Empty<WeaponDefinition>();

        var weapons = new List<WeaponDefinition>();
        foreach (var file in Directory.GetFiles(directory, "*.json").OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            var weapon = JsonSerializer.Deserialize<WeaponDefinition>(File.ReadAllText(file), JsonOptions);
            if (weapon != null && !string.IsNullOrWhiteSpace(weapon.Id))
                weapons.Add(weapon);
        }

        return weapons;
    }

    public static IReadOnlyList<MapDefinition> LoadMaps(string? mapsJsonPath, string heightDirectory)
    {
        var maps = new List<MapDefinition>();
        if (!string.IsNullOrWhiteSpace(mapsJsonPath) && File.Exists(mapsJsonPath))
        {
            var loaded = JsonSerializer.Deserialize<List<MapDefinition>>(File.ReadAllText(mapsJsonPath), JsonOptions);
            if (loaded != null)
                maps.AddRange(loaded.Where(map => !string.IsNullOrWhiteSpace(map.Id)));
        }

        if (!Directory.Exists(heightDirectory))
            return maps;

        foreach (var file in Directory.GetFiles(heightDirectory, "*.json").OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            string fileName = Path.GetFileName(file);
            if (maps.Any(map => string.Equals(map.HeightGrid, fileName, StringComparison.OrdinalIgnoreCase)))
                continue;

            try
            {
                var grid = HeightGrid.Load(file);
                string id = string.IsNullOrWhiteSpace(grid.Map)
                    ? Path.GetFileNameWithoutExtension(file)
                    : grid.Map.ToLowerInvariant();
                if (maps.Any(map => string.Equals(map.Id, id, StringComparison.OrdinalIgnoreCase)))
                    continue;

                maps.Add(new MapDefinition
                {
                    Id = id,
                    Name = string.IsNullOrWhiteSpace(grid.Map) ? id : grid.Map,
                    HeightGrid = fileName,
                    GridOriginX = grid.OriginX,
                    GridNorthY = grid.OriginY + grid.HeightMeters,
                    SquareMeters = 300
                });
            }
            catch (InvalidDataException)
            {
            }
        }

        return maps;
    }

    public static MapDefinition? MatchTitle(IEnumerable<MapDefinition> maps, string? ocrText)
    {
        string letters = Letters(ocrText);
        if (letters.Length < 4)
            return null;

        foreach (var map in maps)
        {
            foreach (var alias in EnumerateNames(map))
            {
                string key = Letters(alias);
                if (key.Length >= 4 && letters.Contains(key, StringComparison.Ordinal))
                    return map;
            }
        }

        return null;
    }

    private static IEnumerable<string> EnumerateNames(MapDefinition map)
    {
        yield return map.Id;
        yield return map.Name;
        foreach (var alias in map.Aliases)
            yield return alias;
    }

    private static string Letters(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "";
        return new string(text.Where(char.IsLetter).Select(char.ToLowerInvariant).ToArray());
    }
}
