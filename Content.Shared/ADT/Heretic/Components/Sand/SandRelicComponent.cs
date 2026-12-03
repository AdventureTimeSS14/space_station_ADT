using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent]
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

    [DataField]
    public TimeSpan NextRewind;

    [DataField]
    public TimeSpan NextReturn;

    [DataField]
    public EntityUid? TempAnchor;

    [DataField]
    public SoundSpecifier RewindSound = new SoundPathSpecifier("/Audio/ADT/Heretic/sand_rewind.ogg");

    [DataField]
    public SoundSpecifier PointSound = new SoundPathSpecifier("/Audio/ADT/Heretic/sand_point.ogg");
}

[Serializable, NetSerializable]
public sealed partial class SandRewindDoAfterEvent : SimpleDoAfterEvent
{
    [NonSerialized]
    public EntityUid Anchor;

    public SandRewindDoAfterEvent(EntityUid anchor)
    {
        Anchor = anchor;
    }
}