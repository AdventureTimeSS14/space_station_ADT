using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.VoidSpark;

[RegisterComponent]
public sealed partial class ADTVoidSparkComponent : Component
{
    [DataField]
    public TimeSpan UseDelay = TimeSpan.FromSeconds(5);

    [DataField(required: true)]
    public EntProtoId Ember;

    [DataField]
    public SoundSpecifier? UseSound;
}

[RegisterComponent]
public sealed partial class ADTVoidSparkBearerComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Ember;

    [ViewVariables]
    public bool Ignited;

    [ViewVariables]
    public bool GibPrevented;
}

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class ADTVoidSparkEmberComponent : Component
{
    [DataField]
    public TimeSpan RebirthDelay = TimeSpan.FromSeconds(10);

    [DataField]
    public float HealthFraction = 0.5f;

    [DataField]
    public Dictionary<EntProtoId, TimeSpan> Effects = new();

    [DataField]
    public EntProtoId? RebirthEffect;

    [DataField]
    public SoundSpecifier? IgniteSound;

    [DataField]
    public SoundSpecifier? RebirthSound;

    [ViewVariables]
    public EntityUid? Body;

    [ViewVariables, AutoPausedField]
    public TimeSpan RebirthAt;
}

[Serializable, NetSerializable]
public sealed partial class ADTVoidSparkUseDoAfterEvent : SimpleDoAfterEvent;
