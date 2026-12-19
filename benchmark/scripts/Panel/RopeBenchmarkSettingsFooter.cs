using Godot;
using System;
using VerletRope4.Benchmark.Report.Styling;

namespace VerletRope4.Benchmark.Panel;

/// <summary> Builds the settings footer and wires its action buttons to the panel that owns their state. </summary>
internal sealed class RopeBenchmarkSettingsFooter
{
    public RopeBenchmarkSettingsFooter(
        VBoxContainer host,
        Action apply,
        Action restoreDefaults,
        Action rebuild,
        Action toggleSweep,
        Action captureBaseline,
        Action toggleComparison,
        Action showResults,
        Action quit
    )
    {
        var footer = new VBoxContainer { Name = "Footer" };
        var actions = new HBoxContainer { Name = "Actions" };
        var compareActions = new HBoxContainer { Name = "Compare" };
        var result = new HBoxContainer { Name = "Result" };
        var keys = new HBoxContainer { Name = "Keys" };

        ApplyButton = new Button
        {
            Name = "Apply",
            Text = "Apply",
            Disabled = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = "Apply the staged rows; a changed measurement setting restarts the warm-up."
        };
        ApplyButton.Pressed += apply;

        RebuildButton = CreateAction("Rebuild", rebuild);
        RebuildButton.TooltipText = "Rebuild the field from the values the nodes already carry.";
        DefaultButton = CreateAction("Default", restoreDefaults);
        DefaultButton.TooltipText = "Restore the scene's starting values and apply them immediately.";
        SweepButton = CreateAction("Sweep", toggleSweep);
        SweepButton.TooltipText = "Run the rope and particle sweep; while it runs, Cancel stops it.";
        BaselineButton = CreateAction("Set base", captureBaseline);
        BaselineButton.TooltipText = "Save the applied rig as the baseline for Compare; measurement settings are shared.";
        CompareButton = CreateAction("Compare", toggleComparison);
        CompareButton.TooltipText = "Compare the applied rig with the saved baseline; set a baseline first.";
        ResultsButton = CreateAction("Results", showResults, false);
        ResultsButton.Disabled = true;
        ResultsButton.TooltipText = "Show the latest sweep or comparison results in the report slot.";
        Summary = RopeBenchmarkTheme.CreateHint("No results yet");
        Summary.Name = "Summary";
        Summary.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Status = RopeBenchmarkTheme.CreateHint(string.Empty);
        Status.Name = "Status";
        Status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        ProgressBlock = new VBoxContainer { Name = "Progress", Visible = false };
        Progress = new ProgressBar
        {
            Name = "Bar",
            MinValue = 0.0,
            MaxValue = 100.0,
            ShowPercentage = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        Progress.AddThemeStyleboxOverride("background", RopeBenchmarkTheme.CreateInputStyle());
        Progress.AddThemeStyleboxOverride("fill", RopeBenchmarkTheme.CreateProgressStyle());
        ProgressNumbers = RopeBenchmarkTheme.CreateHint("0% | elapsed 00:00");
        ProgressNumbers.Name = "Numbers";
        ProgressNumbers.HorizontalAlignment = HorizontalAlignment.Right;
        ProgressBlock.AddChild(Progress);
        ProgressBlock.AddChild(ProgressNumbers);

        actions.AddChild(RebuildButton);
        actions.AddChild(DefaultButton);
        actions.AddChild(SweepButton);
        compareActions.AddChild(BaselineButton);
        compareActions.AddChild(CompareButton);
        result.AddChild(Summary);
        result.AddChild(ResultsButton);

        keys.AddChild(RopeBenchmarkTheme.CreateHint("F1 settings | F2 report"));
        var quitButton = CreateAction("Quit", quit, false);
        quitButton.TooltipText = "End the benchmark run.";
        keys.AddChild(quitButton);

        footer.AddChild(new HSeparator());
        footer.AddChild(ProgressBlock);
        footer.AddChild(Status);
        footer.AddChild(result);
        footer.AddChild(ApplyButton);
        footer.AddChild(actions);
        footer.AddChild(compareActions);
        footer.AddChild(keys);
        host.AddChild(footer);
    }

    public Button ApplyButton { get; }

    public Button RebuildButton { get; }

    public Button DefaultButton { get; }

    public Button SweepButton { get; }

    public Button BaselineButton { get; }

    public Button CompareButton { get; }

    public Button ResultsButton { get; }

    public Label Summary { get; }

    public Label Status { get; }

    public VBoxContainer ProgressBlock { get; }

    public ProgressBar Progress { get; }

    public Label ProgressNumbers { get; }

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
}
