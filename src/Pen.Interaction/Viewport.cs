namespace Pen.Interaction;

public readonly record struct Viewport(double Width, double Height, double Scale)
{
    public int PixelWidth => (int)Math.Ceiling(Width * Scale);
    public int PixelHeight => (int)Math.Ceiling(Height * Scale);

    public (double X, double Y) Local(double desktopX, double desktopY, int originX, int originY,
        double offsetX, double offsetY) =>
        (desktopX - originX - offsetX * Scale, desktopY - originY - offsetY * Scale);
}
