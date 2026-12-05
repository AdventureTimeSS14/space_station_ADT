using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SandComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Sand = 2;

    [DataField, AutoNetworkedField]
    public int MaxSand = 4;

    [DataField, AutoNetworkedField]
    public int SustainLevel;

    [DataField, AutoNetworkedField]
    public bool AscensionActive;

    [DataField]
    public TimeSpan HarvestInterval = TimeSpan.FromSeconds(6);

    [DataField]
    public TimeSpan RecoveryInterval = TimeSpan.FromSeconds(8);

    [DataField]
    public TimeSpan NextHarvest;

    [DataField]
    public TimeSpan NextGraspHarvest;

    [DataField]
    public TimeSpan NextRecovery;

    [DataField]
    public EntityUid? ReturnAnchor;

    [DataField]
    public Dictionary<EntityUid, TimeSpan> ClockHits = new();

    [DataField]
    public float MireHold = 1.5f;

    [DataField]
    public float MireLifetime = 4.5f;

    public float MireTime => MireLifetime + SustainLevel;
}