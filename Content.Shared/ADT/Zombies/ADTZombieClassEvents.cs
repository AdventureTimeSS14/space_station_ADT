using Content.Shared.Actions;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Zombies;

public sealed partial class ADTZombieClassMenuEvent : InstantActionEvent;

public sealed partial class ADTZombieStompActionEvent : InstantActionEvent
{
    [DataField]
    public float Range = 4f;

    [DataField]
    public float FloorBreakFalloff = 0.2f;

    [DataField]
    public float ThrowDistance = 1f;

    [DataField]
    public float ThrowSpeed = 10f;

    [DataField]
    public TimeSpan Knockdown = TimeSpan.FromSeconds(2.5);

    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public SoundSpecifier? Sound;
}

public sealed partial class ADTZombieHowlActionEvent : InstantActionEvent
{
    [DataField]
    public float Range = 8f;

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(6);

    [DataField]
    public float SpeedModifier = 1.2f;

    [DataField]
    public EntProtoId StatusEffect = "ADTStatusEffectZombieHowl";

    [DataField]
    public SoundSpecifier? Sound;
}

[Serializable, NetSerializable]
public enum ADTZombieClassUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class ADTZombieClassSelectedMessage(ProtoId<ADTZombieClassPrototype> zombieClass) : BoundUserInterfaceMessage
{
    public readonly ProtoId<ADTZombieClassPrototype> Class = zombieClass;
}
