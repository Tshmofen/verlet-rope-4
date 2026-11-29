using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using VerletRope4.Utility;

namespace VerletRope4.Benchmark;

/// <summary>  Runtime settings for <see cref="RopeBenchmarkRig"/> and <see cref="RopeBenchmarkHud"/>. </summary>
public partial class RopeBenchmarkSettings : CanvasLayer
{
    private const float LabelWidth = 120.0f;
    private const float NumberWidth = 80.0f;
    private const float Padding = 8.0f;
    private const float PanelWidth = 300.0f;
    private const int FallbackFontSize = 16;

    private readonly List<Action> _applyRows = [];
    private readonly List<Action> _restoreRows = [];

    private PanelContainer _panel;
    private ScrollContainer _scroll;
    private VBoxContainer _rows;
    private Button _applyButton;
    private Theme _theme;
    private Viewport _viewport;
    private RopeBenchmarkRig _rig;
    private RopeBenchmarkHud _hud;

    [Export] public NodePath RigPath { get; set; } = new("../Ropes");
    [Export] public NodePath HudPath { get; set; } = new("../Hud");

    public override void _Ready()
    {
        _rig = GetNodeOrNull<RopeBenchmarkRig>(RigPath);
        _hud = GetNodeOrNull<RopeBenchmarkHud>(HudPath);

        if (_rig == null)
        {
            GD.PushWarning($"`{Name}` found no `RopeBenchmarkRig` at `{RigPath}`, so there is nothing to configure.");
            return;
        }

        CreatePanel();
        BuildRows();
        CreateActions();

        _viewport = GetViewport();
        _viewport.SizeChanged += FitPanel;
        _panel.Resized += ReserveSpace;
        Callable.From(FitPanel).CallDeferred();

        if (NodeUtility.IsHeadless)
        {
            _panel.Visible = false;
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_panel == null || @event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.F1 })
        {
            return;
        }

        _panel.Visible = !_panel.Visible;
        ReserveSpace();

        // Hiding or showing the panel lays it out again, and that cost belongs to no window that gets reported.
        _hud?.RestartMeasurement();

        GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree()
    {
        if (_panel == null)
        {
            return;
        }

        _viewport.SizeChanged -= FitPanel;
        _panel.Resized -= ReserveSpace;

        if (_hud != null)
        {
            _hud.ReservedLeftWidth = 0.0f;
        }
    }

    #region Rows

    private void BuildRows()
    {
        AddSection("Field");
        AddInt(_rig, "Ropes", nameof(RopeBenchmarkRig.RopeCount), () => _rig.RopeCount, value => _rig.RopeCount = value);
        AddInt(_rig, "Columns", nameof(RopeBenchmarkRig.Columns), () => _rig.Columns, value => _rig.Columns = value);
        AddFloat(_rig, "Spacing", nameof(RopeBenchmarkRig.Spacing), () => _rig.Spacing, value => _rig.Spacing = value);
        AddFloat(_rig, "Anchors", nameof(RopeBenchmarkRig.AnchorHeight), () => _rig.AnchorHeight, value => _rig.AnchorHeight = value);
        AddFloat(_rig, "Gap", nameof(RopeBenchmarkRig.AnchorGap), () => _rig.AnchorGap, value => _rig.AnchorGap = value);

        AddSection("Rope");
        AddInt(_rig, "Particles", nameof(RopeBenchmarkRig.SimulationParticles), () => _rig.SimulationParticles, value => _rig.SimulationParticles = value);
        AddInt(_rig, "Preprocess", nameof(RopeBenchmarkRig.PreprocessIterations), () => _rig.PreprocessIterations, value => _rig.PreprocessIterations = value);
        AddFloat(_rig, "Length", nameof(RopeBenchmarkRig.RopeLength), () => _rig.RopeLength, value => _rig.RopeLength = value);
        AddInt(_rig, "Passes", nameof(RopeBenchmarkRig.StiffnessIterations), () => _rig.StiffnessIterations, value => _rig.StiffnessIterations = value);
        AddFloat(_rig, "Stiffness", nameof(RopeBenchmarkRig.Stiffness), () => _rig.Stiffness, value => _rig.Stiffness = value);
        AddFloat(_rig, "Damping", nameof(RopeBenchmarkRig.DampingFactor), () => _rig.DampingFactor, value => _rig.DampingFactor = value);
        AddChoice("Mesh", () => _rig.MeshType, value => _rig.MeshType = value);
        AddChoice("Render", () => _rig.RenderMode, value => _rig.RenderMode = value);

        AddSection("Collision");
        AddFlag("Self collide", () => _rig.IsSelfColliding, value => _rig.IsSelfColliding = value);
        AddFloat(_rig, "Radius", nameof(RopeBenchmarkRig.SelfCollisionRadius), () => _rig.SelfCollisionRadius, value => _rig.SelfCollisionRadius = value);
        AddChoice("Collision", () => _rig.CollisionBehavior, value => _rig.CollisionBehavior = value);
        AddChoice("Type", () => _rig.CollisionType, value => _rig.CollisionType = value);
        AddInt(_rig, "Max hits", nameof(RopeBenchmarkRig.MaxDynamicCollisions), () => _rig.MaxDynamicCollisions, value => _rig.MaxDynamicCollisions = value);
        AddInt(_rig, "Box count", nameof(RopeBenchmarkRig.DynamicBodyCount), () => _rig.DynamicBodyCount, value => _rig.DynamicBodyCount = value);
        AddFloat(_rig, "Box size", nameof(RopeBenchmarkRig.DynamicBodySize), () => _rig.DynamicBodySize, value => _rig.DynamicBodySize = value);

        if (_hud == null)
        {
            return;
        }

        AddSection("Measure");
        AddInt(_hud, "Warmup", nameof(RopeBenchmarkHud.WarmupWindows), () => _hud.WarmupWindows, value => _hud.WarmupWindows = value);
        AddInt(_hud, "Frames", nameof(RopeBenchmarkHud.SampleFrames), () => _hud.SampleFrames, value => _hud.SampleFrames = value);
    }

