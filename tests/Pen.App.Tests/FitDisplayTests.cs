using Avalonia.Headless.XUnit;
using Pen.App.Stage2B;

public class FitDisplayTests
{
    [Theory]
    [InlineData(64,64)]
    [InlineData(32,56)]
    public void BoxFilterAveragesEachChannelAndRespectsPartialRows(int width, int height)
    {
        var rng = new Random(42);
        var source = new int[width*height];
        for (int i = 0; i < source.Length; i++) source[i] = (int)rng.NextInt64(1L << 32);
        var result = new int[width*height/4];
        Board.Reduce(source, width, height, result);
        for (int y = 0; y < height; y += 2)
        for (int x = 0; x < width; x += 2)
        {
            int i = y*width+x;
            for (int shift = 0; shift < 32; shift += 8)
            {
                int Channel(int j) => (source[j] >> shift) & 255;
                int sum = Channel(i) + Channel(i+1) + Channel(i+width) + Channel(i+width+1);
                Assert.Equal((sum+2)/4, (result[(y/2)*(width/2)+x/2] >> shift) & 255);
            }
        }
    }

    [AvaloniaFact]
    public void FitReusesGroupedTilesAndZoomRestoresOriginals()
    {
        using var board = new Board();
        int[] pixels = new int[64*64];
        board.UpdateRegion(0,0,64,64,pixels,false);
        board.FinishUpdates();
        Assert.Equal(0,board.DisplayTileCount);
        foreach (int x in new[] { 0, 256, 512, 768, 1024 })
            board.UpdateRegion(x,0,64,64,pixels,true);
        board.FinishUpdates();
        board.View.Fit(1710,1588);
        Assert.Equal(2,board.DisplayTileCount);
        board.View.Set(0,0,.5,30,flipX:true);
        Assert.Equal(2,board.DisplayTileCount);
        board.View.Set(0,0,.51);
        Assert.Equal(5,board.DisplayTileCount);
        board.View.Set(0,0,2);
        Assert.Equal(5,board.DisplayTileCount);
        board.Dispose();
        Assert.Equal(0,board.DisplayTileCount);
        board.View.Set(0,0,.25);
        Assert.Equal(0,board.DisplayTileCount);
    }
}
