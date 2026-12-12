using Content.Shared.Actions;
using Content.Shared.Whitelist;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class FleshWormComponent : Component
{
    [DataField]
    public EntProtoId Prototype = "MobHereticFleshWormSegment";

    [DataField]
    public float Spacing = 1f;

    [DataField]
    public float HeadRadius = 0.4f;

    [DataField]
    public float HealthPerSegment = 250f;

    [DataField]
    public float MadnessRange = 8f;

    [DataField]
    public TimeSpan MadnessBlindDuration = TimeSpan.FromSeconds(4);

    [DataField]
    public TimeSpan MadnessParalyzeDuration = TimeSpan.FromSeconds(4);

    [DataField]
    public float ForceMultiplier = 0.1f;

    [DataField]
    public float HealOnHit = 10f;

    [DataField]
    public float HealOnEat = 250f;

    [DataField]
    public EntityWhitelist? UnanchorWhitelist;

    [DataField]
    public EntityWhitelist? PushBlacklist;

    [DataField]
    public EntityWhitelist? EatHealWhitelist;

    [DataField, AutoNetworkedField]
    public bool PreventSegmentCollide = true;

    [DataField, AutoNetworkedField]
    public List<NetEntity> TailSegments = new();

    [DataField]
    public NetCoordinates? LastPos;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class FleshWormSegmentComponent : Component
{
    [DataField, AutoNetworkedField]
    public NetCoordinates? Coords;

    [DataField, AutoNetworkedField]
    public Angle WorldRotation;

    [DataField, AutoNetworkedField]
    public int Order;

    [DataField, AutoNetworkedField]
    public int SegmentCount;

    [DataField, AutoNetworkedField]
    public EntityUid? Head;

    [DataField]
    public string SegmentSpriteState = "armsy_mid";

    [DataField]
    public string TailSpriteState = "armsy_end";
}

[Serializable, NetSerializable]
public enum FleshWormSegmentLayer : byte
{
    Base
}

public sealed partial class FleshWormContractEvent : InstantActionEvent
{
}
