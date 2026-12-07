using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Hookah;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class ADTHookahComponent : Component
{
    [DataField]
    public string BowlSlot = "bowl";

    [DataField]
    public List<string> CoalSlots = new()
    {
        "coal1",
        "coal2",
        "coal3",
        "coal4",
    };

    [DataField]
    public int OptimalCoals = 3;

    [DataField]
    public TimeSpan HeatUpTime = TimeSpan.FromSeconds(30);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan? HeatStart;

    [DataField]
    public int Hoses = 2;

    [DataField]
    public EntProtoId HoseProto = "ADTHookahHose";

    [DataField]
    public float HoseLength = 1.5f;

    [DataField]
    public TimeSpan PuffDelay = TimeSpan.FromSeconds(2.5);

    [DataField]
    public FixedPoint2 PuffAmount = 0.5;

    [DataField]
    public float ColdPuffModifier = 0.5f;

    [DataField]
    public EntProtoId ExhaleEffect = "ADTHookahExhaleEffect";

    [DataField]
    public SoundSpecifier PuffSound = new SoundPathSpecifier("/Audio/Ambience/bubbling.ogg",
        AudioParams.Default.WithPitchScale(0.7f).WithVolume(-3f).WithLoop(true));

    [DataField]
    public float PuffSoundMaxOffset = 6f;

    [DataField]
    public string FlaskSolution = "flask";

    [DataField]
    public List<ADTHookahLiquidProfile> Liquids = new();

    [DataField]
    public float ColdTemperature = 283f;

    [DataField]
    public float HotTemperature = 323f;

    [DataField]
    public float ColdHarshness = -0.2f;

    [DataField]
    public float HotHarshness = 0.3f;

    [DataField]
    public float DryHarshness = 1f;

    [DataField]
    public DamageSpecifier DryDamage = new();

    [DataField]
    public float OverheatHarshness = 0.5f;

    [DataField]
    public float OverheatBurnModifier = 1.5f;

    [DataField]
    public FixedPoint2 OverflowVolume = 80;

    [DataField]
    public FixedPoint2 OverflowSip = 2;

    [DataField]
    public string CoughEmote = "Cough";

    [DataField]
    public EntProtoId HighEffect = "StatusEffectWoozy";

    [DataField]
    public TimeSpan HighPerPuff = TimeSpan.FromSeconds(15);

    [DataField]
    public TimeSpan HighMax = TimeSpan.FromSeconds(100);

    [DataField]
    public EntProtoId VisionEffect = "StatusEffectSeeingRainbow";

    [DataField]
    public TimeSpan VisionThreshold = TimeSpan.FromSeconds(80);

    [DataField]
    public TimeSpan VisionPerPuff = TimeSpan.FromSeconds(25);

    [DataField]
    public TimeSpan VisionMax = TimeSpan.FromSeconds(150);

    [DataField]
    public string LaughEmote = "Laugh";

    [DataField]
    public TimeSpan LaughThreshold = TimeSpan.FromSeconds(50);

    [DataField]
    public SoundSpecifier ExhaleSound = new SoundPathSpecifier("/Audio/Effects/quick_exhale.ogg");

    [DataField]
    public float LaughChance = 0.3f;

    [ViewVariables]
    public List<EntityUid> ActiveHoses = new();

    [ViewVariables]
    public int Puffing;

    [ViewVariables]
    public EntityUid? PuffAudio;
}

[DataDefinition]
public sealed partial class ADTHookahLiquidProfile
{
    [DataField(required: true)]
    public List<ProtoId<ReagentPrototype>> Reagents = new();

    [DataField]
    public float Harshness;

    [DataField]
    public float Strength = 1f;

    [DataField]
    public EntProtoId? Exhale;

    [DataField]
    public LocId? Message;
}

[RegisterComponent]
public sealed partial class ADTHookahTobaccoComponent : Component
{
    [DataField]
    public LocId? Flavor;
}

[RegisterComponent]
public sealed partial class ADTHookahHoseComponent : Component
{
    [ViewVariables]
    public EntityUid? Hookah;

    [ViewVariables]
    public EntityUid? Holder;
}

[RegisterComponent]
public sealed partial class ADTHookahSmokerComponent : Component
{
    [ViewVariables]
    public HashSet<EntityUid> Hoses = new();
}

[Serializable, NetSerializable]
public sealed partial class ADTHookahPuffDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public enum ADTHookahVisuals : byte
{
    Tobacco,
    Coals,
    HoseFree,
    Bubbling,
}

[Serializable, NetSerializable]
public enum ADTHookahCoalState : byte
{
    None,
    Unlit,
    Lit,
    Ash,
}
