using System.Collections.Frozen;

namespace DisplayPlus.Core.Hotkeys;

/// <summary>Names for Windows virtual key codes, for showing and parsing shortcuts.</summary>
public static class KeyNames
{
    private static readonly FrozenDictionary<int, string> Names = BuildNames();

    private static readonly FrozenDictionary<string, int> Codes = Names
        .Select(pair => KeyValuePair.Create(pair.Value, pair.Key))
        .Concat(Aliases())
        .GroupBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
        .ToFrozenDictionary(g => g.Key, g => g.First().Value, StringComparer.OrdinalIgnoreCase);

    public static bool IsKnown(int key) => Names.ContainsKey(key) || IsModifierKey(key);

    /// <summary>Shift, Ctrl, Alt and the Windows keys, left, right or either.</summary>
    public static bool IsModifierKey(int key) => key is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or (>= 0xA0 and <= 0xA5);

    /// <summary>F13 to F24. Nothing uses them, so they're fine on their own.</summary>
    public static bool IsSpareFunctionKey(int key) => key is >= 0x7C and <= 0x87;

    public static string NameOf(int key) =>
        Names.TryGetValue(key, out var name) ? name : $"Key{key:X2}";

    public static bool TryParse(string text, out int key)
    {
        if (Codes.TryGetValue(text.Trim(), out key))
        {
            return true;
        }

        // Allow raw codes like Key7B, mostly so odd keys survive a round trip.
        if (text.StartsWith("Key", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(text.AsSpan(3), System.Globalization.NumberStyles.HexNumber, null, out key) &&
            Names.ContainsKey(key))
        {
            return true;
        }

        key = 0;
        return false;
    }

    private static FrozenDictionary<int, string> BuildNames()
    {
        var names = new Dictionary<int, string>();

        for (var c = '0'; c <= '9'; c++)
        {
            names[c] = c.ToString();
        }

        for (var c = 'A'; c <= 'Z'; c++)
        {
            names[c] = c.ToString();
        }

        for (var i = 1; i <= 24; i++)
        {
            names[0x6F + i] = $"F{i}";
        }

        for (var i = 0; i <= 9; i++)
        {
            names[0x60 + i] = $"Num{i}";
        }

        names[0x6A] = "Num*";
        names[0x6B] = "Num+";
        names[0x6D] = "Num-";
        names[0x6E] = "Num.";
        names[0x6F] = "Num/";

        names[0x08] = "Backspace";
        names[0x09] = "Tab";
        names[0x0D] = "Enter";
        names[0x13] = "Pause";
        names[0x14] = "CapsLock";
        names[0x1B] = "Esc";
        names[0x20] = "Space";
        names[0x21] = "PageUp";
        names[0x22] = "PageDown";
        names[0x23] = "End";
        names[0x24] = "Home";
        names[0x25] = "Left";
        names[0x26] = "Up";
        names[0x27] = "Right";
        names[0x28] = "Down";
        names[0x2C] = "PrintScreen";
        names[0x2D] = "Insert";
        names[0x2E] = "Delete";
        names[0x91] = "ScrollLock";

        names[0xAD] = "VolumeMute";
        names[0xAE] = "VolumeDown";
        names[0xAF] = "VolumeUp";
        names[0xB0] = "NextTrack";
        names[0xB1] = "PreviousTrack";
        names[0xB2] = "Stop";
        names[0xB3] = "PlayPause";

        names[0xBA] = ";";
        names[0xBB] = "=";
        names[0xBC] = ",";
        names[0xBD] = "-";
        names[0xBE] = ".";
        names[0xBF] = "/";
        names[0xC0] = "`";
        names[0xDB] = "[";
        names[0xDC] = "\\";
        names[0xDD] = "]";
        names[0xDE] = "'";

        return names.ToFrozenDictionary();
    }

    private static IEnumerable<KeyValuePair<string, int>> Aliases()
    {
        yield return KeyValuePair.Create("Escape", 0x1B);
        yield return KeyValuePair.Create("Return", 0x0D);
        yield return KeyValuePair.Create("Del", 0x2E);
        yield return KeyValuePair.Create("Ins", 0x2D);
        yield return KeyValuePair.Create("PgUp", 0x21);
        yield return KeyValuePair.Create("PgDn", 0x22);
        yield return KeyValuePair.Create("PrtSc", 0x2C);
        yield return KeyValuePair.Create("Plus", 0xBB);
        yield return KeyValuePair.Create("Minus", 0xBD);
        yield return KeyValuePair.Create("+", 0xBB);
    }
}
