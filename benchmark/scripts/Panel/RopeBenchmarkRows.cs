using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using VerletRope4.Benchmark.Report.Styling;

namespace VerletRope4.Benchmark.Panel;

/// <summary> The settings grid: one row per editable setting, which holds a staged value until Apply writes it. </summary>
public sealed class RopeBenchmarkRows(GridContainer grid, Action onStaged)
{
    private const int SectionGap = 2;
    private static readonly string[] FlagStates = ["normal", "hover", "pressed", "focus"];

    private readonly List<(Func<bool> Apply, Func<bool> Restore, bool AffectsMeasurement)> _rows = [];
    private readonly List<Control> _spacers = [];
    private readonly List<Label> _rowLabels = [];
    private readonly List<StyleBox> _inputStyles = [];
    private readonly List<Button> _flagFields = [];
    private readonly List<Action<bool>> _editableInputs = [];
    private bool _editable = true;

    public bool Editable
    {
        get => _editable;
        set
        {
            if (_editable == value)
            {
                return;
            }

            _editable = value;
            foreach (var setEditable in _editableInputs)
            {
                setEditable(value);
            }
        }
    }

    public void AddSection(string title)
    {
        if (grid.GetChildCount() > 0)
        {
            var spacer = new Control();
            _spacers.Add(spacer);
            grid.AddChild(spacer);
            grid.AddChild(new Control());
        }

        grid.AddChild(RopeBenchmarkTheme.CreateSectionTitle(title));
        grid.AddChild(new Control());
    }

    public (bool Changed, bool AffectsMeasurement) Apply()
    {
        var changed = false;
        var affectsMeasurement = false;

        foreach (var row in _rows)
        {
            if (!row.Apply())
            {
                continue;
            }

            changed = true;
            affectsMeasurement |= row.AffectsMeasurement;
        }

        return (changed, affectsMeasurement);
    }

    public (bool Changed, bool AffectsMeasurement) Restore()
    {
        var changed = false;
        var affectsMeasurement = false;

        foreach (var row in _rows)
        {
            if (!row.Restore())
            {
                continue;
            }

            changed = true;
            affectsMeasurement |= row.AffectsMeasurement;
        }

        return (changed, affectsMeasurement);
    }

    /// <summary> Sizes everything the grid holds, which the panel re-runs whenever the windows are fitted. </summary>
    public void Fit(int fontSize, int padding)
    {
        var labelWidth = new Vector2(RopeBenchmarkTheme.RowLabelWidth(fontSize), 0.0f);

        foreach (var label in _rowLabels)
        {
            label.CustomMinimumSize = labelWidth;
        }

        foreach (var spacer in _spacers)
        {
            spacer.CustomMinimumSize = new Vector2(0.0f, SectionGap * padding);
        }

        foreach (var inputStyle in _inputStyles)
        {
            inputStyle.SetContentMarginAll(padding);
        }

        var inputHeight = RopeBenchmarkTheme.ControlHeight(fontSize, padding);

        foreach (var field in _flagFields)
        {
            field.CustomMinimumSize = new Vector2(0.0f, inputHeight);
        }
    }

    public SpinBox AddInt(
        Node source, string label, string property, Func<int> get, Action<int> set, string tooltip = null, bool affectsMeasurement = true
    )
    {
        return AddNumber(source, label, property, get(), true, spin =>
        {
            var value = (int)spin.Value;

            if (value == get())
            {
                return false;
            }

            set(value);
            return true;
        }, tooltip, affectsMeasurement);
    }

    public void AddFloat(
        Node source, string label, string property, Func<float> get, Action<float> set, string tooltip = null, bool affectsMeasurement = true
    )
    {
        AddNumber(source, label, property, get(), false, spin =>
        {
            var value = (float)spin.Value;

            if (Mathf.IsEqualApprox(value, get()))
            {
                return false;
            }

            set(value);
            return true;
        }, tooltip, affectsMeasurement);
    }

    public void AddChoice<TEnum>(
        string label, Func<TEnum> get, Action<TEnum> set, string tooltip = null, bool affectsMeasurement = true
    ) where TEnum : struct, Enum
    {
        var names = Enum.GetNames<TEnum>();
        var values = Enum.GetValues<TEnum>();
        var initial = get();
        var initialIndex = Array.IndexOf(values, initial);
        var options = new OptionButton { Name = label, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };

        for (var index = 0; index < names.Length; index++)
        {
            options.AddItem(names[index], index);
        }

        options.Select(initialIndex);
        options.ItemSelected += _ => onStaged();

        bool ApplyChoice()
        {
            var value = values[options.GetSelectedId()];

            if (EqualityComparer<TEnum>.Default.Equals(value, get()))
            {
                return false;
            }

            set(value);
            return true;
        }

        bool RestoreChoice()
        {
            var changed = options.Selected != initialIndex;
            options.Select(initialIndex);
            return changed;
        }

        _rows.Add((ApplyChoice, RestoreChoice, affectsMeasurement));
        AddRow(label, options, tooltip);
    }

