using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DisplayPlus.Core.Hotkeys;

/// <summary>Same values as the MOD_ flags RegisterHotKey takes.</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 0x1,
    Control = 0x2,
    Shift = 0x4,
    Win = 0x8,
}

/// <summary>A global keyboard shortcut like Ctrl+Alt+1.</summary>
/// <param name="Modifiers">Ctrl, Alt, Shift and Win.</param>
/// <param name="Key">Windows virtual key code.</param>
[JsonConverter(typeof(HotkeyJsonConverter))]
public readonly record struct Hotkey(HotkeyModifiers Modifiers, int Key)
{
    /// <summary>
    /// Null when the shortcut is fine, otherwise a short reason. Global shortcuts swallow the
    /// keys everywhere, so plain letters or Shift+letter would stop people typing.
    /// </summary>
    public string? Problem
    {
        get
        {
            if (!KeyNames.IsKnown(Key))
            {
                return "That key can't be used for a shortcut.";
            }

            if (KeyNames.IsModifierKey(Key))
            {
                return "Add a normal key as well as Ctrl, Alt, Shift or Win.";
            }

            var strong = Modifiers & (HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Win);
            if (strong == HotkeyModifiers.None && !KeyNames.IsSpareFunctionKey(Key))
            {
                return "Use Ctrl, Alt or Win with it, so it doesn't block normal typing.";
            }

            return null;
        }
    }

    public bool IsValid => Problem is null;

    public override string ToString()
    {
        var parts = new List<string>(5);
        if (Modifiers.HasFlag(HotkeyModifiers.Control))
        {
            parts.Add("Ctrl");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Alt))
        {
            parts.Add("Alt");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Shift))
        {
            parts.Add("Shift");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Win))
        {
            parts.Add("Win");
        }

        parts.Add(KeyNames.NameOf(Key));
        return string.Join("+", parts);
    }

    public static Hotkey Parse(string text) =>
        TryParse(text, out var hotkey) ? hotkey : throw new FormatException($"\"{text}\" isn't a shortcut.");

    public static bool TryParse([NotNullWhen(true)] string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        // "+" on its own is a real key, so split carefully: "Ctrl++" means Ctrl and plus.
        var tokens = new List<string>();
        var current = "";
        foreach (var c in text.Trim())
        {
            if (c == '+' && current.Length > 0)
            {
                tokens.Add(current.Trim());
                current = "";
            }
            else
            {
                current += c;
            }
        }

        if (current.Length > 0)
        {
            tokens.Add(current.Trim());
        }

        if (tokens.Count == 0)
        {
            return false;
        }

        var modifiers = HotkeyModifiers.None;
        foreach (var token in tokens.Take(tokens.Count - 1))
        {
            var flag = token.ToLowerInvariant() switch
            {
                "ctrl" or "control" or "ctl" => HotkeyModifiers.Control,
                "alt" => HotkeyModifiers.Alt,
                "shift" => HotkeyModifiers.Shift,
                "win" or "windows" or "super" or "meta" => HotkeyModifiers.Win,
                _ => (HotkeyModifiers?)null,
            };

            if (flag is null)
            {
                return false;
            }

            modifiers |= flag.Value;
        }

        if (!KeyNames.TryParse(tokens[^1], out var key))
        {
            return false;
        }

        hotkey = new Hotkey(modifiers, key);
        return true;
    }
}

public sealed class HotkeyJsonConverter : JsonConverter<Hotkey>
{
    public override Hotkey Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString();
        return Hotkey.TryParse(text, out var hotkey)
            ? hotkey
            : throw new JsonException($"\"{text}\" isn't a shortcut.");
    }

    public override void Write(Utf8JsonWriter writer, Hotkey value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}
