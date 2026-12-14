using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Pen.Interaction;
using System.Runtime.InteropServices;

namespace Pen.App.Stage2B;

internal sealed class Wheel : Control
{
    private readonly Palette palette;
    private readonly Action changed;
    private bool? ring;
    private readonly WriteableBitmap bitmap=new(new(400,400),new(192,192),PixelFormat.Bgra8888,AlphaFormat.Premul);
    private double previous=-1;

    public Wheel(Palette palette,Action changed)
    {
        Width=Height=182;
        this.palette=palette;
        this.changed=changed;
        PointerPressed+=(_,e)=>
        {
            var p=e.GetPosition(this)-new Point(91,91);
            var radius=double.Hypot(p.X,p.Y);
            if(radius>91 || radius<73 && (p.X< -35 || Math.Abs(p.Y)>(70-p.X)/Math.Sqrt(3))) return;
            ring=radius>=73;
            e.Pointer.Capture(this);
            Select(e);
        };
        PointerMoved+=(_,e)=>Select(e);
        PointerReleased+=(_,e)=>{ring=null;e.Pointer.Capture(null);};
        PointerCaptureLost+=(_,_)=>ring=null;
        DetachedFromVisualTree+=(_,_)=>previous=-1;
    }

    private void Select(PointerEventArgs e)
    {
        if(ring==null) return;
        var p=e.GetPosition(this)-new Point(91,91);
        palette.Wheel(p.X/70,p.Y/70,ring.Value);
        changed();
    }

    public override void Render(DrawingContext dc)
    {
        if(previous!=palette.Hue)
        {
            previous=palette.Hue;
            using var fb=bitmap.Lock();
            var row=new int[400];
            var p=new Palette();
            for(int j=0;j<400;j++)
            {
                double y=(j+.5-200)*91/200;
                for(int i=0;i<400;i++)
                {
                    double x=(i+.5-200)*91/200,r=x*x+y*y;
                    if(r>=73*73 && r<91*91)
                    {
                        p.Saturation=p.Value=1;p.Wheel(x,y,true);
                    }
                    else if(x>=-35 && Math.Abs(y)<=(70-x)/Math.Sqrt(3))
                    {
                        p.Hue=palette.Hue;p.Wheel(x/70,y/70,false);
                    }
                    else { row[i]=0;continue; }
                    uint n=p.RGB;
                    row[i]=(int)(0xff000000|(n&255)<<16|(n&0xff00)|n>>16);
                }
                Marshal.Copy(row,0,fb.Address+j*fb.RowBytes,400);
            }
        }
        dc.DrawImage(bitmap,new Rect(Bounds.Size));
        void Mark(double x,double y)
        {
            dc.DrawEllipse(null,new Avalonia.Media.Pen(Brushes.Black,3),new(91+x,91+y),5,5);
            dc.DrawEllipse(null,new Avalonia.Media.Pen(Brushes.White,1.5),new(91+x,91+y),5,5);
        }
        double angle=(palette.Hue-150)*Math.PI/180;
        Mark(82*Math.Cos(angle),82*Math.Sin(angle));
        double c=palette.Value*palette.Saturation;
        Mark(105*c-35,35*Math.Sqrt(3)*(1-2*palette.Value+c));
    }
}
