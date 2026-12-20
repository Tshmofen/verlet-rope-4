using Godot;
using VerletRope4.Benchmark.Nodes;

namespace VerletRope4.Benchmark.Panel;

/// <summary> Builds settings rows and refreshes the rig-owned count fields. </summary>
internal sealed class RopeBenchmarkSettingsContent(RopeBenchmarkRows rows, RopeBenchmarkRig rig, RopeBenchmarkHud hud, RopeBenchmarkSweep sweep, RopeBenchmarkRunner runner)
{
    private SpinBox _ropesField;
    private SpinBox _particlesField;

    public void Build()
    {
        rows.AddSection("Field");
        _ropesField = rows.AddInt(
            rig, "Ropes", nameof(RopeBenchmarkRig.RopeCount), () => rig.RopeCount, value => rig.RopeCount = value,
            "Amount of ropes in the field; the rectangle is shared, so more ropes pack the same area more densely."
        );
        rows.AddFloat(
            rig, "Width", nameof(RopeBenchmarkRig.FieldWidth), () => rig.FieldWidth, value => rig.FieldWidth = value,
            "Width of the rectangle the field is spread over, along X."
        );
        rows.AddFloat(
            rig, "Depth", nameof(RopeBenchmarkRig.FieldDepth), () => rig.FieldDepth, value => rig.FieldDepth = value,
            "Depth of the same rectangle, along Z."
        );
        rows.AddFloat(
            rig, "Padding", nameof(RopeBenchmarkRig.FieldPadding), () => rig.FieldPadding, value => rig.FieldPadding = value,
            "Inset the field keeps from the edges of that rectangle."
        );
        rows.AddFloat(
            rig, "Anchors", nameof(RopeBenchmarkRig.AnchorHeight), () => rig.AnchorHeight, value => rig.AnchorHeight = value,
            "Height both anchors of every rope sit at; the default 3 m rope sags about 1.45 m below them."
        );
        rows.AddFloat(
            rig, "Gap", nameof(RopeBenchmarkRig.AnchorGap), () => rig.AnchorGap, value => rig.AnchorGap = value,
            "Horizontal distance between the two anchors of one rope; it sets how much slack the hanging length has."
        );

        rows.AddSection("Rope");
        _particlesField = rows.AddInt(
            rig, "Particles", nameof(RopeBenchmarkRig.SimulationParticles), () => rig.SimulationParticles, value => rig.SimulationParticles = value,
            "Particles per rope, one segment less."
        );
        rows.AddInt(
            rig, "Preprocess", nameof(RopeBenchmarkRig.PreprocessIterations), () => rig.PreprocessIterations, value => rig.PreprocessIterations = value,
            "Steps every rope is pre-processed with when the field is built, so it starts hanging instead of stretched straight."
        );
        rows.AddFloat(
            rig, "Length", nameof(RopeBenchmarkRig.RopeLength), () => rig.RopeLength, value => rig.RopeLength = value,
            "Length of the rope laid between the two anchors."
        );
        rows.AddFloat(
            rig, "Rope width", nameof(RopeBenchmarkRig.RopeWidth), () => rig.RopeWidth, value => rig.RopeWidth = value,
            "Visual width of the rope mesh; the simulation never reads it."
        );
        rows.AddFloat(
            rig, "Subdivision", nameof(RopeBenchmarkRig.SubdivisionLodDistance), () => rig.SubdivisionLodDistance,
            value => rig.SubdivisionLodDistance = value,
            "Detail distance; ribbons draw fewer particles farther away and tubes stop subdividing beyond it. Zero disables ribbon subdivision and decimation."
        );
        rows.AddFlag(
            "Texture", () => rig.UseRopeTexture, value => rig.UseRopeTexture = value,
            "Applies the rope texture material to every rope instead of the default material."
        );
        rows.AddInt(
            rig, "Passes", nameof(RopeBenchmarkRig.StiffnessIterations), () => rig.StiffnessIterations, value => rig.StiffnessIterations = value,
            "How many times the stiffness solver runs per step."
        );
        rows.AddFloat(
            rig, "Stiffness", nameof(RopeBenchmarkRig.Stiffness), () => rig.Stiffness, value => rig.Stiffness = value,
            "Share of the correction the stiffness pass applies; a lower value gives a softer rope."
        );
        rows.AddFloat(
            rig, "Damping", nameof(RopeBenchmarkRig.DampingFactor), () => rig.DampingFactor, value => rig.DampingFactor = value,
            "Velocity damping of the whole rope."
        );
        rows.AddChoice("Mesh", () => rig.MeshType, value => rig.MeshType = value, "Ribbon or tube mesh for the rope.");
        rows.AddChoice(
            "Render", () => rig.RenderMode, value => rig.RenderMode = value,
            "When the mesh is rebuilt: on the physics tick, on the physics tick plus movement, or every process frame."
        );

        rows.AddSection("Collision");
        rows.AddFlag(
            "Self collide", () => rig.IsSelfColliding, value => rig.IsSelfColliding = value,
            "Whether the self-collision pass runs at all."
        );
        rows.AddFloat(
            rig, "Radius", nameof(RopeBenchmarkRig.SelfCollisionRadius), () => rig.SelfCollisionRadius, value => rig.SelfCollisionRadius = value,
            "Particle radius the self-collision pass keeps apart; it decides how many pairs it has to push."
        );
        rows.AddChoice(
            "Collision", () => rig.CollisionBehavior, value => rig.CollisionBehavior = value,
            "Whether rope collisions are solved at all; None is the physics-only measurement."
        );
        rows.AddChoice(
            "Type", () => rig.CollisionType, value => rig.CollisionType = value,
            "Which bodies rope collisions look for: static only, dynamic only, or both."
        );
        rows.AddInt(
            rig, "Max hits", nameof(RopeBenchmarkRig.MaxDynamicCollisions), () => rig.MaxDynamicCollisions, value => rig.MaxDynamicCollisions = value,
            "Boxes one rope sorts out of the dynamic overlap query, which caps what a crowded field costs per particle."
        );
        rows.AddInt(
            rig, "Box count", nameof(RopeBenchmarkRig.DynamicBodyCount), () => rig.DynamicBodyCount, value => rig.DynamicBodyCount = value,
            "Amount of boxes dropped on the ground under the ropes; a box whose rope-cell placement overlaps one already placed is skipped with a warning."
        );
        rows.AddFloat(
            rig, "Box size", nameof(RopeBenchmarkRig.DynamicBodySize), () => rig.DynamicBodySize, value => rig.DynamicBodySize = value,
            "Size of each box dropped under the ropes."
        );

        if (hud != null)
        {
            rows.AddSection("Measure");
            rows.AddInt(
                hud, "Warmup", nameof(RopeBenchmarkHud.WarmupWindows), () => hud.WarmupWindows, value => hud.WarmupWindows = value,
                "Number of measurement windows skipped before the first report."
            );
            rows.AddInt(
                hud, "Frames", nameof(RopeBenchmarkHud.SampleFrames), () => hud.SampleFrames, value => hud.SampleFrames = value,
                "Frames in each measurement window."
            );
            rows.AddInt(
                hud, "Repeats", nameof(RopeBenchmarkHud.Repeats), () => hud.Repeats, value => hud.Repeats = value,
                "Windows the Repeat row looks back over; it needs at least two windows to show."
            );
            rows.AddFlag(
                "Profiling", () => hud.IsProfiling, value => hud.IsProfiling = value,
                "Whether the phases are measured at all."
            );
            rows.AddChoice(
                "Pacing", () => hud.FramePacing, value => hud.FramePacing = value,
                "Project leaves VSync and the frame cap to the project; Uncapped disables both while the benchmark is open."
            );
            rows.AddFloat(
                hud, "Target tick", nameof(RopeBenchmarkHud.TargetFrameMilliseconds), () => hud.TargetFrameMilliseconds,
                value => hud.TargetFrameMilliseconds = value,
                "Budget in milliseconds used by Field and Limit; 0 follows the physics rate."
            );
            rows.AddSection("Output");
            rows.AddFlag(
                "Printing", () => hud.IsPrinting, value => hud.IsPrinting = value,
                "Also print each report to the output console.", affectsMeasurement: false
            );
            rows.AddChoice(
                "Output", () => hud.Output, value => hud.Output = value,
                "Files written: Off writes nothing; Run writes one JSON object per window; Sweep writes JSON and CSV per case when a sweep runs.",
                affectsMeasurement: false
            );
            rows.AddPath(
                "JSON path", nameof(RopeBenchmarkHud.JsonPath), () => hud.JsonPath, value => hud.JsonPath = value,
                "Where the report JSON array is written; blank leaves it unwritten.", affectsMeasurement: false
            );

            if (sweep != null)
            {
                rows.AddPath(
                    "CSV path", nameof(RopeBenchmarkSweep.CsvPath), () => sweep.CsvPath, value => sweep.CsvPath = value,
                    "Where the sweep case CSV is written; blank leaves it and its configuration sidecar unwritten.", affectsMeasurement: false
                );
            }
        }

        if (sweep != null)
        {
            rows.AddSection("Sweep");
            rows.AddCounts(
                "Ropes", nameof(RopeBenchmarkSweep.RopeCounts), () => sweep.RopeCounts, value => sweep.RopeCounts = value,
                RopeBenchmarkRig.MinRopeCount, RopeBenchmarkRig.MaxRopeCount, "Comma-separated rope counts to measure, from 1 to 200.",
                affectsMeasurement: false
            );
            rows.AddCounts(
                "Particles", nameof(RopeBenchmarkSweep.ParticleCounts), () => sweep.ParticleCounts, value => sweep.ParticleCounts = value,
                RopeBenchmarkRig.MinParticles, RopeBenchmarkRig.MaxParticles, "Comma-separated particle counts to measure, from 3 to 100.",
                affectsMeasurement: false
            );
            rows.AddInt(
                sweep, "Reports", nameof(RopeBenchmarkSweep.ReportsPerCase), () => sweep.ReportsPerCase, value => sweep.ReportsPerCase = value,
                "Windows collected for each sweep case; their median is the case's reported result.", affectsMeasurement: false
            );
        }

        if (runner != null)
        {
            rows.AddSection("Compare");
            rows.AddInt(
                runner, "Runs", nameof(RopeBenchmarkRunner.RunsPerArm), () => runner.RunsPerArm, value => runner.RunsPerArm = value,
                "Complete sweeps each arm measures; their per-case values are averaged.", affectsMeasurement: false
            );
            rows.AddInt(
                runner, "Windows", nameof(RopeBenchmarkRunner.WindowsPerCase), () => runner.WindowsPerCase, value => runner.WindowsPerCase = value,
                "Measurement windows collected for each comparison case; their median is the case's reported result.", affectsMeasurement: false
            );
            rows.AddFloat(
                runner, "Threshold", nameof(RopeBenchmarkRunner.ThresholdPercent), () => runner.ThresholdPercent, value => runner.ThresholdPercent = value,
                "Percentage change a comparison must exceed to call it faster or slower.", affectsMeasurement: false
            );
            rows.AddPath(
                "Compare path", nameof(RopeBenchmarkRunner.ResultPath), () => runner.ResultPath, value => runner.ResultPath = value,
                "Where the comparison JSON is written; blank leaves it unwritten.", affectsMeasurement: false
            );
        }

        if (hud != null)
        {
            rows.AddSection("Display");
            rows.AddInt(
                hud, "Font size", nameof(RopeBenchmarkHud.FontSize), () => hud.FontSize, value => hud.FontSize = value,
                "Requested font size at Ref width; fitting can scale or reduce it to keep both windows on screen.", affectsMeasurement: false
            );
            rows.AddInt(
                hud, "Ref width", nameof(RopeBenchmarkHud.ReferenceWidth), () => hud.ReferenceWidth, value => hud.ReferenceWidth = value,
                "Viewport width at which Font size is used.", affectsMeasurement: false
            );
        }
    }

    public void RefreshOwnedRows()
    {
        _ropesField.SetValueNoSignal(rig.RopeCount);
        _particlesField.SetValueNoSignal(rig.SimulationParticles);
    }
}
