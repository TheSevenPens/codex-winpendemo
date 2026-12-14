using Avalonia.Media;

namespace Pen.Controls;

/// <summary>Shared compact sizes in device-independent pixels.</summary>
public static class Compact
{
    public const int Body = 12, Row = 29, ReadoutHeight = 22, Header = 28, Gap = 5, Gutter = 10;
    public const int StatusHeight = 34, Selector = 27, NumericEditor = 24, MinNumberWidth = 48;
    public const double Heading = 11.5;
    public static readonly IBrush Accent = Brush.Parse("#2563EB");
    public static readonly CompactPalette Light = new("#F5F7FA", "#E1E7EF", "#C6D0DE", "#E8EDF4", "#C4CEDC", "#DBEAFE", "#E8EDF4", "#1D55CC");
    public static readonly CompactPalette Dark = new("#20252D", "#171B22", "#414A57", "#313A48", "#465368", "#203E69", "#2D3440", "#80B4FF");
    public static CompactPalette Palette(bool dark) => dark ? Dark : Light;
}

public sealed class CompactPalette(string surface, string strip, string divider, string button,
    string outline, string selected, string item, string emphasis)
{
    public IBrush Surface { get; } = Brush.Parse(surface);
    public IBrush Strip { get; } = Brush.Parse(strip);
    public IBrush Divider { get; } = Brush.Parse(divider);
    public IBrush Button { get; } = Brush.Parse(button);
    public IBrush Outline { get; } = Brush.Parse(outline);
    public IBrush Selected { get; } = Brush.Parse(selected);
    public IBrush Item { get; } = Brush.Parse(item);
    public IBrush Emphasis { get; } = Brush.Parse(emphasis);
}
