using Content.Shared.Actions;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Damage.Prototypes;
using Content.Shared.DoAfter;
using Content.Shared.Polymorph;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Wendigo.Loot;

public sealed partial class ADTPolarBearFormActionEvent : InstantActionEvent
{
    [DataField(required: true)]
    public ProtoId<PolymorphPrototype> Polymorph;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(3);

    [DataField]
    public ProtoId<EmotePrototype>? Emote = "Scream";

    [DataField]
    public ProtoId<DamageGroupPrototype> ConvertGroup = "Brute";

    [DataField]
    public LocId BeginSelfPopup = "adt-polar-bear-form-begin-self";

    [DataField]
    public LocId BeginOthersPopup = "adt-polar-bear-form-begin-others";

    [DataField]
    public LocId FailPopup = "adt-polar-bear-form-fail";

    [DataField]
    public LocId WrongFormPopup = "adt-polar-bear-form-wrong-form";
}

[Serializable, NetSerializable]
public sealed partial class ADTPolarBearFormDoAfterEvent : DoAfterEvent
{
    [DataField]
    public ProtoId<PolymorphPrototype> Polymorph;

    [DataField]
    public ProtoId<DamageGroupPrototype> ConvertGroup;

    [DataField]
    public LocId FailPopup;

    private ADTPolarBearFormDoAfterEvent()
    {
    }

    public ADTPolarBearFormDoAfterEvent(
        ProtoId<PolymorphPrototype> polymorph,
        ProtoId<DamageGroupPrototype> convertGroup,
        LocId failPopup)
    {
        Polymorph = polymorph;
        ConvertGroup = convertGroup;
        FailPopup = failPopup;
    }

    public override DoAfterEvent Clone()
    {
        return this;
    }
}
