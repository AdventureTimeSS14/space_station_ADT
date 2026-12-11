using Content.Shared.Actions;
using Robust.Shared.Audio;

namespace Content.Shared.ADT.Bacteria;

public sealed partial class BacteriaTransformActionEvent : InstantActionEvent;

public sealed partial class BacteriaStunActionEvent : EntityTargetActionEvent
{
    [DataField]
    public TimeSpan StunDuration = TimeSpan.FromSeconds(3.5);

    [DataField]
    public float StaminaDamage = 25f;

    [DataField]
    public SoundSpecifier? Sound;
}
