using GdUnit4;
using Godot;
using VerletRope4.Benchmark.Nodes;
using VerletRope4.Benchmark.Panel;
using VerletRope4.Tests.Unit.Harness;
using static GdUnit4.Assertions;

namespace VerletRope4.Tests.Unit;

/// <summary> The settings rows' staged batch: what Apply and Restore report, and the lock a running operation takes.</summary>
[TestSuite]
[RequireGodotRuntime]
[Trait("lane", "unit")]
public class BenchmarkRowsTest
{
    [TestCase]
    public void ApplyAndRestoreReportWhetherTheMeasurementChanged()
    {
        var rig = AutoFree(BenchmarkFixtures.CreateRig());
        var grid = AutoFree(new GridContainer());
        var staged = 0;
        var rows = new RopeBenchmarkRows(grid, () => staged++);
        var ropes = rows.AddInt(rig, "Ropes", nameof(RopeBenchmarkRig.RopeCount), () => rig.RopeCount, value => rig.RopeCount = value);
        var isPrinting = false;
        rows.AddFlag("Printing", () => isPrinting, value => isPrinting = value, "Whether reports are printed.", affectsMeasurement: false);
        var printing = grid.GetNode<Button>("Printing");

        var unchanged = rows.Apply();

        AssertThat(unchanged.Changed).IsFalse();
        AssertThat(unchanged.AffectsMeasurement).IsFalse();
        AssertThat(staged).IsEqual(0);

        printing.SetPressedNoSignal(true);
        printing.EmitSignal(BaseButton.SignalName.Toggled, true);

        var nonMeasurement = rows.Apply();

        AssertThat(staged).IsGreater(0);
        AssertThat(nonMeasurement.Changed).IsTrue();
        AssertThat(nonMeasurement.AffectsMeasurement).IsFalse();
        AssertThat(isPrinting).IsTrue();

        var flagRestore = rows.Restore();

        AssertThat(flagRestore.Changed).IsTrue();
        AssertThat(flagRestore.AffectsMeasurement).IsFalse();
        AssertThat(printing.ButtonPressed).IsFalse();
        AssertThat(isPrinting).IsTrue();

        ropes.Value = 5;

        var measurement = rows.Apply();

        AssertThat(measurement.Changed).IsTrue();
        AssertThat(measurement.AffectsMeasurement).IsTrue();
        AssertThat(rig.RopeCount).IsEqual(5);
        AssertThat(isPrinting).IsFalse();

        var measurementRestore = rows.Restore();

        AssertThat(measurementRestore.Changed).IsTrue();
        AssertThat(measurementRestore.AffectsMeasurement).IsTrue();
        AssertThat(ropes.Value).IsEqual(6.0);
        AssertThat(rig.RopeCount).IsEqual(5);
    }

    [TestCase]
    public void EditableLocksAndReleasesEveryInputKind()
    {
        var rig = AutoFree(BenchmarkFixtures.CreateRig());
        var grid = AutoFree(new GridContainer());
        var rows = new RopeBenchmarkRows(grid, () => { });
        var ropes = rows.AddInt(rig, "Ropes", nameof(RopeBenchmarkRig.RopeCount), () => rig.RopeCount, value => rig.RopeCount = value);
        var isPrinting = false;
        rows.AddFlag("Printing", () => isPrinting, value => isPrinting = value);
        var path = rows.AddString("JSON path", "JsonPath", () => "res://.temp/x.json", _ => { }, affectsMeasurement: false);
        var printing = grid.GetNode<Button>("Printing");

        rows.Editable = false;

        AssertThat(ropes.Editable).IsFalse();
        AssertThat(printing.Disabled).IsTrue();
        AssertThat(path.Editable).IsFalse();

        rows.Editable = true;

        AssertThat(ropes.Editable).IsTrue();
        AssertThat(printing.Disabled).IsFalse();
        AssertThat(path.Editable).IsTrue();
        AssertThat(path.Text).IsEqual("res://.temp/x.json");
    }
}
