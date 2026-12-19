using GdUnit4;
using Godot;
using System.Linq;
using System.Threading.Tasks;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> Settings panel state, actions and control help. </summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkSettingsTest
{
    [TestCase]
    public async Task SettingsWithoutASweepKeepsCompareUnavailable()
    {
        var root = await BenchmarkFixtures.LoadBenchmarkAsync(withSweep: false);
        var runner = root.GetNode<RopeBenchmarkRunner>("Runner");
        var status = root.GetNode<Label>("Settings/Panel/Window/Footer/Status");
        var sweepButton = root.GetNode<Button>("Settings/Panel/Window/Footer/Actions/Sweep");
        var compareButton = root.GetNode<Button>("Settings/Panel/Window/Footer/Compare/Compare");

        AssertThat(status.Text).Contains("Sweep node not connected");
        AssertThat(status.Text.Contains("Baseline set | ")).IsFalse();
        AssertThat(sweepButton.Disabled).IsTrue();
        AssertThat(compareButton.Disabled).IsTrue();

        runner.CaptureBaseline();

        AssertThat(status.Text).Contains("Baseline set | ");
        AssertThat(status.Text).Contains("Sweep node not connected");
        AssertThat(compareButton.Disabled).IsTrue();
    }

    [TestCase]
    public async Task ANonFiniteThresholdDoesNotStartAComparison()
    {
        var root = await BenchmarkFixtures.LoadBenchmarkAsync();
        var runner = root.GetNode<RopeBenchmarkRunner>("Runner");
        runner.CaptureBaseline();
        runner.ThresholdPercent = float.NaN;

        runner.StartComparison();

        AssertThat(runner.IsRunning).IsFalse();
        AssertThat(runner.HasBaseline).IsTrue();
    }

    [TestCase]
    public async Task SettingsLinksThePerformanceGuide()
    {
        var root = await BenchmarkFixtures.LoadBenchmarkAsync(withSweep: false, withRunner: false);
        var guide = root.GetNode<LinkButton>("Settings/Panel/Window/Header/Guide");

        AssertThat(guide.Uri).IsEqual("https://github.com/Tshmofen/verlet-rope-4/wiki/Guide-%E2%80%90-Performance");
        AssertThat(string.IsNullOrEmpty(guide.Text)).IsFalse();
    }

    [TestCase]
    public async Task SettingsKeepsItsResultSlotClosedUntilARunCompletes()
    {
        var root = await BenchmarkFixtures.LoadBenchmarkAsync();
        var results = root.GetNode<Control>("Settings/Results");
        var resultsButton = root.GetNode<Button>("Settings/Panel/Window/Footer/Result/Results");
        var summary = root.GetNode<Label>("Settings/Panel/Window/Footer/Result/Summary");

        AssertThat(results.Visible).IsFalse();
        AssertThat(resultsButton.Disabled).IsTrue();
        AssertThat(string.IsNullOrEmpty(summary.Text)).IsFalse();
    }

    [TestCase]
    public async Task EverySettingsControlExplainsItself()
    {
        var root = await BenchmarkFixtures.LoadBenchmarkAsync();
        var rows = root.GetNode("Settings/Panel/Window/Scroll/Rows");
        var inputs = rows.GetChildren().OfType<Control>()
            .Where(control => control is SpinBox or OptionButton or LineEdit or Button)
            .ToList();

        AssertThat(inputs.Count).IsGreater(0);

        foreach (var input in inputs)
        {
            AssertThat(string.IsNullOrEmpty(input.TooltipText)).IsFalse();
        }

        var buttons = new[]
        {
            "Settings/Panel/Window/Header/Guide",
            "Settings/Panel/Window/Footer/Apply",
            "Settings/Panel/Window/Footer/Actions/Rebuild",
            "Settings/Panel/Window/Footer/Actions/Default",
            "Settings/Panel/Window/Footer/Actions/Sweep",
            "Settings/Panel/Window/Footer/Compare/Set base",
            "Settings/Panel/Window/Footer/Compare/Compare",
            "Settings/Panel/Window/Footer/Result/Results",
            "Settings/Panel/Window/Footer/Keys/Quit",
            "Hud/Report/Window/Copy",
            "Settings/Results/Window/Actions/Copy",
            "Settings/Results/Window/Actions/Close"
        };

        foreach (var button in buttons)
        {
            AssertThat(string.IsNullOrEmpty(root.GetNode<BaseButton>(button).TooltipText)).IsFalse();
        }

        foreach (var name in new[] { "JsonPath", "CsvPath", "ResultPath" })
        {
            var field = rows.GetNode<LineEdit>(name);
            var path = $"res://.temp/{name}-{new string('x', 64)}.json";
            field.Text = path;
            field.EmitSignal(LineEdit.SignalName.TextChanged, field.Text);

            AssertThat(field.TooltipText).Contains(path);
        }
    }
}
