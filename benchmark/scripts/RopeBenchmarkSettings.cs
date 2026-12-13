using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using VerletRope4.Utility;

namespace VerletRope4.Benchmark;

/// <summary>  Runtime settings for <see cref="RopeBenchmarkRig"/> and <see cref="RopeBenchmarkHud"/>. </summary>
public partial class RopeBenchmarkSettings : CanvasLayer
{
    private static readonly string[] FlagStates = ["normal", "hover", "pressed", "focus"];

    private readonly List<(Action Apply, Action Restore)> _rows = [];
    private readonly List<Control> _spacers = [];
    private readonly List<Label> _rowLabels = [];
    private readonly List<StyleBox> _inputStyles = [];
    private readonly List<Button> _flagFields = [];

    private PanelContainer _panel;
    private StyleBoxFlat _panelStyle;
    private VBoxContainer _window;
    private GridContainer _grid;
    private Button _applyButton;
    private Theme _theme;
    private Viewport _viewport;
    private RopeBenchmarkRig _rig;
    private RopeBenchmarkHud _hud;
    private RopeBenchmarkSweep _sweep;

    [Export] public NodePath RigPath { get; set; } = new("../Ropes");
    [Export] public NodePath HudPath { get; set; } = new("../Hud");
    [Export] public NodePath SweepPath { get; set; } = new("../Sweep");

    public override void _Ready()
    {
        _rig = GetNodeOrNull<RopeBenchmarkRig>(RigPath);
        _hud = GetNodeOrNull<RopeBenchmarkHud>(HudPath);
        _sweep = GetNodeOrNull<RopeBenchmarkSweep>(SweepPath);

        if (_rig == null)
        {
            GD.PushWarning($"`{Name}` found no `RopeBenchmarkRig` at `{RigPath}`, so there is nothing to configure.");
            return;
        }

        CreatePanel();
        BuildRows();
        CreateActions();

        _viewport = GetViewport();

        if (NodeUtility.IsHeadless)
        {
            _panel.Visible = false;
        }

        _viewport.SizeChanged += FitPanel;
        FitPanel();
    }

    public override void _Input(InputEvent @event)
    {
        if (_panel == null || @event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.F1 })
        {
            return;
        }

        _panel.Visible = !_panel.Visible;
        GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree()
    {
        if (_panel == null)
        {
            return;
        }

        _viewport.SizeChanged -= FitPanel;
    }

    #region Rows

    private void BuildRows()
    {
        AddSection("Field");
        AddInt(_rig, "Ropes", nameof(RopeBenchmarkRig.RopeCount), () => _rig.RopeCount, value => _rig.RopeCount = value);
        AddFloat(_rig, "Width", nameof(RopeBenchmarkRig.FieldWidth), () => _rig.FieldWidth, value => _rig.FieldWidth = value);
        AddFloat(_rig, "Depth", nameof(RopeBenchmarkRig.FieldDepth), () => _rig.FieldDepth, value => _rig.FieldDepth = value);
        AddFloat(_rig, "Padding", nameof(RopeBenchmarkRig.FieldPadding), () => _rig.FieldPadding, value => _rig.FieldPadding = value);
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
        AddInt(_hud, "Repeats", nameof(RopeBenchmarkHud.Repeats), () => _hud.Repeats, value => _hud.Repeats = value);
        AddFlag("Profiling", () => _hud.IsProfiling, value => _hud.IsProfiling = value);
    }

    private void AddSection(string title)
    {
        if (_grid.GetChildCount() > 0)
        {
            var spacer = new Control();
            _spacers.Add(spacer);
            _grid.AddChild(spacer);
            _grid.AddChild(new Control());
        }

        _grid.AddChild(RopeBenchmarkFormat.CreateSectionTitle(title));
        _grid.AddChild(new Control());
    }

    private void AddRow(string label, Control control)
    {
        var title = new Label { Text = label, VerticalAlignment = VerticalAlignment.Center };
        _rowLabels.Add(title);
        _grid.AddChild(title);
        _grid.AddChild(control);
    }

