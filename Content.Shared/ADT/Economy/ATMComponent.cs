using Content.Shared.Containers.ItemSlots;
using Content.Shared.Stacks;
using Robust.Shared.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Economy;

[RegisterComponent]
public sealed partial class ATMComponent : Component
{
    [DataField("idCardSlot")]
    public ItemSlot CardSlot = new ();

    [DataField("currencyType")]
    public string CurrencyType = "SpaceCash";

    public string SlotId = "IdCardSlot";

    public ProtoId<StackPrototype> CreditStackPrototype = "Credit";

    [DataField("soundInsertCurrency")]
    public SoundSpecifier SoundInsertCurrency = new SoundPathSpecifier("/Audio/ADT/Machines/polaroid2.ogg");

    [DataField("soundWithdrawCurrency")]
    public SoundSpecifier SoundWithdrawCurrency = new SoundPathSpecifier("/Audio/ADT/Machines/polaroid1.ogg");

    [DataField("soundApply")]
    public SoundSpecifier SoundApply = new SoundPathSpecifier("/Audio/ADT/Machines/chime.ogg");

    [DataField("soundDeny")]
    public SoundSpecifier SoundDeny = new SoundPathSpecifier("/Audio/ADT/Machines/buzz-sigh.ogg");

    [DataField("errorChance")]
    public float ErrorChance = 0.25f;

    [ViewVariables]
    public TimeSpan NextPinAttempt;
}


[Serializable, NetSerializable]
public enum ATMUiKey
{
    Key
}
