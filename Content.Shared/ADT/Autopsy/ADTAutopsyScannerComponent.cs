using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Metabolism;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Autopsy;

[RegisterComponent]
public sealed partial class ADTAutopsyScannerComponent : Component
{
    [DataField]
    public TimeSpan ScanDelay = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan PrintDelay = TimeSpan.FromSeconds(3);

    [DataField]
    public EntityWhitelist? SurfaceWhitelist;

    [DataField]
    public FixedPoint2 MinDamage = 1;

    [DataField]
    public FixedPoint2 MediumDamage = 5;

    [DataField]
    public FixedPoint2 HeavyDamage = 15;

    [DataField]
    public FixedPoint2 CriticalDamage = 30;

    [DataField]
    public TimeSpan TraceDuration = TimeSpan.FromMinutes(30);

    [DataField]
    public ProtoId<MetabolismStagePrototype> TraceStage = "Bloodstream";

    [DataField]
    public HashSet<ProtoId<ReagentPrototype>> IgnoredReagents = new();

    [DataField]
    public EntProtoId ReportPaper = "ADTAutopsyReportPaper";

    [DataField]
    public SoundSpecifier PrintSound = new SoundPathSpecifier("/Audio/Machines/short_print_and_rip.ogg");

    [ViewVariables]
    public ADTAutopsyReport? Report;
}
