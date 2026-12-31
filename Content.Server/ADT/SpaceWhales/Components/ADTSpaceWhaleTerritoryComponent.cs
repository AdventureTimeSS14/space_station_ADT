using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.SpaceWhale;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class ADTSpaceWhaleTerritoryComponent : Component
{
    [DataField]
    public EntProtoId WhalePrototype = "ADTSpaceLeviathan";

    [DataField]
    public TimeSpan OmenDelay = TimeSpan.FromSeconds(30);

    [DataField]
    public LocId OmenMessage = "adt-space-whale-omen";

    [DataField]
    public SoundSpecifier? OmenSound = new SoundPathSpecifier(
        "/Audio/ADT/Ambience/SpaceWhale/leviathan-appear.ogg",
        AudioParams.Default.WithVolume(1f));

    [DataField]
    public float MinSpawnDistance = 100f;

    [DataField]
    public float MaxSpawnDistance = 200f;

    [DataField]
    public float SpawnClearance = 20f;

    [ViewVariables]
    public EntityUid? Whale;

    [ViewVariables]
    public bool Slain;

    [ViewVariables, AutoPausedField]
    public TimeSpan? ArrivesAt;
}
