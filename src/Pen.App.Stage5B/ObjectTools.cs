using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Input;
using Pen.Controls;
using Pen.Core;
using Pen.Interaction;
using WinPenKit.Diagnostics;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private ToolGroup? objectTools;
    private bool ObjectTool=>regionTool is "shapeTool" or "object" or "points" or "connect";
    private ShapeKind figure;
    private InkPoint shapeOrigin;
    private bool scaleWidth,lasso,refOnly,pathFill,includePath=true;
    private int pointAction;
    private double precision=1;
    private readonly HashSet<InkStroke> picked=new(ReferenceEqualityComparer.Instance);
    private InkStroke[] copied=[];
    private readonly List<InkPoint> gesture=[];
    private readonly List<(InkStroke Stroke,bool Start)> ends=[];
    private InkStroke? activeLine;
    private int knot=-1;
    private Knot[] handles=[];
    private string operation="";
    private double Reach=>8*board.Scale/board.View.Zoom;
    private InkStroke[] Lines=>Doc.Current.Strokes??[];
    private InkStroke[] Selected=>Lines.Where(picked.Contains).ToArray();

    private void SetupObjects()
    {
        var menuItem=new MenuItem{Header="_Vector"};
        menu.Items.Insert(menu.Items.Count-1,menuItem);
        foreach(var (id,name) in new[]{("shapeTool","Shape"),("object","Object"),("points","Control points"),("connect","Connect")})
        {
            Register(id,name,"",()=>Region(id));menuItem.Items.Add(CommandItem(id));
        }
        objectTools=new(Choice("shapeTool","□",51),Choice("object","↖",51),Choice("points","⌁",51),Choice("connect","⤳",51));
        objectTools.Invoked+=id=>registry[id].Run();
        ((CollapsibleSection)dock.Children[0]).ExpansionChanged+=expanded=>objectTools.IsVisible=expanded;
        dock.Children.Insert(1,objectTools);
        board.DrawObjects=RenderObjects;
        Deactivated+=(_,_)=>{operation="";gesture.Clear();regionDown=false;board.InvalidateVisual();};
        UpdateSelection();
    }

    private void ResetObjects()
    {
        operation="";gesture.Clear();picked.Clear();ends.Clear();activeLine=null;knot=-1;handles=[];
        board.InvalidateVisual();
    }
    private void RefreshObjects()
    {
        picked.RemoveWhere(s=>!Lines.Contains(s));ends.RemoveAll(e=>!Lines.Contains(e.Stroke));
        if(activeLine!=null && !Lines.Contains(activeLine)){activeLine=null;handles=[];knot=-1;}
        if(ObjectTool)RegionOptions();
        board.InvalidateVisual();
    }
    private void ObjectOptions()
    {
        var panel=regionPanel.Children;
        void Title(string text)=>panel.Add(new TextBlock{Text=text,FontWeight=FontWeight.SemiBold});
        if(regionTool=="shapeTool")
        {
            Title("SHAPE");
            panel.Add(Choices(Enum.GetNames<ShapeKind>(),(int)figure,i=>{figure=(ShapeKind)i;gesture.Clear();RegionOptions();}));
            if(figure==ShapeKind.Polyline)panel.Add(ButtonFor("Finish line","Finish polyline",FinishLine));
            panel.Add(new TextBlock{Text="Shift constrains · Alt centers",FontSize=12});
            Field("Size",1,500,painter.Current.Size,n=>painter.Current.Size=n);
            Field("Opacity",1,100,painter.Current.Opacity*100,n=>painter.Current.Opacity=n/100);
            return;
        }
        if(!Doc.Current.Vector || Doc.PaintingMask)
        {
            Title("Select a vector layer");panel.Add(Icon("New vector layer","addVector"));return;
        }
        if(regionTool=="connect"){Title("CONNECT");panel.Add(new TextBlock{Text="Drag from one end to another."});return;}
        if(regionTool=="points")
        {
            Title("CONTROL POINTS");
            panel.Add(Choices(["Move or insert","Delete point","Switch corner","Line width","Select end points"],pointAction,i=>{pointAction=i;ends.Clear();}));
            var join=ButtonFor("Connect selected ends","Join selected ends",JoinEnds);
            join.IsEnabled=ends.Count==2;panel.Add(join);
            panel.Add(new TextBlock{Text="Tap a line to add an anchor.\nDrag a square or round handle.",FontSize=12});
            return;
        }
        var selected=Selected;Title($"OBJECTS · {selected.Length}");
        Switch("Lasso selection",lasso,v=>lasso=v);
        Switch("Scale line width",scaleWidth,v=>scaleWidth=v);
        var actions=Row();
        foreach(var key in new[]{Key.C,Key.V,Key.Delete})
            actions.Children.Add(ButtonFor(key==Key.C?"Copy":key==Key.V?"Paste":"Delete",key.ToString(),()=>ObjectCommand(key)));
        panel.Add(actions);
        if(selected.Length==0)return;
        var s=selected[0];
        panel.Add(ButtonFor($"Use current color  ·  #{s.Color&255:X2}{(s.Color>>8)&255:X2}{(s.Color>>16)&255:X2}","Apply foreground",()=>ChangeLines(l=>l with{Color=painter.Color})));
        Field("Size",1,1024,Math.Clamp(s.Points.Max(p=>p.Size),1,1024),v=>ChangeLines(l=>{double f=v/Math.Max(.01,l.Points.Max(q=>q.Size));return Style(l,p=>p with{Size=p.Size*f});}));
        Field("Opacity",0,100,s.Opacity*100,v=>ChangeLines(l=>l with{Opacity=v/100}));
        string[] brushes=["Round","Pencil","Airbrush"];
        panel.Add(Choices(brushes,Math.Max(0,Array.IndexOf(brushes,s.Brush)),i=>ChangeLines(l=>Style(l,p=>p with{
            Hardness=i==2?.05:1,Flow=i==2,Amount=i==2?.15:1,Grain=i==1?.35:0,Tip=Tip.Round}) with{Brush=brushes[i]})));
        Field("Tolerance",1,32,precision,v=>precision=v);
        panel.Add(ButtonFor("Simplify","Simplify geometry",()=>ChangeLines(l=>PathEdit.Curve(l,PathEdit.Fit(l.Points,precision)))));
    }
    private static InkStroke Style(InkStroke s,Func<InkPoint,InkPoint> edit)
        =>s with{Points=s.Points.Select(edit).ToArray(),Anchors=s.Anchors?.Select(k=>k with{P=edit(k.P)}).ToArray()};

    private void ChangeLines(Func<InkStroke,InkStroke> change)
    {
        if(Selected.Length==0)return;
        var replacement=Lines.Select(s=>picked.Contains(s)?change(s):s).ToArray();
        var next=replacement.Where((_,i)=>picked.Contains(Lines[i])).ToArray();
        Edit(()=>Doc.ReplaceLines(replacement));picked.Clear();picked.UnionWith(next);RefreshObjects();
    }

    private bool ObjectKey(Key key)
    {
        if(key==Key.Escape){LeaveRegion();return true;}
        if(key==Key.Enter && figure==ShapeKind.Polyline && regionTool=="shapeTool"){FinishLine();return true;}
        if(regionTool!="object")return false;
        if(key==Key.Delete || modifiers.HasFlag(KeyModifiers.Control) && key is Key.C or Key.V or Key.X or Key.A)
        {ObjectCommand(key);return true;}
        return false;
    }
    private void ObjectCommand(Key key)
    {
        if(!Doc.Current.Vector || Doc.PaintingMask)return;
        if(key==Key.A)picked.UnionWith(Lines);
        if(key is Key.C or Key.X)copied=Selected;
        if(key is Key.Delete or Key.X && Selected.Length>0)
        {Edit(()=>Doc.ReplaceLines(Lines.Where(l=>!picked.Contains(l)).ToArray()));picked.Clear();}
        if(key==Key.V && copied.Length>0)
        {
            var pasted=copied.Select(s=>s.Map(new Mapping(1,0,0,1,10,10),false)).ToArray();
            Edit(()=>Doc.ReplaceLines([..Lines,..pasted]));picked.Clear();picked.UnionWith(pasted);
        }
        RefreshObjects();
    }

    private void FinishLine()
    {
        if(gesture.Count<2)return;
        var path=gesture.ToArray();gesture.Clear();regionDown=false;
        if(painter.Tool is Tool.Eraser or Tool.Blender or Tool.Smudge || painter.Current.Erase)Choose(Tool.Round);
        for(int i=0;i<path.Length;i++)
        {
            painter.Feed(new(){X=path[i].X,Y=path[i].Y,Pressure=1,Microseconds=i*10000L,Phase=i==0?Phase.Down:Phase.Move});
            if(figure!=ShapeKind.Ellipse || i==path.Length-1)painter.FinishVertex();
        }
        painter.Feed(new(){X=path[^1].X,Y=path[^1].Y,Phase=Phase.Up,Microseconds=path.Length*10000L});
        notice.Text=painter.Message;Flush();board.InvalidateVisual();
    }
    private void JoinEnds()
    {
        if(ends.Count!=2)return;
        var a=ends[0];var b=ends[1];
        var joined=PathEdit.Connect(a.Stroke,a.Start,b.Stroke,b.Start);
        var result=Lines.Where(l=>l!=b.Stroke || l==a.Stroke).Select(l=>l==a.Stroke?joined:l).ToArray();
        Edit(()=>Doc.ReplaceLines(result));ends.Clear();RefreshObjects();
    }

    private static void MeasureRestyle(SelfTest test)
    {
        var d=new Document(2048,1500);d.AddVector();
        var lines=Enumerable.Range(0,500).Select(i=>{
            int x=i%25*80+8,y=i/25*72+8;
            return new InkStroke(0,1,Enumerable.Range(0,56).Select(j=>new InkPoint(x+j,y+j*.5,5)).ToArray());
        }).ToArray();
        d.ReplaceLines(lines);
        var timer=System.Diagnostics.Stopwatch.StartNew();
        d.ReplaceLines(lines.Select(s=>s with{Color=0xff,Opacity=.75}).ToArray());
        var ms=timer.Elapsed.TotalMilliseconds;
        test.Check("Vec.Restyle",ms<1000 && d.Current.Strokes!.All(s=>s.Color==0xff) && (d.Current.Pixels[8*2048+8]&255)>0,
            $"500 strokes, {ms:F1} ms including raster cache update");
    }

    private void CheckObjects(SelfTest test)
    {
        Region("shapeTool");figure=ShapeKind.Rectangle;
        ObjectInput(new(25,15,4),Phase.Down);ObjectInput(new(98,69,4),Phase.Up);
        test.Check("Vec.Shape",Lines.Length==2 && Lines[^1].Points[0].Distance(Lines[^1].Points[^1])<1e-6,"rectangle is a brush stroke");
        Region("object");ObjectCommand(Key.A);ObjectCommand(Key.C);ObjectCommand(Key.V);
        test.Check("Vec.Objects",Lines.Length==4 && Selected.Length==2,"two selected pasted objects");
        ObjectCommand(Key.Delete);Doc.Undo();
        test.Check("Vec.Delete",Lines.Length==4,"undo selection deletion");
        Region("points");pointAction=0;
        ObjectInput(new(25,15,3),Phase.Down);ObjectInput(new(25,10,3),Phase.Up);
        test.Check("Vec.Anchor",Lines.Any(s=>s.Anchors?.Length>0),"dragging creates persistent editable knots");
        LeaveRegion();
    }
}
