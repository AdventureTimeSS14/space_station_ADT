using Content.Shared.ADT.Shuttles.Systems;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Shuttles.Components;

[RegisterComponent, NetworkedComponent]
[Access(typeof(SharedADTGridCloakSystem))]
public sealed partial class ADTGridCloakConsoleComponent : Component
{
    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(60);

    [DataField]
    public float CloakTime = 3f;

    [DataField]
    public float DecloakTime = 2.5f;

    [DataField]
    public float RevealDelay = 0.2f;

    [DataField]
    public float RevealTime = 1.5f;

    [DataField]
    public float ConcealTime = 1f;

    [DataField]
    public int MaxTiles = 2000;

    [DataField]
    public SoundSpecifier? CloakSound;

    [DataField]
    public SoundSpecifier? DecloakSound;

    [ViewVariables]
    public EntityUid? CloakedGrid;
}
