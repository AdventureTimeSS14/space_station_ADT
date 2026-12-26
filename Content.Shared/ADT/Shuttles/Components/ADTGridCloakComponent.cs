using Content.Shared.ADT.Shuttles.Systems;
using Content.Shared.Shuttles.Components;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Shuttles.Components;

[RegisterComponent, NetworkedComponent, UnsavedComponent]
[AutoGenerateComponentState(true)]
[Access(typeof(SharedADTGridCloakSystem))]
public sealed partial class ADTGridCloakComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public ADTGridCloakPhase Phase = ADTGridCloakPhase.None;

    [ViewVariables, AutoNetworkedField]
    public TimeSpan PhaseStart;

    [ViewVariables, AutoNetworkedField]
    public TimeSpan NextUse;

    [ViewVariables, AutoNetworkedField]
    public float CloakTime = 3f;

    [ViewVariables, AutoNetworkedField]
    public float DecloakTime = 2.5f;

    [ViewVariables, AutoNetworkedField]
    public float RevealDelay = 0.2f;

    [ViewVariables, AutoNetworkedField]
    public float RevealTime = 1.5f;

    [ViewVariables, AutoNetworkedField]
    public float ConcealTime = 1f;

    [ViewVariables]
    public TimeSpan Cooldown;

    [ViewVariables]
    public EntityUid? Console;

    [ViewVariables]
    public IFFFlags AddedFlags = IFFFlags.None;
}

[Serializable, NetSerializable]
public enum ADTGridCloakPhase : byte
{
    None,
    Cloaking,
    Cloaked,
    Decloaking,
}
