using Content.Server.GameTicking.Presets;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.PresetRotation;

[Prototype]
public sealed partial class PresetRotationPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public HashSet<ProtoId<GamePresetPrototype>> Calm = new();

    [DataField]
    public HashSet<ProtoId<GamePresetPrototype>> Intense = new();

    [DataField]
    public HashSet<ProtoId<GamePresetPrototype>> ExcludeAfterPlayed = new();

    [DataField]
    public HashSet<ProtoId<GamePresetPrototype>> BlockedOnStreak = new();

    [DataField]
    public int StreakLimit = 2;
}
