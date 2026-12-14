namespace Pen.Core;

/// <summary>Convert between web hex notation and RGB with red in the low byte.</summary>
public static class ColorHex
{
    public static string Format(uint rgb) => $"#{(byte)rgb:X2}{(byte)(rgb >> 8):X2}{(byte)(rgb >> 16):X2}";

    public static bool TryParse(string? text, out uint rgb)
    {
        rgb = 0;
        if (text is not { Length: 4 or 7 } || text[0] != '#' || !text.Skip(1).All(Uri.IsHexDigit))
            return false;
        var digits = text[1..];
        if (digits.Length == 3) digits = string.Concat(digits.Select(c => new string(c, 2)));
        uint n = Convert.ToUInt32(digits, 16);
        rgb = (n >> 16) | (n & 0xff00) | ((n & 255) << 16);
        return true;
    }
}
