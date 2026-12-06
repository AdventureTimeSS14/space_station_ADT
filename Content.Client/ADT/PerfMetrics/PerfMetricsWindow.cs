using System.Globalization;
using System.Numerics;
using Content.Shared.ADT.PerfMetrics;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client.ADT.PerfMetrics;

public sealed class PerfMetricsWindow : DefaultWindow
{
    public event Action? RefreshPressed;
    public event Action? ClearPressed;
    public event Action<bool>? ExportPressed;
    public event Action<bool>? CollectingToggled;
    public event Action<PerfFeatureFlags, bool>? FeatureToggled;

    private static readonly PerfFeatureFlags[] Features =
    {
        PerfFeatureFlags.PredictionScope,
        PerfFeatureFlags.NetGate,
        PerfFeatureFlags.PvsLod,
        PerfFeatureFlags.AdaptiveBuffer,
        PerfFeatureFlags.ContactCulling,
    };

    private readonly Label _summary = new();
    private readonly Label _exportStatus = new();
    private readonly CheckBox _collecting = new();
    private readonly Dictionary<PerfFeatureFlags, CheckBox> _featureBoxes = new();
    private readonly GridContainer _groups = new() { Columns = 9 };
    private bool _updating;

    public PerfMetricsWindow()
    {
        Title = Loc.GetString("perf-metrics-window-title");
        MinSize = new Vector2(900, 480);

        var root = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 6 };
        Contents.AddChild(root);

        root.AddChild(_summary);

        _collecting.Text = Loc.GetString("perf-metrics-collecting");
        _collecting.OnToggled += args =>
        {
            if (!_updating)
                CollectingToggled?.Invoke(args.Pressed);
        };
        root.AddChild(_collecting);

        var features = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 12 };
        foreach (var feature in Features)
        {
            var box = new CheckBox { Text = FeatureName(feature) };
            var captured = feature;
            box.OnToggled += args =>
            {
                if (!_updating)
                    FeatureToggled?.Invoke(captured, args.Pressed);
            };
            _featureBoxes[feature] = box;
            features.AddChild(box);
        }

        root.AddChild(features);
        root.AddChild(new Label { Text = Loc.GetString("perf-metrics-groups-title") });

        var scroll = new ScrollContainer { VerticalExpand = true, HScrollEnabled = true };
        scroll.AddChild(_groups);
        root.AddChild(scroll);

        var buttons = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 6 };
        buttons.AddChild(MakeButton("perf-metrics-refresh", () => RefreshPressed?.Invoke()));
        buttons.AddChild(MakeButton("perf-metrics-export-json", () => ExportPressed?.Invoke(false)));
        buttons.AddChild(MakeButton("perf-metrics-export-csv", () => ExportPressed?.Invoke(true)));
        buttons.AddChild(MakeButton("perf-metrics-clear", () => ClearPressed?.Invoke()));
        root.AddChild(buttons);
        root.AddChild(_exportStatus);
    }

    private static Button MakeButton(string loc, Action action)
    {
        var button = new Button { Text = Loc.GetString(loc) };
        button.OnPressed += _ => action();
        return button;
    }

    private static string FeatureName(PerfFeatureFlags feature)
    {
        return Loc.GetString($"perf-metrics-feature-{feature}");
    }

    private static string FeaturesText(PerfFeatureFlags features)
    {
        if (features == PerfFeatureFlags.None)
            return Loc.GetString("perf-metrics-feature-none");

        var names = new List<string>();
        foreach (var feature in Features)
        {
            if ((features & feature) != 0)
                names.Add(FeatureName(feature));
        }

        return string.Join(", ", names);
    }

    public void SetExportStatus(string text)
    {
        _exportStatus.Text = text;
    }

    public void UpdateState(PerfMetricsEuiState state)
    {
        _updating = true;

        _summary.Text = Loc.GetString("perf-metrics-summary",
            ("clientRows", state.ClientRows),
            ("serverRows", state.ServerRows),
            ("players", state.Players),
            ("interval", state.ReportInterval.ToString("0.#", CultureInfo.InvariantCulture)),
            ("avgTick", state.AvgServerTickMs.ToString("0.##", CultureInfo.InvariantCulture)),
            ("maxTick", state.MaxServerTickMs.ToString("0.##", CultureInfo.InvariantCulture)));

        _collecting.Pressed = state.Collecting;
        foreach (var (feature, box) in _featureBoxes)
        {
            box.Pressed = (state.Features & feature) != 0;
        }

        _groups.RemoveAllChildren();
        foreach (var header in new[] { "features", "samples", "players", "fps", "p95", "p99", "slow", "predicted", "ping" })
        {
            _groups.AddChild(new Label { Text = Loc.GetString($"perf-metrics-col-{header}") });
        }

        foreach (var group in state.Groups)
        {
            AddCell(FeaturesText(group.Features));
            AddCell(group.Samples.ToString(CultureInfo.InvariantCulture));
            AddCell(group.Players.ToString(CultureInfo.InvariantCulture));
            AddCell(group.AvgFps.ToString("0.#", CultureInfo.InvariantCulture));
            AddCell(group.AvgP95FrameMs.ToString("0.##", CultureInfo.InvariantCulture));
            AddCell(group.AvgP99FrameMs.ToString("0.##", CultureInfo.InvariantCulture));
            AddCell(group.SlowFramePercent.ToString("0.##", CultureInfo.InvariantCulture) + "%");
            AddCell(group.AvgPredictedTicks.ToString("0.##", CultureInfo.InvariantCulture));
            AddCell(group.AvgPingMs.ToString("0", CultureInfo.InvariantCulture));
        }

        _updating = false;
    }

    private void AddCell(string text)
    {
        _groups.AddChild(new Label { Text = text, Margin = new Robust.Shared.Maths.Thickness(0, 0, 12, 0) });
    }
}
