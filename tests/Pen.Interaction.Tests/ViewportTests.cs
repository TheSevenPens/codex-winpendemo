using Pen.Interaction;

public class ViewportTests
{
    [Theory]
    [InlineData(1,641)]
    [InlineData(1.25,802)]
    [InlineData(1.5,962)]
    [InlineData(2,1282)]
    [InlineData(2.25,1443)]
    [InlineData(3,1923)]
    public void D3_WS3_WS4(double scale,int width)
    {
        var view = new Viewport(641,500,scale);
        Assert.Equal(width,view.PixelWidth);
        Assert.Equal(500*scale,view.PixelHeight);
        var (x,y) = view.Local(-450.75,422.125,-800,100,307/scale,301/scale);
        Assert.Equal(42.25,x,9);
        Assert.Equal(21.125,y,9);
    }
}
