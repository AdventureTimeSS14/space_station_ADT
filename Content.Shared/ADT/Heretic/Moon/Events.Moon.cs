using Content.Shared.Actions;
using Content.Shared.Damage;
using Content.Shared.Heretic;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Heretic.Moon;

public sealed partial class EventHereticMindGate : EntityTargetActionEvent
{
    [DataField(required: true)]
    public DamageSpecifier SelfDamage = new();

    [DataField(required: true)]
    public DamageSpecifier TargetDamage = new();

    [DataField]
    public float SanityDamage = 20f;

    [DataField]
    public float MinDuration = 1f;

    [DataField]
    public float MaxExtraDuration = 14f;

    [DataField]
    public float DeafnessPerSecond = 0.5f;

    [DataField]
    public float KnockdownSanity = 40f;

    [DataField]
    public TimeSpan KnockdownTime = TimeSpan.FromSeconds(2);

    [DataField]
    public int Hallucinations = 2;

    [DataField]
    public List<EntProtoId> Statuses = new();

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/ADT/Heretic/curse.ogg");
}

public sealed partial class EventHereticLunarParade : InstantWorldTargetActionEvent
{
    [DataField]
    public EntProtoId Projectile = "ProjectileLunarParade";

    [DataField]
    public float ProjectileSpeed = 4f;

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/ADT/Heretic/cosmic_energy.ogg");
}

public sealed partial class EventHereticRingleadersRise : InstantActionEvent
{
    [DataField]
    public float Radius = 5f;

    [DataField]
    public EntProtoId Illusion = "MobMoonIllusion";

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/ADT/Heretic/moon_parade.ogg");
}

public sealed partial class EventHereticMoonlightEcho : InstantActionEvent
{
    [DataField]
    public float NearDistance = 15f;

    [DataField]
    public float MidDistance = 32f;
}

public sealed partial class EventHereticTouchOfMadness : EntityTargetActionEvent
{
    [DataField]
    public float SanityDamage = 20f;

    [DataField]
    public TimeSpan KnockdownTime = TimeSpan.FromSeconds(2);

    [DataField]
    public EntProtoId Fog = "HereticPaleFogMoon";

    [DataField]
    public int FogCount = 4;

    [DataField]
    public float FogRadius = 1.5f;
}

public sealed partial class HereticAscensionMoonEvent : HereticKnowledgeEvent
{
    [DataField]
    public int ConvertDivisor = 5;
}

[ByRefEvent]
public readonly record struct MoonHallucinationsEvent(EntityUid Victim, float Duration);
