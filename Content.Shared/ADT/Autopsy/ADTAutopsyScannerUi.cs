using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage.Prototypes;
using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Autopsy;

[Serializable, NetSerializable]
public enum ADTAutopsyScannerUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum ADTWoundSeverity : byte
{
    Light,
    Medium,
    Heavy,
    Critical,
}

[Serializable, NetSerializable]
public sealed class ADTAutopsyReport
{
    public string TargetName = string.Empty;
    public TimeSpan? TimeOfDeath;
    public TimeSpan TimeOfScan;
    public List<ADTAutopsyWound> Wounds = new();
    public List<ProtoId<ReagentPrototype>> Reagents = new();
}

[Serializable, NetSerializable]
public sealed class ADTAutopsyWound
{
    public ProtoId<ADTWoundKindPrototype> Kind;
    public ADTWoundSeverity Severity;
    public int Hits;
    public TimeSpan LastHit;
    public List<ProtoId<DamageTypePrototype>> DamageTypes = new();
    public List<string> Variants = new();
}

[Serializable, NetSerializable]
public sealed class ADTAutopsyScannerBuiState(ADTAutopsyReport? report) : BoundUserInterfaceState
{
    public readonly ADTAutopsyReport? Report = report;
}

[Serializable, NetSerializable]
public sealed class ADTAutopsyClearMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class ADTAutopsyPrintReportMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class ADTAutopsyPrintFormMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed partial class ADTAutopsyScanDoAfterEvent : SimpleDoAfterEvent;