    private void AddInt(Node source, string label, string property, Func<int> get, Action<int> set)
    {
        var spin = CreateNumber(source, label, property, get(), true);
        var initial = get();

        void Apply()
        {
            var value = (int)spin.Value;
            if (value != get())
            {
                set(value);
            }
        }

        void Restore()
        {
            spin.SetValueNoSignal(initial);
        }

        _rows.Add((Apply, Restore));
        AddRow(label, spin);
    }

    private void AddFloat(Node source, string label, string property, Func<float> get, Action<float> set)
    {
        var spin = CreateNumber(source, label, property, get(), false);
        var initial = get();

        void Apply()
        {
            var value = (float)spin.Value;
            if (!Mathf.IsEqualApprox(value, get()))
            {
                set(value);
            }
        }

        void Restore()
        {
            spin.SetValueNoSignal(initial);
        }

        _rows.Add((Apply, Restore));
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

        void Apply()
        {
            var value = values[options.GetSelectedId()];
            if (!EqualityComparer<TEnum>.Default.Equals(value, get()))
            {
                set(value);
            }
        }

        void Restore()
        {
            options.Select(Array.IndexOf(values, initial));
        }

        _rows.Add((Apply, Restore));
        AddRow(label, options);
    }

    private void AddFlag(string label, Func<bool> get, Action<bool> set)
    {
        var initial = get();
        var field = new Button
        {
            Name = label,
            ToggleMode = true,
            Alignment = HorizontalAlignment.Left,
            ButtonPressed = initial,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };

        _flagFields.Add(field);
        UpdateFlagText(field);

        foreach (var state in FlagStates)
        {
            var style = (StyleBox)field.GetThemeStylebox(state).Duplicate();
            _inputStyles.Add(style);
            field.AddThemeStyleboxOverride(state, style);
        }

        field.Toggled += _ =>
        {
            UpdateFlagText(field);
            Stage();
        };

        void Apply()
        {
            if (field.ButtonPressed != get())
            {
                set(field.ButtonPressed);
            }
        }

        void Restore()
        {
            field.SetPressedNoSignal(initial);
            UpdateFlagText(field);
        }

        _rows.Add((Apply, Restore));
        AddRow(label, field);
    }

    private static void UpdateFlagText(Button field)
    {
        field.Text = field.ButtonPressed ? "On" : "Off";
    }

    private SpinBox CreateNumber(Node source, string label, string property, double value, bool isRounded)
    {
        var range = ReadRange(source, property, isRounded);
        var inputStyle = RopeBenchmarkFormat.CreateInputStyle();
        var spin = new SpinBox
        {
            Name = label,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Rounded = isRounded,
            MinValue = range.Min,
            MaxValue = range.Max,
            Step = range.Step
        };

        _inputStyles.Add(inputStyle);
        spin.GetLineEdit().AddThemeStyleboxOverride("normal", inputStyle);
        spin.GetLineEdit().AddThemeStyleboxOverride("focus", inputStyle);
        spin.SetValueNoSignal(value);
        spin.ValueChanged += _ => Stage();

        // A typed number only reaches the value when the field is committed, so the row is staged on the keystroke too.
        spin.GetLineEdit().TextChanged += _ => Stage();

        return spin;
    }

    #endregion

    #region Actions