    public void AddFlag(string label, Func<bool> get, Action<bool> set, string tooltip = null, bool affectsMeasurement = true)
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
            onStaged();
        };

        bool ApplyValue()
        {
            if (field.ButtonPressed == get())
            {
                return false;
            }

            set(field.ButtonPressed);
            return true;
        }

        bool RestoreValue()
        {
            var changed = field.ButtonPressed != initial;
            field.SetPressedNoSignal(initial);
            UpdateFlagText(field);
            return changed;
        }

        _rows.Add((ApplyValue, RestoreValue, affectsMeasurement));
        AddRow(label, field, tooltip);
    }

    public LineEdit AddString(string label, string name, Func<string> get, Action<string> set, bool affectsMeasurement = true)
    {
        return AddTextRow(label, name, get(), field =>
        {
            var text = field.Text.Trim();

            if (string.Equals(text, get(), StringComparison.Ordinal))
            {
                return false;
            }

            set(text);
            return true;
        }, null, affectsMeasurement);
    }

    public void AddPath(string label, string name, Func<string> get, Action<string> set, string description, bool affectsMeasurement = true)
    {
        var field = AddString(label, name, get, set, affectsMeasurement);

        void UpdateTooltip()
        {
            field.TooltipText = string.IsNullOrEmpty(field.Text) ? description : $"{description}\nCurrent: {field.Text}";
        }

        UpdateTooltip();
        field.TextChanged += _ => UpdateTooltip();
    }

    public void AddCounts(
        string label, string name, Func<int[]> get, Action<int[]> set, int minimum, int maximum, string tooltip = null, bool affectsMeasurement = true
    )
    {
        AddTextRow(label, name, RopeBenchmarkCounts.Describe(get()), field =>
        {
            var text = field.Text.Trim();
            var current = RopeBenchmarkCounts.Describe(get());

            if (string.Equals(text, current, StringComparison.Ordinal))
            {
                return false;
            }

            if (text.Length == 0)
            {
                GD.PushWarning($"`{label}` was left empty, so it keeps `{current}`.");
                field.Text = current;

                return false;
            }

            if (!RopeBenchmarkCounts.TryParse(text, minimum, maximum, out var counts))
            {
                GD.PushWarning($"`{label}` reads `{text}`, which is not a list of counts between {minimum} and {maximum}, so it keeps `{current}`.");
                field.Text = current;

                return false;
            }

            set(counts);
            return true;
        }, tooltip, affectsMeasurement);
    }

    private void AddRow(string label, Control control, string tooltip = null)
    {
        var title = new Label { Text = label, VerticalAlignment = VerticalAlignment.Center };

        if (tooltip != null)
        {
            title.TooltipText = tooltip;
            title.MouseFilter = Control.MouseFilterEnum.Pass;
            control.TooltipText = tooltip;
        }

        TrackEditable(control);
        _rowLabels.Add(title);
        grid.AddChild(title);
        grid.AddChild(control);
    }

    private void TrackEditable(Control control)
    {
        switch (control)
        {
            case SpinBox spin:
                _editableInputs.Add(editable => spin.Editable = editable);
                spin.Editable = _editable;
                break;
            case LineEdit field:
                _editableInputs.Add(editable => field.Editable = editable);
                field.Editable = _editable;
                break;
            case BaseButton button:
                _editableInputs.Add(editable => button.Disabled = !editable);
                button.Disabled = !_editable;
                break;
        }
    }

    private SpinBox AddNumber(
        Node source, string label, string property, double initial, bool isRounded, Func<SpinBox, bool> apply, string tooltip,
        bool affectsMeasurement
    )
    {
        var spin = CreateNumber(source, label, property, initial, isRounded);

        if (tooltip != null)
        {
            spin.GetLineEdit().TooltipText = tooltip;
        }

        bool RestoreValue()
        {
            var changed = spin.Value != initial;
            spin.SetValueNoSignal(initial);
            return changed;
        }

        _rows.Add((() => apply(spin), RestoreValue, affectsMeasurement));
        AddRow(label, spin, tooltip);
        return spin;
    }

    private LineEdit AddTextRow(
        string label, string name, string initial, Func<LineEdit, bool> apply, string tooltip, bool affectsMeasurement
    )
    {
        var field = CreateText(name, initial);

        bool RestoreValue()
        {
            var changed = !string.Equals(field.Text, initial, StringComparison.Ordinal);
            field.Text = initial;
            return changed;
        }

        _rows.Add((() => apply(field), RestoreValue, affectsMeasurement));
        field.TextChanged += _ => onStaged();
        AddRow(label, field, tooltip);
        return field;
    }

    private static void UpdateFlagText(Button field)
    {
        field.Text = field.ButtonPressed ? "On" : "Off";
    }

    private LineEdit CreateText(string name, string text)
    {
        var inputStyle = RopeBenchmarkTheme.CreateInputStyle();
        var field = new LineEdit
        {
            Name = name,
            Text = text,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };

        _inputStyles.Add(inputStyle);
        field.AddThemeStyleboxOverride("normal", inputStyle);
        field.AddThemeStyleboxOverride("focus", inputStyle);
        field.AddThemeStyleboxOverride("read_only", inputStyle);

        return field;
    }

    private SpinBox CreateNumber(Node source, string label, string property, double value, bool isRounded)
    {
        var range = ReadRange(source, property, isRounded);
        var inputStyle = RopeBenchmarkTheme.CreateInputStyle();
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
        spin.ValueChanged += _ => onStaged();

        // A typed number only reaches the value when the field is committed, so the row is staged on the keystroke too.
        spin.GetLineEdit().TextChanged += _ => onStaged();

        return spin;
    }

    /// <summary> Reads a row's bounds from the property's own `Range` hint; a missing or malformed hint warns and opens on the broad fallback. </summary>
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
}
