namespace DisplayPlus.Core.Matching;

/// <summary>
/// EDID manufacturer IDs: three letters packed into 16 bits, five bits each, 'A' = 1.
/// </summary>
public static class PnpId
{
    /// <summary>Decodes an ID in EDID byte order, as Windows' CCD API hands it over (bytes swapped).</summary>
    public static string FromCcd(ushort raw) => Decode((ushort)((raw >> 8) | (raw << 8)));

    /// <summary>Decodes an ID already in normal (big-endian EDID) order.</summary>
    public static string Decode(ushort value)
    {
        var a = (value >> 10) & 0x1F;
        var b = (value >> 5) & 0x1F;
        var c = value & 0x1F;
        if (a is < 1 or > 26 || b is < 1 or > 26 || c is < 1 or > 26)
        {
            return "";
        }

        return new string([(char)('A' + a - 1), (char)('A' + b - 1), (char)('A' + c - 1)]);
    }

    public static ushort Encode(string id)
    {
        if (id.Length != 3 || !id.All(char.IsAsciiLetterUpper))
        {
            throw new ArgumentException("A PnP ID is three capital letters.", nameof(id));
        }

        return (ushort)(((id[0] - 'A' + 1) << 10) | ((id[1] - 'A' + 1) << 5) | (id[2] - 'A' + 1));
    }

    /// <summary>A friendlier maker name for the IDs people are most likely to have.</summary>
    public static string? MakerName(string id) => id switch
    {
        "ACI" or "AUS" => "ASUS",
        "ACR" => "Acer",
        "AOC" => "AOC",
        "APP" => "Apple",
        "BNQ" => "BenQ",
        "DEL" => "Dell",
        "GBT" => "Gigabyte",
        "GSM" => "LG",
        "HPN" or "HWP" => "HP",
        "HSD" => "HannStar",
        "IVM" => "iiyama",
        "LEN" => "Lenovo",
        "MSI" => "MSI",
        "NEC" => "NEC",
        "PHL" => "Philips",
        "SAM" or "SEC" => "Samsung",
        "SNY" => "Sony",
        "VSC" => "ViewSonic",
        "XMI" => "Xiaomi",
        _ => null,
    };
}
