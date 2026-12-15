using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Pen.Core;
using System.Runtime.InteropServices;
using Stroke=Avalonia.Media.Pen;

namespace Pen.App.Stage2B;

internal sealed class SelectionOverlay(Board board):Control
{
    public readonly List<(double X,double Y)> Path=[];
    public SelectionShape Shape;
    public (double X,double Y)? Hover;
    public bool Hidden;
    public int Offset;
    private StreamGeometry? contour;
    private byte[]? shown;
    public Document.Floating? Floating;
    public PixelTransform Transform=PixelTransform.Identity;
    public bool Dragging;
    private WriteableBitmap? bitmap;
    public bool HasOutline=>contour!=null;

    public void Rebuild(Document d)
    {
        if(shown==d.Selection)return;
        shown=d.Selection;
        contour=null;
        if(shown is {} data)
        {
            int w=d.Width,h=d.Height;
            contour=new StreamGeometry();
            using var g=contour.Open();
            bool Inside(int x,int y)=>(uint)x<w && (uint)y<h && data[y*w+x]>=128;
            void Line(int x,int y,int u,int v)
            {
                g.BeginFigure(new Point(x,y),false);g.LineTo(new Point(u,v));g.EndFigure(false);
            }
            // Join adjacent horizontal and vertical runs once per changed mask.
            for(int y=0;y<=h;y++)
            {
                int start=-1;
                for(int x=0;x<=w;x++)
                {
                    if(Inside(x,y-1)!=Inside(x,y)){if(start<0)start=x;}
                    else if(start>=0){Line(start,y,x,y);start=-1;}
                }
            }
            for(int x=0;x<=w;x++)
            {
                int start=-1;
                for(int y=0;y<=h;y++)
                {
                    if(Inside(x-1,y)!=Inside(x,y)){if(start<0)start=y;}
                    else if(start>=0){Line(x,start,x,y);start=-1;}
                }
            }
        }
        InvalidateVisual();
    }

    public void SetFloat(Document.Floating? value,bool mask=false)
    {
        bitmap?.Dispose();bitmap=null;Floating=value;
        if(value!=null)
        {
            var b=value.Bounds;
            int w=b.Right-b.Left,h=b.Bottom-b.Top;
            bitmap=new(new(w,h),new(96,96),PixelFormat.Bgra8888,AlphaFormat.Premul);
            using var fb=bitmap.Lock();
            int[] row=new int[w];
            for(int y=0;y<h;y++)
            {
                for(int x=0;x<w;x++)
                {
                    uint p=value.Pixels[(b.Top+y)*board.PaperWidth+b.Left+x];
                    row[x]=(int)(mask?p|0xff000000:(p&0xff00ff00)|((p&255)<<16)|((p>>16)&255));
                }
                Marshal.Copy(row,0,fb.Address+y*fb.RowBytes,w);
            }
        }
        InvalidateVisual();
    }

    public (double X,double Y)[] Handles()
    {
        var b=Floating!.Bounds;
        var m=Transform.Matrix(b);
        return [m.Map(b.Left,b.Top),m.Map(b.Right,b.Top),m.Map(b.Right,b.Bottom),m.Map(b.Left,b.Bottom),
            m.Map(b.X,b.Top-28*board.Scale/(board.View.Zoom*Transform.ScaleY)),
            m.Map(b.X,b.Top),m.Map(b.Right,b.Y),m.Map(b.X,b.Bottom),m.Map(b.Left,b.Y)];
    }

    public override void Render(DrawingContext dc)
    {
        var v=board.View;
        double scale=board.Scale,u=scale/v.Zoom;
        using var view=dc.PushTransform(new Matrix(v.A/scale,v.B/scale,v.C/scale,v.D/scale,v.X/scale,v.Y/scale));
        var blue=new Stroke(Brushes.DodgerBlue,1.5*u);
        static Point Pt((double X,double Y) p)=>new(p.X,p.Y);
        if(Floating is {} item)
        {
            var b=item.Bounds;
            if(Dragging && bitmap!=null)
            {
                var m=Transform.Matrix(b);
                using var local=dc.PushTransform(new Matrix(m.A,m.B,m.C,m.D,m.X,m.Y));
                dc.DrawImage(bitmap,new Rect(b.Left,b.Top,b.Right-b.Left,b.Bottom-b.Top));
            }
            var handles=Handles();
            for(int i=0;i<4;i++)dc.DrawLine(blue,Pt(handles[i]),Pt(handles[(i+1)%4]));
            dc.DrawLine(blue,Pt(Transform.Matrix(b).Map(b.X,b.Top)),Pt(handles[4]));
            foreach(var p in handles)dc.DrawEllipse(Brushes.White,blue,Pt(p),5*u,5*u);
            return;
        }
        if(!Hidden && contour!=null)
        {
            dc.DrawGeometry(null,new Stroke(Brushes.White,u),contour);
            dc.DrawGeometry(null,new Stroke(Brushes.Black,u,new DashStyle([4,4],Offset)),contour);
        }
        if(Shape==SelectionShape.Polygon && Path.Count>0 && Hover is {} hover)
            dc.DrawLine(blue,Pt(Path[^1]),Pt(hover));
        if(Path.Count<2)return;
        if(Shape is SelectionShape.Rectangle or SelectionShape.Ellipse)
        {
            var rect=new Rect(Pt(Path[0]),Pt(Path[^1])).Normalize();
            if(Shape==SelectionShape.Rectangle)dc.DrawRectangle(null,blue,rect);
            else dc.DrawEllipse(null,blue,rect);
        }
        else for(int i=1;i<Path.Count;i++)dc.DrawLine(blue,Pt(Path[i-1]),Pt(Path[i]));
    }
}