    private void CreateActions()
    {
        var footer = new VBoxContainer { Name = "Footer" };
        var actions = new HBoxContainer { Name = "Actions" };
        var keys = new HBoxContainer { Name = "Keys" };

        _applyButton = new Button
        {
            Name = "Apply",
            Text = "Apply",
            Disabled = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _applyButton.Pressed += ApplySettings;

        actions.AddChild(CreateAction("Rebuild", () => _rig.Regenerate()));
        actions.AddChild(CreateAction("Default", RestoreDefaults));
        actions.AddChild(CreateAction("Sweep", StartSweep));

        keys.AddChild(RopeBenchmarkFormat.CreateHint("F1 settings | F2 report"));
        keys.AddChild(CreateAction("Quit", () => GetTree().Quit(), false));

        footer.AddChild(new HSeparator());
        footer.AddChild(_applyButton);
        footer.AddChild(actions);
        footer.AddChild(keys);
        _window.AddChild(footer);
    }

    private void Stage()
    {
        _applyButton.Disabled = false;
    }

    private void ApplySettings()
    {
        foreach (var row in _rows)
        {
            row.Apply();
        }

        _applyButton.Disabled = true;
        _hud?.RestartMeasurement();
    }

    private void RestoreDefaults()
    {
        foreach (var row in _rows)
        {
            row.Restore();
        }

        ApplySettings();
    }

    private void StartSweep()
    {
        if (_sweep == null)
        {
            GD.PushWarning($"`{Name}` found no `RopeBenchmarkSweep` at `{SweepPath}`, so there is nothing to sweep.");

            return;
        }

        _sweep.StartSweep();
    }

    private static Button CreateAction(string text, Action action, bool isExpanding = true)
    {
        var button = new Button { Name = text, Text = text };

        if (isExpanding)
        {
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }

        button.Pressed += action;

        return button;
    }

    #endregion

    #region Panel

    private void CreatePanel()
    {
        var scroll = new ScrollContainer
        {
            Name = "Scroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };

        _theme = RopeBenchmarkFormat.CreateTheme(RopeBenchmarkFormat.DefaultFontSize);
        _grid = new GridContainer { Name = "Rows", Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _window = new VBoxContainer { Name = "Window" };
        _panelStyle = RopeBenchmarkFormat.CreatePanelStyle();
        _panel = new PanelContainer { Name = "Panel", Theme = _theme };

        scroll.AddChild(_grid);
        _window.AddChild(RopeBenchmarkFormat.CreateCaption("Settings"));
        _window.AddChild(scroll);
        _panel.AddThemeStyleboxOverride("panel", _panelStyle);
        _panel.AddChild(_window);
        _panel.MinimumSizeChanged += _panel.ResetSize;
        AddChild(_panel);
    }

    private void FitPanel()
    {
        var viewportSize = _viewport.GetVisibleRect().Size;
        var (fontSize, margin, padding) = RopeBenchmarkFormat.MeasureWindow(
            _hud?.FontSize ?? RopeBenchmarkFormat.DefaultFontSize, _hud?.ReferenceWidth ?? (int)viewportSize.X, viewportSize
        );
        var settingsWidth = RopeBenchmarkFormat.SettingsWidth(fontSize, padding);
        var (left, _) = RopeBenchmarkFormat.WindowLefts(
            settingsWidth, RopeBenchmarkFormat.ReportWidth(fontSize, padding), margin, viewportSize
        );

        _theme.DefaultFontSize = fontSize;
        _panelStyle.SetContentMarginAll(padding);
        _panel.Position = new Vector2(left, margin);
        _panel.CustomMinimumSize = new Vector2(settingsWidth, RopeBenchmarkFormat.WindowHeight(viewportSize, margin));
        _grid.AddThemeConstantOverride("h_separation", padding);
        _grid.AddThemeConstantOverride("v_separation", padding / 2);

        var labelWidth = new Vector2(RopeBenchmarkFormat.RowLabelWidth(fontSize), 0.0f);

        foreach (var label in _rowLabels)
        {
            label.CustomMinimumSize = labelWidth;
        }

        foreach (var spacer in _spacers)
        {
            spacer.CustomMinimumSize = new Vector2(0.0f, 2 * padding);
        }

        foreach (var inputStyle in _inputStyles)
        {
            inputStyle.SetContentMarginAll(padding);
        }

        var inputHeight = RopeBenchmarkFormat.ControlHeight(fontSize, padding);
        foreach (var field in _flagFields)
        {
            field.CustomMinimumSize = new Vector2(0.0f, inputHeight);
        }
    }

    #endregion

    #region Utility

    private static (double Min, double Max, double Step) ReadRange(Node source, string property, bool isRounded)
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

        GD.PushWarning($"`{source.Name}` exports no `Range` hint for `{property}`, so its row falls back to a range of 0 to 1000000.");

        return (0.0, 1000000.0, fallbackStep);
    }

    #endregion
}
