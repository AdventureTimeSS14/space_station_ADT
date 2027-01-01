using Content.Shared.Body;
using Content.Shared.Damage;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Body.OrganHealth;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class ADTHeartClusterComponent : Component
{
    [DataField(required: true)]
    public ProtoId<OrganCategoryPrototype> Category;

    [DataField(required: true)]
    public Dictionary<int, ADTHeartLoad> Loads = new();

    [DataField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(5);

    [ViewVariables, AutoPausedField]
    public TimeSpan NextUpdate;

    [ViewVariables, AutoNetworkedField]
    public float SpeedModifier = 1f;

    [ViewVariables]
    public int? Working;
}

[DataDefinition]
public sealed partial class ADTHeartLoad
{
    [DataField]
    public float SpeedModifier = 1f;

    [DataField]
    public float Wear;

    [DataField]
    public float WearLimit = 1f;

    [DataField]
    public DamageSpecifier? Damage;

    [DataField]
    public float SymptomChance;

    [DataField]
    public TimeSpan JitterTime = TimeSpan.FromSeconds(2);

    [DataField]
    public LocId? Popup;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTIdleMetabolizerComponent : Component;
