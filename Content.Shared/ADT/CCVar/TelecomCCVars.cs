using Robust.Shared.Configuration;

namespace Content.Shared.ADT.CCVar;

[CVarDefs]
public sealed class TelecomCCVars
{
    /// <summary>Enable the ADT telecom infrastructure and its research; otherwise use legacy communications.</summary>
    public static readonly CVarDef<bool> InfrastructureRequired =
        CVarDef.Create("adt.telecom_core_required", true, CVar.SERVER | CVar.REPLICATED | CVar.ARCHIVE);
}
