using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Pen.Controls;

public class ColorValueEditorTests
{
    private sealed class Host : IDisposable
    {
        public readonly Window Window;
        public readonly ColorValueEditor Row;
        public readonly TextBox Input;
        public readonly Button Other = new() { Content = "Swap", Width = 60 };
        public readonly List<uint> Commits = [], Cancels = [];
        public Color Swatch => ((SolidColorBrush)((Border)Row.Children[0]).Background!).Color;

        public Host()
        {
            Row = new ColorValueEditor(0x302010, Other);
            Row.Committed += Commits.Add;
            Row.Canceled += Cancels.Add;
            Window = new Window { Width = 210, Height = 50, Content = Row, FontSize = 12 };
            Window.Show();
            Window.UpdateLayout();
            Input = Row.GetVisualDescendants().OfType<TextBox>().Single();
        }

        public void Type(string text)
        {
            Input.Focus();
            Input.SelectAll();
            Window.KeyTextInput(text);
        }

        public void Key(PhysicalKey key)
        {
            Window.KeyPressQwerty(key, RawInputModifiers.None);
            Window.KeyReleaseQwerty(key, RawInputModifiers.None);
        }

        public void Dispose() => Window.Close();
    }

    [AvaloniaFact]
    public void PreviewIsLocalUntilEnter()
    {
        using var h = new Host();
        Assert.Equal("#102030", h.Input.Text);
        h.Type("#f80");
        Assert.Equal(Color.FromRgb(255, 136, 0), h.Swatch);
        Assert.Equal(0x302010u, h.Row.Value);
        Assert.Empty(h.Commits);
        h.Key(PhysicalKey.Enter);
        Assert.False(h.Input.IsFocused);
        Assert.Equal("#FF8800", h.Input.Text);
        Assert.Equal(0x0088ffu, h.Row.Value);
        Assert.Equal(new[] { 0x0088ffu }, h.Commits);
        Assert.Empty(h.Cancels);
    }

    [AvaloniaFact]
    public void InvalidAndIncompleteInputRestoreTheBaseline()
    {
        using var h = new Host();
        foreach (var text in new[] { "#12", "#12XY56", "red", "123456", "#000000FF", "#12345" })
        {
            h.Type(text);
            h.Other.Focus();
            Assert.Equal("#102030", h.Input.Text);
            Assert.Equal(Color.FromRgb(16, 32, 48), h.Swatch);
        }
        Assert.Empty(h.Commits);
        Assert.Equal(6, h.Cancels.Count);
    }

    [AvaloniaFact]
    public void FocusLossCommitsOnceAndEscapeCancels()
    {
        using var h = new Host();
        h.Type("#01aBff");
        h.Other.Focus();
        Assert.Equal("#01ABFF", h.Input.Text);
        h.Type("#01abff");
        h.Key(PhysicalKey.Enter);
        h.Type("#000");
        h.Key(PhysicalKey.Escape);
        Assert.Equal("#01ABFF", h.Input.Text);
        Assert.Equal(new[] { 0xffab01u }, h.Commits);
        Assert.Equal(h.Commits, h.Cancels);
    }

    [AvaloniaFact]
    public void SilentRefreshSupersedesDraftAndFitsNarrowRow()
    {
        using var h = new Host();
        h.Type("#fff");
        h.Row.Value = 0x123456;
        h.Other.Focus();
        Assert.Equal("#563412", h.Input.Text);
        Assert.Equal(Color.FromRgb(86, 52, 18), h.Swatch);
        Assert.False(h.Row.IsEditing);
        Assert.Empty(h.Commits);
        Assert.Empty(h.Cancels);
        Assert.Equal(29, h.Row.Bounds.Height);
        Assert.True(h.Input.Bounds.Right <= h.Row.Bounds.Width);
        Assert.Equal("Foreground color", AutomationProperties.GetName(h.Input));
        Assert.Throws<ArgumentOutOfRangeException>(() => h.Row.Value = 0x1000000);
    }
}