    private void AddSection(string title)
    {
        if (_rows.GetChildCount() > 0)
        {
            _rows.AddChild(new Control { CustomMinimumSize = new Vector2(0.0f, Padding) });
        }

        _rows.AddChild(new Label { Text = title });
    }

    private void AddRow(string label, Control control)
    {
        var row = new HBoxContainer();

        row.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(LabelWidth, 0.0f) });
        row.AddChild(control);
        _rows.AddChild(row);
    }

    private void AddInt(GodotObject source, string label, string property, Func<int> get, Action<int> set)
    {
        var spin = CreateNumber(source, label, property, get(), true);
        var initial = get();

        _applyRows.Add(() =>
        {
            var value = (int)spin.Value;

            if (value != get())
            {
                set(value);
            }
        });
        _restoreRows.Add(() => spin.SetValueNoSignal(initial));

        AddRow(label, spin);
    }

    private void AddFloat(GodotObject source, string label, string property, Func<float> get, Action<float> set)
    {
        var spin = CreateNumber(source, label, property, get(), false);
        var initial = get();

        _applyRows.Add(() =>
        {
            var value = (float)spin.Value;

            if (!Mathf.IsEqualApprox(value, get()))
            {
                set(value);
            }
        });
        _restoreRows.Add(() => spin.SetValueNoSignal(initial));

        AddRow(label, spin);
    }

    private void AddChoice<TEnum>(string label, Func<TEnum> get, Action<TEnum> set) where TEnum : struct, Enum
    {
        var names = Enum.GetNames<TEnum>();
        var values = Enum.GetValues<TEnum>();
        var initial = get();
        var options = new OptionButton { Name = label, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };

        for (var index = 0; index < names.Length; index++)
        {
            options.AddItem(names[index], index);
        }

        options.Select(Array.IndexOf(values, initial));
        options.ItemSelected += _ => Stage();

        _applyRows.Add(() =>
        {
            var value = values[options.GetSelectedId()];

            if (!EqualityComparer<TEnum>.Default.Equals(value, get()))
            {
                set(value);
            }
        });
        _restoreRows.Add(() => options.Select(Array.IndexOf(values, initial)));

        AddRow(label, options);
    }

    private void AddFlag(string label, Func<bool> get, Action<bool> set)
    {
        var initial = get();
        var box = new CheckBox { Name = label, ButtonPressed = initial };

        box.Toggled += _ => Stage();

        _applyRows.Add(() =>
        {
            if (box.ButtonPressed != get())
            {
                set(box.ButtonPressed);
            }
        });
        _restoreRows.Add(() => box.SetPressedNoSignal(initial));

        AddRow(label, box);
    }

    private SpinBox CreateNumber(GodotObject source, string label, string property, double value, bool isRounded)
    {
        var range = ReadRange(source, property, isRounded);
        var spin = new SpinBox
        {
            Name = label,
            CustomMinimumSize = new Vector2(NumberWidth, 0.0f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Rounded = isRounded,
            MinValue = range.Min,
            MaxValue = range.Max,
            Step = range.Step
        };

        spin.SetValueNoSignal(value);
        spin.ValueChanged += _ => Stage();

        return spin;
    }

    #endregion

    #region Actions

    private void CreateActions()
    {
        _applyButton = new Button { Name = "Apply", Text = "Apply", Disabled = true };
        _applyButton.Pressed += ApplySettings;
        _rows.AddChild(_applyButton);
        _rows.AddChild(new HSeparator());

        var actions = new HBoxContainer { Name = "Actions" };
        actions.AddChild(CreateAction("Rebuild", () => _rig.Regenerate()));
        actions.AddChild(CreateAction("Reset", ResetSettings));
        actions.AddChild(CreateAction("Copy", CopyReport));
        _rows.AddChild(actions);

        _rows.AddChild(new HSeparator());
        _rows.AddChild(CreateAction("Quit", () => GetTree().Quit()));
        _rows.AddChild(new Label { Text = "F1 hides this panel" });
    }

    private void Stage()
    {
        _applyButton.Disabled = false;
    }

    /// <summary> Writes the staged controls to their nodes, which rebuilds the field once for the whole batch. </summary>
    private void ApplySettings()
    {
        foreach (var row in _applyRows)
        {
            row();
        }

        _applyButton.Disabled = true;
        _hud?.RestartMeasurement();
    }

    private void ResetSettings()
    {
        foreach (var row in _restoreRows)
        {
            row();
        }

        ApplySettings();
        _rig.Regenerate();
    }

    private void CopyReport()
    {
        if (_hud != null && !string.IsNullOrEmpty(_hud.LastReport))
        {
            DisplayServer.ClipboardSet(_hud.LastReport);
        }
    }

    private static Button CreateAction(string text, Action action)
    {
        var button = new Button { Name = text, Text = text, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        button.Pressed += action;

        return button;
    }

    #endregion

    #region Panel

    private void CreatePanel()
    {
        var style = RopeBenchmarkFormat.CreatePanelStyle();
        style.ContentMarginLeft = Padding;
        style.ContentMarginRight = Padding;
        style.ContentMarginTop = Padding;
        style.ContentMarginBottom = Padding;

        _theme = new Theme { DefaultFontSize = FallbackFontSize };
        _rows = new VBoxContainer { Name = "Rows" };
        _scroll = new ScrollContainer
        {
            Name = "Scroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto
        };
        _scroll.AddChild(_rows);

        _panel = new PanelContainer { Name = "Panel", Theme = _theme, CustomMinimumSize = new Vector2(PanelWidth, 0.0f) };
        _panel.AddThemeStyleboxOverride("panel", style);
        _panel.AddChild(_scroll);
        AddChild(_panel);
    }

    private void FitPanel()
    {
        var viewportSize = GetViewport().GetVisibleRect().Size;
        var fontSize = _hud?.FontSize ?? FallbackFontSize;
        var referenceWidth = _hud?.ReferenceWidth ?? (int)viewportSize.X;

        _theme.DefaultFontSize = RopeBenchmarkFormat.ScaleFontSize(fontSize, referenceWidth, viewportSize);
        _panel.Position = new Vector2(RopeBenchmarkFormat.Margin, RopeBenchmarkFormat.Margin);

        // A scroll container has no height of its own in the direction it scrolls, so it is given the shorter of the rows
        // and the window, which is when it scrolls rather than drawing the last rows past the edge.
        var available = Mathf.Max(0.0f, viewportSize.Y - (2 * RopeBenchmarkFormat.Margin) - (2 * Padding));
        var content = _rows.GetCombinedMinimumSize().Y;
        _scroll.CustomMinimumSize = new Vector2(0.0f, Mathf.Min(content, available));

        ReserveSpace();
    }

    /// <summary> Keeps the report clear of the panel, which centres itself in the window instead of knowing about it. </summary>
    private void ReserveSpace()
    {
        if (_hud == null)
        {
            return;
        }

        _hud.ReservedLeftWidth = _panel.Visible ? Mathf.Max(PanelWidth, _panel.Size.X) + RopeBenchmarkFormat.Margin : 0.0f;
    }

    #endregion

    #region Utility

    private static (double Min, double Max, double Step) ReadRange(GodotObject source, string property, bool isRounded)
    {
        var fallbackStep = isRounded ? 1.0 : 0.01;

        foreach (var info in source.GetPropertyList())
        {
            if (!string.Equals(info["name"].AsString(), property, StringComparison.Ordinal))
            {
                continue;
            }

            var parts = info["hint_string"].AsString().Split(',', StringSplitOptions.TrimEntries);

            if (parts.Length < 2
                || !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var min)
                || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var max))
            {
                continue;
            }

            var step = parts.Length > 2 && double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : fallbackStep;

            return (min, max, step);
        }

        return (0.0, 1000000.0, fallbackStep);
    }

    #endregion
}
