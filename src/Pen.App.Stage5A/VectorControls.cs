using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using Pen.Controls;
using Pen.Core;
using Pen.Interaction;
using WinPenKit.Diagnostics;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private readonly StackPanel vectorOptions=new(){Spacing=3,IsVisible=false};
    private static readonly string[] vectorCommands=["addVector","reference","raster"];
    private void RegisterVectorMenu(MenuItem layer)
    {
        Register("addVector","New vector layer","",()=>{
            if(Fits(Doc.Width,Doc.Height,1))Edit(Doc.AddVector);else notice.Text="Insufficient memory.";
        });
        Register("reference","Toggle reference layer","",()=>Edit(Doc.ToggleReference));
        Register("raster","Rasterize","",()=>Edit(Doc.Rasterize));
        foreach(var id in vectorCommands)layer.Items.Add(CommandItem(id));
        layerActions.Children.Add(Icon("◇+","addVector"));
    }
    private static ComboBox Choices(string[] labels,int selected,Action<int> set)
    {
        var list=new ComboBox{ItemsSource=labels,SelectedIndex=selected,Width=211,Height=27,MinHeight=0,Padding=new(7,2)};
        list.SelectionChanged+=(_,_)=>{if(list.SelectedIndex>=0)set(list.SelectedIndex);};
        return list;
    }
    private ToolButton[] wetButtons=[];
    private void SetupVectors(MenuItem view)
    {
        board.Vectors=painter;
        var file=Path.Combine(StorageRoot,"paths.txt");
        int prefs=0;
        if(!testing && File.Exists(file))int.TryParse(File.ReadAllText(file),out prefs);
        board.Paths=(prefs&1)!=0;board.AllPaths=(prefs&2)!=0;board.InkColor=(prefs>>2)&3;
        void Remember()
        {
            board.InvalidateVisual();
            if(testing)return;
            try{Directory.CreateDirectory(StorageRoot);File.WriteAllText(file,((board.Paths?1:0)+(board.AllPaths?2:0)+board.InkColor*4).ToString());}
            catch(IOException ex){notice.Text=ex.Message;}
        }
        var paths=new MenuItem{Header="Show vector paths",ToggleType=MenuItemToggleType.CheckBox,IsChecked=board.Paths};
        paths.Click+=(_,_)=>{board.Paths=paths.IsChecked;Remember();};view.Items.Add(paths);
        var all=new MenuItem{Header="Paths on all visible layers",ToggleType=MenuItemToggleType.CheckBox,IsChecked=board.AllPaths};
        all.Click+=(_,_)=>{board.AllPaths=all.IsChecked;Remember();};view.Items.Add(all);
        var color=new MenuItem{Header="Path color"};
        foreach(var (name,index) in new[]{("Blue",0),("Orange",1),("Pink",2),("Green",3)})
            color.Items.Add(Item(name,()=>{board.InkColor=index;Remember();}));
        view.Items.Add(color);
        vectorOptions.Children.Add(new TextBlock{Text="VECTOR ERASER",FontSize=12,FontWeight=FontWeight.SemiBold});
        var scope=Choices(["Current layer","With references","All vector layers"],0,i=>painter.Scope=(EraseScope)i);
        scope.IsVisible=false;
        vectorOptions.Children.Add(Choices(["Whole line","Up to intersection","Touched part only"],0,i=>{painter.Mode=(EraseMode)i;scope.IsVisible=i==1;}));
        vectorOptions.Children.Add(scope);
        options.Children.Add(vectorOptions);
        wetButtons=brushTypes.GetVisualDescendants().OfType<ToolButton>().Where(b=>b.Id is "smudge" or "blender").ToArray();
#if STAGE5B
        SetupObjects();
#endif
        UpdateVectors();
    }
    private void UpdateVectors()
    {
        if(board.Vectors==null)return;
        bool vector=Doc.Current.Vector && !Doc.PaintingMask;
        vectorOptions.IsVisible=vector;
        foreach(var button in wetButtons)if(button.IsEnabled==vector)
        {
            button.IsEnabled=!vector;ToolTip.SetTip(button,vector?"Requires a pixel layer":button.Id);
        }
        if(vector && painter.Tool is Tool.Smudge or Tool.Blender)Choose(Tool.Round);
        if(board.Paths || vector)board.InvalidateVisual();
    }

    private static void MeasureVectorErase(SelfTest test)
    {
        // Report the release work separately. Sampling the cursor is not erasure.
        var d=new Document(2048,1536);d.AddVector();
        var scene=Enumerable.Range(0,2000).Select(i=>{
            int x=i%50*40+10,y=i/50*36+10;
            return new InkStroke(0,1,Enumerable.Range(0,21).Select(j=>new InkPoint(x+j,y,3)).ToArray());
        }).ToArray();
        void Trial(string name,InkStroke[] strokes,InkPoint[] swipe,EraseMode mode)
        {
            d.ReplaceLines(strokes);
            int count=d.Count;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            bool cut=d.EraseLines(swipe,mode,EraseScope.Current);
            var ms=timer.Elapsed.TotalMilliseconds;
            test.Check("Vec."+name,cut && d.Count==count+1 && ms<150,$"{strokes.Length} strokes, {swipe.Length} samples, release work {ms:F2} ms");
        }
        Trial("Dense",scene,[new(17,0,4),new(17,1535,4)],EraseMode.WholeLine);
        var thick=new InkStroke(0,1,Enumerable.Range(0,190).Select(i=>new InkPoint(i*10+60,768,180)).ToArray());
        Trial("Thick",[thick],Enumerable.Range(0,120).Select(j=>new InkPoint(940,709+j,20)).ToArray(),EraseMode.Touched);
    }

    private async Task CheckVectors(SelfTest test)
    {
        var page=new Page("Vector test",new Document(210,110),new());InsertPage(page);
        registry["addVector"].Run();Choose(Tool.Round);
        void Swipe(bool erase)
        {
            painter.Feed(new(){X=20,Y=50,Phase=Phase.Down,Pressure=1,Eraser=erase});
            painter.Feed(new(){X=190,Y=50,Phase=Phase.Move,Pressure=1,Eraser=erase});
            painter.Feed(new(){X=190,Y=50,Phase=Phase.Up,Eraser=erase});
            Flush();
        }
        Swipe(false);
        test.Check("Vec.Paint",Doc.Current.Strokes?.Length==1 && Doc.Current.Pixels[50*210+80]!=0,"brush draws editable ink");
        Swipe(true);
        test.Check("Vec.Erase",Doc.Current.Strokes?.Length==0 && painter.Tool==Tool.Round,"eraser end removes a path");
        Doc.Undo();registry["raster"].Run();Doc.Undo();
        test.Check("Vec.Raster",Doc.Current.Strokes?.Length==1,"rasterization undo");
#if STAGE5B
        CheckObjects(test);
#endif
        page.Saved=Doc.StateId;await ClosePage(page);
    }
}

