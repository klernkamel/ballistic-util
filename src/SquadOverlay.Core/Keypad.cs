using System.Text.RegularExpressions;

namespace SquadOverlay.Core;

public readonly record struct KeypadRef(char Column, int Row, int? Keypad, int? Subkeypad);

public sealed class MapGrid
{
    public double OriginX { get; init; }
    public double NorthY { get; init; }
    public double SquareMeters { get; init; } = 300;
    public int RowStart { get; init; } = 1;
}

public static class KeypadParser
{
    private static readonly Regex Pattern = new(
        @"[A-Za-z]\s*\d{1,2}(?:\s*[-–—]\s*[1-9]|[ \t]+[1-9]){0,2}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static bool TryParse(string? text, out KeypadRef reference)
    {
        reference = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var match = Pattern.Match(text);
        if (!match.Success)
            return false;

        string raw = match.Value.ToUpperInvariant();
        int letterAt = -1;
        for (int i = 0; i < raw.Length; i++)
        {
            if (raw[i] is >= 'A' and <= 'Z')
            {
                letterAt = i;
                break;
            }
        }

        if (letterAt < 0)
            return false;

        var parts = Regex.Split(raw[(letterAt + 1)..].Trim(), @"[\s\-–—]+")
            .Where(part => part.Length > 0)
            .ToArray();
        if (parts.Length == 0 || !int.TryParse(parts[0], out int row) || row <= 0)
            return false;

        int? keypad = null;
        int? sub = null;
        if (parts.Length >= 2 && !TryPadDigit(parts[1], out keypad))
            return false;
        if (parts.Length >= 3 && !TryPadDigit(parts[2], out sub))
            return false;

        reference = new KeypadRef(raw[letterAt], row, keypad, sub);
        return true;
    }

    private static bool TryPadDigit(string text, out int? digit)
    {
        digit = null;
        if (text.Length != 1 || text[0] is < '1' or > '9')
            return false;
        digit = text[0] - '0';
        return true;
    }
}

public static class KeypadGrid
{
    public static WorldPoint ToWorld(KeypadRef reference, MapGrid grid)
    {
        double square = grid.SquareMeters <= 0 ? 300 : grid.SquareMeters;
        int column = char.ToUpperInvariant(reference.Column) - 'A';
        int row = reference.Row - grid.RowStart;
        double west = grid.OriginX + column * square;
        double north = grid.NorthY - row * square;

        if (reference.Keypad is not int keypad)
            return new WorldPoint(west + square / 2, north - square / 2);

        var (keypadColumn, keypadRow) = PhoneCell(keypad);
        double keypadSize = square / 3.0;
        double x = west + keypadColumn * keypadSize;
        double y = north - keypadRow * keypadSize;
        if (reference.Subkeypad is not int sub)
            return new WorldPoint(x + keypadSize / 2, y - keypadSize / 2);

        var (subColumn, subRow) = PhoneCell(sub);
        double cell = keypadSize / 3.0;
        return new WorldPoint(x + (subColumn + 0.5) * cell, y - (subRow + 0.5) * cell);
    }

    // Телефонная раскладка Squad: 1 — северо-запад клетки, 9 — юго-восток. Север сверху.
    private static (int Column, int Row) PhoneCell(int number)
    {
        int index = number - 1;
        return (index % 3, index / 3);
    }
}

public static class RangeReader
{
    private static readonly Regex Meters = new(@"\d{2,4}", RegexOptions.Compiled);

    public static bool TryParseMeters(string? text, out double meters)
    {
        meters = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;
        var match = Meters.Match(text);
        return match.Success && double.TryParse(match.Value, out meters) && meters > 0;
    }
}
