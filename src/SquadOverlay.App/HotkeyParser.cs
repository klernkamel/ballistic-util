using System.Windows.Input;

namespace SquadOverlay.App;

internal readonly record struct HotkeyChord(uint Modifiers, uint VirtualKey);

internal static class HotkeyParser
{
    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    public const uint ModNoRepeat = 0x4000;

    public static bool TryParse(string? text, out HotkeyChord chord)
    {
        chord = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        uint modifiers = ModNoRepeat;
        uint virtualKey = 0;
        foreach (var part in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || part.Equals("Control", StringComparison.OrdinalIgnoreCase))
                modifiers |= ModControl;
            else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase))
                modifiers |= ModShift;
            else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase))
                modifiers |= ModAlt;
            else if (Enum.TryParse<Key>(part, true, out var key))
                virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key);
            else
                return false;
        }

        if (virtualKey == 0)
            return false;

        chord = new HotkeyChord(modifiers, virtualKey);
        return true;
    }
}
