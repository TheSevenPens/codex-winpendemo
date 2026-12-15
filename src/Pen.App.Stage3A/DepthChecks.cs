using Pen.Core;
using WinPenKit.Diagnostics;

namespace Pen.App.Stage2B;

internal sealed partial class PainterWindow
{
    private void PrepareDepth()
    {
        Doc.Select(Doc.Layers[^1]);
        while(Doc.Layers.Count(l=>l.Kind==LayerKind.Paint)<12)
        {
            Doc.Add();
            // Distinct translucent stripes give each layer content in the stroke area.
            for(int y=0;y<Doc.Height;y++)
                Array.Fill(Doc.Current.Pixels,0x20102010u,y*Doc.Width+y%16*12,Doc.Width-192);
        }
        var paint=Doc.Current;
        Doc.Select(Doc.Layers[1]);
        Doc.Wrap();
        Doc.AddMask();
        Doc.Wrap();
        Doc.Select(paint);
        Doc.SetBlend(BlendMode.Multiply);
        Doc.AddAdjustment(LayerKind.Invert);
        Doc.Select(paint);
    }

    private async Task CheckDepth(SelfTest test)
    {
        var start=Doc.Revision;
        var old=Doc.Current;
        Doc.Select(Doc.Layers[^1]);
        Doc.Add();
        const int x=2000,y=1500;
        void Mark(uint c,double diameter)
        {
            if(!Doc.Begin(c,1,false))throw new InvalidOperationException("Expected an editable target");
            Doc.Dab(x+.5,y+.5,diameter);
            Doc.Commit();
        }
        Mark(0x4040c0,120);
        var flats=Doc.Current;
        Doc.Wrap();
        var group=Doc.Current;
        Doc.Select(flats);
        Doc.Add();Doc.ToggleClip();Doc.SetBlend(BlendMode.Multiply);
        Mark(0x808080,180);
        bool shadow=Doc.Composite(x,y)==0xff202060;
        Doc.Add();Doc.ToggleClip();Doc.SetBlend(BlendMode.Screen);
        Mark(0x404040,40);
        bool lit=Doc.Composite(x,y)!=0xff202060;
        Doc.Select(group);Doc.SetOpacity(group,.8);Doc.AddMask();
        Mark(0,16);
        Doc.AddAdjustment(LayerKind.HueSaturation);
        Doc.SetAdjustment(new(Hue:120));
        RebuildLayers();
        Flush();
        await NextFrame();
        await NextFrame();
        test.Check("Depth.Workflow",shadow && lit && group.Mask![y*Doc.Width+x]==0 &&
            adjustmentPanel.Children.Count==3 && layerList.Rows.ContainsKey(group) &&
            Doc.Composite(x+24,y)!=Doc.Composite(x+62,y),
            "flats, clipped multiply and screen, group opacity, mask, HSL");
        SelectLayer(group);
        Target(true);
        test.Check("Depth.Target",Doc.PaintingMask && paintMask.IsEnabled && masks[group].Box.IsVisible,
            "selected group mask in the Layers panel");
        int edits=Doc.Revision-start;
        for(int i=0;i<edits;i++) Doc.Undo();
        Doc.Select(old);
        test.Check("Depth.Undo",!Doc.Layers.Contains(flats) && !Doc.Layers.Contains(group) && Doc.Current==old,
            "undo shading workflow");
    }
}
