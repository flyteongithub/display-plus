namespace DisplayPlus.Core.Ddc;

/// <summary>VESA MCCS feature codes Display+ uses over DDC/CI.</summary>
public static class VcpCode
{
    public const byte Brightness = 0x10;
    public const byte Contrast = 0x12;
    public const byte InputSource = 0x60;
    public const byte Volume = 0x62;
}

/// <summary>
/// Parses a monitor's MCCS capabilities string, e.g.
/// <c>(prot(monitor)type(LCD)model(Q27G4)vcp(10 12 60(0F 11 12) 62)mccs_ver(2.2))</c>,
/// to find out which features it has and which inputs it lists.
/// </summary>
public sealed class MccsCapabilities
{
    private readonly Dictionary<byte, IReadOnlyList<int>> _features;

    private MccsCapabilities(Dictionary<byte, IReadOnlyList<int>> features, string? model)
    {
        _features = features;
        Model = model;
    }

    public static readonly MccsCapabilities None = new([], null);

    public string? Model { get; }

    public IReadOnlyCollection<byte> Features => _features.Keys;

    public bool Supports(byte code) => _features.ContainsKey(code);

    /// <summary>Allowed values for a feature, if the monitor lists them. Empty means any value.</summary>
    public IReadOnlyList<int> ValuesFor(byte code) =>
        _features.TryGetValue(code, out var values) ? values : [];

    public static MccsCapabilities Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return None;
        }

        var features = new Dictionary<byte, IReadOnlyList<int>>();
        var vcp = Section(text, "vcp");
        if (vcp is not null)
        {
            ParseVcp(vcp, features);
        }

        return new MccsCapabilities(features, Section(text, "model")?.Trim());
    }

    /// <summary>The text inside <c>name( ... )</c> at the top level, with nested brackets kept.</summary>
    private static string? Section(string text, string name)
    {
        for (var start = 0; start < text.Length;)
        {
            var at = text.IndexOf(name + "(", start, StringComparison.OrdinalIgnoreCase);
            if (at < 0)
            {
                return null;
            }

            // Make sure it's the whole word, so "vcp(" doesn't match inside "xvcp(".
            if (at > 0 && char.IsLetterOrDigit(text[at - 1]))
            {
                start = at + 1;
                continue;
            }

            var open = at + name.Length;
            var depth = 0;
            for (var i = open; i < text.Length; i++)
            {
                if (text[i] == '(')
                {
                    depth++;
                }
                else if (text[i] == ')')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return text[(open + 1)..i];
                    }
                }
            }

            // Unclosed bracket: take the rest, monitors are sloppy about this.
            return text[(open + 1)..];
        }

        return null;
    }

    private static void ParseVcp(string body, Dictionary<byte, IReadOnlyList<int>> features)
    {
        var i = 0;
        while (i < body.Length)
        {
            if (!Uri.IsHexDigit(body[i]))
            {
                i++;
                continue;
            }

            var token = ReadHex(body, ref i);
            if (token is null || token > 0xFF)
            {
                continue;
            }

            var code = (byte)token.Value;
            var values = new List<int>();

            // Skip spaces, then look for a value list in brackets.
            var j = i;
            while (j < body.Length && body[j] == ' ')
            {
                j++;
            }

            if (j < body.Length && body[j] == '(')
            {
                var depth = 0;
                var k = j;
                for (; k < body.Length; k++)
                {
                    if (body[k] == '(')
                    {
                        depth++;
                    }
                    else if (body[k] == ')')
                    {
                        depth--;
                        if (depth == 0)
                        {
                            break;
                        }
                    }
                }

                var inner = body[(j + 1)..Math.Min(k, body.Length)];
                for (var p = 0; p < inner.Length;)
                {
                    if (Uri.IsHexDigit(inner[p]))
                    {
                        if (ReadHex(inner, ref p) is { } value)
                        {
                            values.Add(value);
                        }
                    }
                    else
                    {
                        p++;
                    }
                }

                i = k + 1;
            }

            features[code] = values;
        }
    }

    private static int? ReadHex(string text, ref int i)
    {
        var start = i;
        while (i < text.Length && Uri.IsHexDigit(text[i]))
        {
            i++;
        }

        return int.TryParse(text.AsSpan(start, i - start), System.Globalization.NumberStyles.HexNumber, null, out var value)
            ? value
            : null;
    }
}

/// <summary>Names for the standard MCCS input source values (feature 0x60).</summary>
public static class InputSources
{
    public static string Describe(int value) => (value & 0xFF) switch
    {
        0x01 => "VGA 1",
        0x02 => "VGA 2",
        0x03 => "DVI 1",
        0x04 => "DVI 2",
        0x05 => "Composite 1",
        0x06 => "Composite 2",
        0x07 => "S-Video 1",
        0x08 => "S-Video 2",
        0x09 => "Tuner 1",
        0x0A => "Tuner 2",
        0x0B => "Tuner 3",
        0x0C => "Component 1",
        0x0D => "Component 2",
        0x0E => "Component 3",
        0x0F => "DisplayPort 1",
        0x10 => "DisplayPort 2",
        0x11 => "HDMI 1",
        0x12 => "HDMI 2",
        0x13 => "HDMI 3",
        0x1B => "USB-C",
        _ => $"Input {value & 0xFF:X2}",
    };
}
