using Robust.Shared.Configuration;

namespace Content.Shared.ADT.CCVar;

public sealed partial class ADTCCVars
{
    public static readonly CVarDef<bool> GunPrediction =
        CVarDef.Create("adt.gun_prediction.enabled", true, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<bool> GunHitPrediction =
        CVarDef.Create("adt.gun_prediction.hits", true, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<bool> GunLagCompensation =
        CVarDef.Create("adt.gun_prediction.lag_compensation", true, CVar.SERVERONLY);

    public static readonly CVarDef<int> GunLagCompensationMaxMs =
        CVarDef.Create("adt.gun_prediction.max_rewind_ms", 450, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> GunLagCompensationPingSlackMs =
        CVarDef.Create("adt.gun_prediction.ping_slack_ms", 350, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> GunLagCompensationCoverMs =
        CVarDef.Create("adt.gun_prediction.cover_grace_ms", 150, CVar.SERVERONLY);
}
