using Robust.Shared.Configuration;

namespace Content.Shared.ADT.CCVar;

public sealed partial class ADTCCVars
{
    public static readonly CVarDef<bool> PredictionScope =
        CVarDef.Create("adt.prediction_scope", true, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<bool> PredictionScopeNetGate =
        CVarDef.Create("adt.prediction_scope_net_gate", true, CVar.SERVERONLY);

    public static readonly CVarDef<bool> AdaptiveNetBuffer =
        CVarDef.Create("adt.net.adaptive_buffer", true, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<float> AdaptiveNetBufferReportInterval =
        CVarDef.Create("adt.net.adaptive_buffer_report_interval", 2f, CVar.SERVERONLY);

    public static readonly CVarDef<bool> ContactCulling =
        CVarDef.Create("adt.physics.contact_culling", true, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<bool> PerfMetricsEnabled =
        CVarDef.Create("adt.perf.metrics_enabled", true, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<float> PerfMetricsInterval =
        CVarDef.Create("adt.perf.metrics_interval", 10f, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> PerfMetricsMaxRows =
        CVarDef.Create("adt.perf.metrics_max_rows", 100000, CVar.SERVERONLY);
}
