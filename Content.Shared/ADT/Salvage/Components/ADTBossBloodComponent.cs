using Content.Shared.EntityEffects;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Salvage.Components;

[RegisterComponent]
public sealed partial class ADTBossBloodComponent : Component
{
    [DataField(required: true)]
    public List<ADTBossBloodOutcome> Outcomes = new();

    [DataField]
    public SoundSpecifier? DrinkSound = new SoundPathSpecifier("/Audio/Items/drink.ogg");
}

[DataDefinition]
public sealed partial class ADTBossBloodOutcome
{
    [DataField(required: true)]
    public LocId Message;

    [DataField]
    public EntProtoId? MindAction;

    [DataField]
    public LocId? KnownMessage;

    [DataField]
    public ComponentRegistry AddComponents = new();

    [DataField]
    public EntityEffect[] Effects = [];
}
