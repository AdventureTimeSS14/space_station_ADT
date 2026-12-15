using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class SandRelicComponent : Component
{
    [DataField]
    public float RewindRange = 25f;

    [DataField]
    public float ReturnRange = 25f;

    [DataField]
    public float DelayRange = 5f;

    [DataField]
    public TimeSpan RewindTime = TimeSpan.FromSeconds(3);

    [DataField]
    public TimeSpan RewindCooldown = TimeSpan.FromSeconds(30);

    [DataField]
    public TimeSpan ReturnCooldown = TimeSpan.FromSeconds(20);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextRewind;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextReturn;

    [DataField]
    public EntityUid? TempAnchor;

    [DataField]
    public EntProtoId RewindStatus = "StatusEffectSandRewind";

    [DataField]
    public SoundSpecifier RewindSound = new SoundPathSpecifier("/Audio/ADT/Heretic/sand_rewind.ogg");

    [DataField]
    public SoundSpecifier PointSound = new SoundPathSpecifier("/Audio/ADT/Heretic/sand_point.ogg");
}

[Serializable, NetSerializable]
public sealed partial class SandRewindDoAfterEvent : SimpleDoAfterEvent
{
    public NetEntity Anchor;

    public SandRewindDoAfterEvent(NetEntity anchor)
    {
        Anchor = anchor;
    }
}