internal sealed partial class Board
{
    public Painter? Vectors;
    public bool Paths,AllPaths;
    public int InkColor;
    private static readonly IBrush[] colors=[Brushes.DodgerBlue,Brushes.Orange,Brushes.DeepPink,Brushes.LimeGreen];
    private void DrawVectors(DrawingContext dc)
    {
        if(Vectors==null)return;
        var d=Vectors.Document;
        void Draw(IReadOnlyList<InkPoint> points,IBrush color,bool anchors)
        {
            var pen=new Avalonia.Media.Pen(color,1);
            Point? prev=null,last=null;
            foreach(var p in points)
            {
                var v=Project(p.X,p.Y);
                if(prev is {} a)dc.DrawLine(pen,a,v);
                if(anchors && View.Zoom>=.75 && (last==null || double.Hypot(last.Value.X-v.X,last.Value.Y-v.Y)>15))
                {dc.DrawRectangle(Brushes.White,pen,new Rect(v.X-2,v.Y-2,4,4));last=v;}
                prev=v;
            }
        }
        if(Paths)foreach(var l in d.Layers)
            if(l.IsVisible && l.Strokes!=null && (AllPaths || l==d.Current))
                foreach(var s in l.Strokes)Draw(s.Points,colors[InkColor],true);
        if(Vectors.Swipe.Count!=0)Draw(Vectors.Swipe,Brushes.OrangeRed,false);
#if STAGE5B
        DrawObjectOverlay(dc);
#endif
    }
}
