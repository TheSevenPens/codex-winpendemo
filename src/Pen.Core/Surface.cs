using System.Numerics;

namespace Pen.Core;

// Linear array of premultiplied RGBA samples. Quantize only at the display boundary.
public sealed class Surface(int width, int height)
{
    public const int Tile = 256;
    public int Width => width;
    public int Height => height;
    public int Columns => (width + Tile - 1) / Tile;
    public Vector4[] Pixels { get; } = new Vector4[checked(width * height)];
    internal int[] Left { get; } = Enumerable.Repeat(width,height).ToArray();
    internal int[] Right { get; } = new int[height];
    public HashSet<int> Dirty { get; } = [];
    public Vector4 this[int x, int y] => Pixels[y * width + x];

    public static Vector4 Over(Vector4 source, Vector4 below) => source + below * (1 - source.W);

    public (int X, int Y, int W, int H) TileBounds(int id)
    {
        int x = id % Columns * Tile, y = id / Columns * Tile;
        return (x, y, Math.Min(Tile, width - x), Math.Min(Tile, height - y));
    }

    private void Mark(int left, int top, int right, int bottom)
    {
        if (right <= left || bottom <= top) return;
        for (int y=top; y<bottom; y++)
        {
            Left[y] = Math.Min(Left[y],left);
            Right[y] = Math.Max(Right[y],right);
        }
        for (int y = top / Tile; y <= (bottom - 1) / Tile; y++)
            for (int x = left / Tile; x <= (right - 1) / Tile; x++)
                Dirty.Add(y * Columns + x);
    }

    public void Rectangle(double x, double y, double w, double h, Vector4 color)
    {
        int l = Math.Max(0, (int)Math.Floor(x)), t = Math.Max(0, (int)Math.Floor(y));
        int r = Math.Min(width, (int)Math.Ceiling(x + w)), b = Math.Min(height, (int)Math.Ceiling(y + h));
        Mark(l,t,r,b);
        for (int j = t; j < b; j++)
        for (int i = l; i < r; i++)
        {
            double area = (Math.Min(x+w,i+1) - Math.Max(x,i)) * (Math.Min(y+h,j+1) - Math.Max(y,j));
            ref var pixel = ref Pixels[j * width + i];
            pixel = Over(color * (float)area, pixel);
        }
    }

    public void Segment(double x, double y, double endX, double endY, double size, Vector4 color)
    {
        double dx = endX-x, dy = endY-y, length2 = dx*dx+dy*dy;
        double pad = size / 2 + 0.5;
        int l = Math.Max(0,(int)(Math.Min(x,endX)-pad)), t = Math.Max(0,(int)(Math.Min(y,endY)-pad));
        int r = Math.Min(width,(int)Math.Ceiling(Math.Max(x,endX)+pad));
        int b = Math.Min(height,(int)Math.Ceiling(Math.Max(y,endY)+pad));
        Mark(l,t,r,b);
        for (int j=t; j<b; j++)
        for (int i=l; i<r; i++)
        {
            double u = i+0.5-x, v = j+0.5-y;
            double k = length2 == 0 ? 0 : Math.Clamp((dx*u+dy*v)/length2,0,1);
            u -= k*dx;
            v -= k*dy;
            ref var pixel = ref Pixels[j*width+i];
            pixel = Over(color * (float)Math.Clamp(pad-Math.Sqrt(u*u+v*v),0,1), pixel);
        }
    }

    public void Dab(double x, double y, double major, double minor, double angle, Vector4 color, bool flow = false)
    {
        if (major <= 0 || minor <= 0) return;
        var (s,c) = Math.SinCos(angle);
        double a = major/2, b = minor/2;
        double ex = Math.Abs(c*a)+Math.Abs(s*b)+1, ey = Math.Abs(c*b)+Math.Abs(s*a)+1;
        int l = Math.Max(0,(int)(x-ex)), t = Math.Max(0,(int)(y-ey));
        int r = Math.Min(width,(int)Math.Ceiling(x+ex)), bottom = Math.Min(height,(int)Math.Ceiling(y+ey));
        Mark(l,t,r,bottom);
        double ax = 1/(a*a), ay = 1/(b*b);
        for (int j=t; j<bottom; j++)
        for (int i=l; i<r; i++)
        {
            double dx = i+0.5-x, dy = j+0.5-y;
            double coverage;
            if (a == b) coverage = a+0.5-Math.Sqrt(dx*dx+dy*dy);
            else
            {
                double u = c*dx+s*dy, v = c*dy-s*dx;
                double gx = u*ax, gy = v*ay;
                double gradient = 2*Math.Sqrt(gx*gx+gy*gy);
                coverage = gradient == 0 ? 1 : 0.5+(1-u*gx-v*gy)/gradient;
            }
            if (coverage <= 0) continue;
            var source = color * (float)Math.Min(1,coverage);
            ref var pixel = ref Pixels[j*width+i];
            if (flow) pixel = Over(source,pixel);
            else if (source.W > pixel.W) pixel = source;
        }
    }

    public void Clear()
    {
        Array.Clear(Pixels);
        Mark(0,0,width,height);
    }
}
