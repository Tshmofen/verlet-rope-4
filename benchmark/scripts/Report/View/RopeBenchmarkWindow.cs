using Godot;
using VerletRope4.Benchmark.Report.Styling;

namespace VerletRope4.Benchmark.Report.View;

/// <summary> One of the two windows: its panel, the box it draws in and the theme both of them are measured with. </summary>
public sealed class RopeBenchmarkWindow
{
    public RopeBenchmarkWindow(string name, string caption = null)
    {
        Style = RopeBenchmarkTheme.CreatePanelStyle();
        Theme = RopeBenchmarkTheme.CreateTheme(RopeBenchmarkTheme.DefaultFontSize);
        Box = new VBoxContainer { Name = "Window" };
        Panel = new PanelContainer { Name = name, Theme = Theme };

        if (caption != null)
        {
            Box.AddChild(RopeBenchmarkTheme.CreateCaption(caption));
        }

        Panel.AddThemeStyleboxOverride("panel", Style);
        Panel.AddChild(Box);
    }

    public PanelContainer Panel { get; }

    public VBoxContainer Box { get; }

    public StyleBoxFlat Style { get; }

    public Theme Theme { get; }

    public void Toggle()
    {
        Panel.Visible = !Panel.Visible;
    }

    public void Place(float left, int top)
    {
        Panel.Position = new Vector2(left, top);
        Panel.CallDeferred(Control.MethodName.ResetSize);
    }
}
