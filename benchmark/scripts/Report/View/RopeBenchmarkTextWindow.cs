using Godot;
using System.Collections.Generic;
using System.Linq;
using VerletRope4.Benchmark.Report.Styling;

namespace VerletRope4.Benchmark.Report.View;

/// <summary> The text, copy button, feedback and fitted box shared by the live report and the results table. </summary>
internal sealed class RopeBenchmarkTextWindow
{
    private const double CopiedFeedbackSeconds = 1.0;
    private const string CopyText = "Copy";
    private const string CopiedText = "Copied";

    private readonly Viewport _viewport;
    private readonly RopeBenchmarkWindow _panel;
    private readonly RichTextLabel _label;
    private readonly HBoxContainer _actions;
    private readonly Button _copyButton;
    private readonly List<Button> _actionButtons = [];
    private readonly bool _hasCaption;
    private double _copiedSeconds;
    private RopeBenchmarkTheme.WindowLayout _layout;

    public RopeBenchmarkTextWindow(Node owner, string name, string caption, string copyTooltip)
    {
        _viewport = owner.GetViewport();
        _panel = new RopeBenchmarkWindow(name, caption);
        _hasCaption = caption != null;
        _label = RopeBenchmarkTheme.CreateLabel();
        _copyButton = new Button
        {
            Name = "Copy",
            Text = CopyText,
            Disabled = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = copyTooltip
        };

        _copyButton.Pressed += Copy;
        _actionButtons.Add(_copyButton);
        _panel.Box.AddChild(_label);
        _actions = caption != null ? new HBoxContainer { Name = "Actions" } : null;

        if (_actions != null)
        {
            _actions.AddChild(_copyButton);
            _panel.Box.AddChild(_actions);
        }
        else
        {
            _panel.Box.AddChild(_copyButton);
        }

        owner.AddChild(_panel.Panel);
    }

    public string LastReport { get; private set; }

    public bool Visible
    {
        get => _panel.Panel.Visible;
        set => _panel.Panel.Visible = value;
    }

    public void SetCaption(string caption)
    {
        _panel.Caption.Text = caption;
    }

    public void AddAction(Button button)
    {
        _actions.AddChild(button);
        _actionButtons.Add(button);
    }

    public void Show(List<(string Plain, string Rich)> lines)
    {
        LastReport = string.Join("\n", lines.Select(line => line.Plain));
        _copyButton.Disabled = false;
        SetText(lines);
    }

    public void ShowPlaceholder(List<(string Plain, string Rich)> lines)
    {
        _copyButton.Disabled = true;
        SetText(lines);
    }

    public void Fit(int fontSize, int referenceWidth)
    {
        ApplyLayout(RopeBenchmarkTheme.MeasureLayout(fontSize, referenceWidth, _viewport.GetVisibleRect().Size));
    }

    public void ApplyLayout(RopeBenchmarkTheme.WindowLayout layout)
    {
        _layout = layout;
        FitWindow();
    }

    public void UpdateCopyFeedback(double delta)
    {
        if (_copiedSeconds <= 0.0)
        {
            return;
        }

        _copiedSeconds -= delta;
        if (_copiedSeconds <= 0.0)
        {
            _copyButton.Text = CopyText;
        }
    }

    private void SetText(List<(string Plain, string Rich)> lines)
    {
        _label.Text = string.Join("\n", lines.Select(line => line.Rich));
        _copyButton.Text = CopyText;
        _copiedSeconds = 0.0;
        Callable.From(FitWindow).CallDeferred();
    }

    private void FitWindow()
    {
        RopeBenchmarkTheme.FitReport(_label, _panel.Style, _layout, _viewport.GetVisibleRect().Size, _hasCaption);
        _panel.Theme.DefaultFontSize = _layout.FontSize;
        _panel.Box.AddThemeConstantOverride("separation", RopeBenchmarkTheme.RowGap(_layout.Padding));
        _actions?.AddThemeConstantOverride("separation", RopeBenchmarkTheme.RowGap(_layout.Padding));
        var buttonHeight = RopeBenchmarkTheme.ControlHeight(_layout.FontSize, _layout.Padding);

        foreach (var button in _actionButtons)
        {
            button.CustomMinimumSize = new Vector2(0.0f, buttonHeight);
        }

        _panel.Place(_layout.ReportLeft, _layout.LayoutMargin);
    }

    private void Copy()
    {
        if (string.IsNullOrEmpty(LastReport))
        {
            return;
        }

        DisplayServer.ClipboardSet(LastReport);
        _copyButton.Text = CopiedText;
        _copiedSeconds = CopiedFeedbackSeconds;
    }
}
