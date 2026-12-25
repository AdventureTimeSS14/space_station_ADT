using Content.Shared.Chat.Prototypes;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Polymorph;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Salvage.Components;

[RegisterComponent]
public sealed partial class ADTShapeshiftComponent : Component
{
    [DataField(required: true)]
    public ProtoId<PolymorphPrototype> Polymorph;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(5);

    [DataField]
    public ProtoId<EmotePrototype>? Emote = "Scream";

    [DataField]
    public ProtoId<DamageGroupPrototype> ConvertGroup = "Brute";
}
