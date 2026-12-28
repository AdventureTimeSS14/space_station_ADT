using Content.Shared.Alert;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Heretic.Components.Moon;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class HereticSanityComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Current = 150f;

    [DataField, AutoNetworkedField]
    public float Max = 150f;

    [DataField]
    public float RegenPerSecond = 1f;

    [DataField]
    public TimeSpan RegenInterval = TimeSpan.FromSeconds(0.5);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextRegen;

    [DataField]
    public ProtoId<AlertPrototype> Alert = "MoonBrain";

    [DataField]
    public short AlertSeverities = 6;

    [DataField]
    public short? LastSeverity;

    [DataField]
    public EntProtoId Apparition = "MobMoonApparition";

    [DataField]
    public float ApparitionRange = 2.5f;
}
