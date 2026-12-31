using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.VoidEye;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTVoidEyeComponent : Component
{
    [DataField]
    public EntProtoId ActionProto = "ActionADTVoidEye";

    [DataField]
    public TimeSpan InsertDelay = TimeSpan.FromSeconds(5);

    [DataField(required: true)]
    public List<ADTVoidEyeEffect> Effects = new();

    [DataField, AutoNetworkedField]
    public HashSet<string> Disabled = new();

    [ViewVariables]
    public EntityUid? ActionUid;

    [ViewVariables]
    public EntityUid? User;

    [ViewVariables]
    public Dictionary<string, HashSet<string>> Granted = new();
}

[DataDefinition]
public sealed partial class ADTVoidEyeEffect
{
    [DataField(required: true)]
    public string Id = string.Empty;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public SpriteSpecifier Icon = default!;

    [DataField(required: true)]
    public ComponentRegistry Components = new();
}

[Serializable, NetSerializable]
public enum ADTVoidEyeUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class ADTVoidEyeToggleMessage(string effect) : BoundUserInterfaceMessage
{
    public readonly string Effect = effect;
}

public sealed partial class ADTVoidEyeActionEvent : InstantActionEvent;

[Serializable, NetSerializable]
public sealed partial class ADTVoidEyeInsertDoAfterEvent : SimpleDoAfterEvent;
