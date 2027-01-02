using Content.Shared.ADT.Research;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server.ADT.Research;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class ExperimentorComponent : Component
{
    public const string Slot = "sample";
    public const int BaseCooldownSeconds = 10;

    [DataField] public float RecyclingRange = 3f;
    [DataField] public Dictionary<string, ExperimentType> Reactions = new();
    [DataField] public int Improvements;
    [DataField] public int PartReduction = 4;
    public int Reduction => Math.Clamp(PartReduction + Improvements, 0, 100);

    [DataField] public TimeSpan Cooldown = TimeSpan.FromSeconds(BaseCooldownSeconds);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ReadyAt;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? AnimationEnd;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? WarningAt;

    [DataField] public bool WarningIsHonk;

    [DataField] public bool CloneNext;
    [DataField] public int Copies;
    [DataField] public EntProtoId[] Discoveries = [];
    [DataField] public EntProtoId[] Minerals = [];
}

[RegisterComponent]
public sealed partial class ExperimentorHistoryComponent : Component
{
    [DataField] public HashSet<string> Researched = new();
}
