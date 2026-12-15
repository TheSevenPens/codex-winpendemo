using Pen.Core;

public class PagesTests
{
    [Fact]
    public void DC1HistoryIdentifiesTheSavedBranch()
    {
        var d=new Document(4,3);
        d.Rename(d.Current,"Saved");long saved=d.StateId;
        d.SetOpacity(d.Current,.5);d.Undo();Assert.Equal(saved,d.StateId);
        d.Undo();Assert.Equal(0,d.StateId);d.Redo();Assert.Equal(saved,d.StateId);
        d.Undo();d.SetOpacity(d.Current,.6);Assert.NotEqual(saved,d.StateId);
        Assert.Equal(0,d.RedoCount);
    }

    [Fact]
    public void DC2ClipboardHasOwnStrideAndCopiesPixels()
    {
        var d=new Document(9,5);d.Current.Pixels[20]=0xff445566;d.CopySelection();
        var e=new Document(5,3){Clipboard=d.Clipboard};
        d.Current.Pixels[20]=0;
        Assert.True(e.Paste());Assert.Equal(0xff445566u,e.Current.Pixels[12]);
        Assert.Equal(0,d.Count);e.Undo();Assert.Equal(3,e.Layers.Count);
    }

    [Fact]
    public void DC3PaperAndLimits()
    {
        Assert.Throws<ArgumentOutOfRangeException>(()=>new Document(16385,1));
        var d=new Document(3,1,paper:0xff993322);
        Assert.Equal(0xff993322u,d.Composite(2,0));Assert.Equal(0u,d.Composite(2,0,false));
        var buffer=new int[3];Assert.True(d.RenderTile(0,buffer));
        Assert.Equal(0xff223399u,(uint)buffer[2]);
        d.Add();var before=d.Memory;d.Trim();Assert.True(d.Memory<before);
    }
}
