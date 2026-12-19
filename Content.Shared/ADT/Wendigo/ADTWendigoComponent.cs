using Content.Shared.Damage;
using Content.Shared.Tag;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Wendigo;

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTWendigoComponent : Component
{
    [DataField]
    public EntProtoId FrostTelegraphProto = "ADTWendigoFrostTelegraph";

    [DataField]
    public EntProtoId FrostTrapProto = "ADTWendigoFrostTrap";

    [DataField]
    public EntProtoId ClawSlashProto = "ADTWendigoClawSlash";

    [DataField]
    public EntProtoId BlizzardBurstProto = "ADTWendigoBlizzardBurst";

    [DataField]
    public EntProtoId SlamSmokeProto = "ADTWendigoSlamSmoke";

    [DataField]
    public EntProtoId ExitPortalProto = "ADTWendigoExitPortal";

    [DataField]
    public EntProtoId FrostbiteEffect = "ADTStatusEffectWendigoFrostbite";

    [DataField]
    public EntProtoId BloodPuddleProto = "PuddleBloodSmall";

    [DataField]
    public TimeSpan OpenFireCooldown = TimeSpan.FromSeconds(2.5);

    [DataField]
    public TimeSpan StalkCooldown = TimeSpan.FromSeconds(14);

    [DataField]
    public TimeSpan PounceCooldown = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan FrostRuptureCooldown = TimeSpan.FromSeconds(9);

    [DataField]
    public TimeSpan HowlCooldown = TimeSpan.FromSeconds(16);

    [DataField]
    public TimeSpan FeastCooldown = TimeSpan.FromSeconds(10);

    [DataField]
    public TimeSpan StompCooldown = TimeSpan.FromSeconds(0.7);

    [DataField]
    public TimeSpan StalkDuration = TimeSpan.FromSeconds(3.5);

    [DataField]
    public float StalkVisibility = -0.35f;

    [DataField]
    public float StalkSpeedMultiplier = 1.45f;

    [DataField]
    public int StalkSnowBurstCount = 12;

    [DataField]
    public float StalkSnowSpread = 2.5f;

    [DataField]
    public TimeSpan StalkAmbushDelay = TimeSpan.FromSeconds(1.6);

    [DataField]
    public int StalkRepositionRadius = 5;

    [DataField]
    public float PounceRange = 10f;

    [DataField]
    public float PounceMinRange = 2f;

    [DataField]
    public float PounceSpeed = 20f;

    [DataField]
    public TimeSpan PounceMaxDuration = TimeSpan.FromSeconds(0.6);

    [DataField]
    public float PounceCollisionRadius = 1.35f;

    [DataField]
    public DamageSpecifier PounceDamage = new()
    {
        DamageDict =
        {
            { "Slash", 25 },
            { "Piercing", 10 },
        },
    };

    [DataField]
    public float PounceBleed = 3f;

    [DataField]
    public TimeSpan PounceKnockdown = TimeSpan.FromSeconds(0.8);

    [DataField]
    public int EnragedPounceFrostCount = 4;

    [DataField]
    public TimeSpan FrostTelegraphDelay = TimeSpan.FromSeconds(1.2);

    [DataField]
    public int FrostTrapCount = 5;

    [DataField]
    public int FrostEnragedTrapCount = 8;

    [DataField]
    public float FrostSpreadRadius = 3.5f;

    [DataField]
    public TimeSpan FrostTrapLifetime = TimeSpan.FromSeconds(7);

    [DataField]
    public TimeSpan FrostbiteDuration = TimeSpan.FromSeconds(4);

    [DataField]
    public int HowlRange = 8;

    [DataField]
    public TimeSpan HowlWindupDuration = TimeSpan.FromSeconds(0.9);

    [DataField]
    public TimeSpan HowlFrostDuration = TimeSpan.FromSeconds(4.5);

    [DataField]
    public Color HowlFlashColor = Color.FromHex("#0088FF");

    [DataField]
    public TimeSpan HowlFlashDuration = TimeSpan.FromSeconds(0.8);

    [DataField]
    public float HowlShakeDuration = 22f;

    [DataField]
    public float HowlShakeStrength = 1.6f;

    [DataField]
    public int HowlEffectRange = 12;

    [DataField]
    public TimeSpan HowlJitterDuration = TimeSpan.FromSeconds(3);

    [DataField]
    public float HowlJitterAmplitude = 15f;

    [DataField]
    public float HowlJitterFrequency = 8f;

    [DataField]
    public float HowlLightFlickerMin = 3f;

    [DataField]
    public float HowlLightFlickerMax = 6f;

    [DataField]
    public LocId HowlSpeech = "adt-wendigo-howl";

    [DataField]
    public float FeastRange = 2.2f;

    [DataField]
    public DamageSpecifier FeastDamage = new()
    {
        DamageDict =
        {
            { "Piercing", 30 },
            { "Slash", 15 },
        },
    };

    [DataField]
    public float FeastBleed = 4f;

    [DataField]
    public DamageSpecifier FeastHeal = new()
    {
        DamageDict =
        {
            { "Blunt", -60 },
            { "Slash", -60 },
            { "Piercing", -60 },
            { "Heat", -60 },
            { "Cold", -60 },
        },
    };

    [DataField]
    public TimeSpan BloodFrenzyDuration = TimeSpan.FromSeconds(6);

    [DataField]
    public float BloodFrenzySpeedMultiplier = 1.25f;

    [DataField]
    public float EnrageHealthFraction = 0.5f;

    [DataField]
    public float EnrageSpeedMultiplier = 1.35f;

    [DataField]
    public int StompRange = 1;

    [DataField]
    public DamageSpecifier StompDamage = new()
    {
        DamageDict =
        {
            { "Blunt", 10 },
            { "Cold", 5 },
        },
    };

    [DataField]
    public float StompThrowDistance = 3f;

    [DataField]
    public float StompThrowSpeed = 12f;

    [DataField]
    public float SlamShakeRange = 4f;

    [DataField]
    public float SlamShakeDuration = 6f;

    [DataField]
    public float SlamShakeStrength = 1f;

    [DataField]
    public float ArenaRadius = 12f;

    [DataField]
    public SoundSpecifier StalkSound = new SoundPathSpecifier("/Audio/Effects/Weather/wind_3_1.ogg");

    [DataField]
    public SoundSpecifier PounceSound = new SoundPathSpecifier("/Audio/ADT/Vampire/Effects/Vampire/claw_slash1.ogg");

    [DataField]
    public SoundSpecifier FrostCrackSound = new SoundPathSpecifier("/Audio/Effects/glass_crack1.ogg");

    [DataField]
    public SoundSpecifier HowlSound = new SoundPathSpecifier("/Audio/Effects/demon_dies.ogg");

    [DataField]
    public SoundSpecifier FeastSound = new SoundPathSpecifier("/Audio/ADT/Vampire/Effects/Vampire/bite_crunch.ogg");

    [DataField]
    public SoundSpecifier SlamSound = new SoundPathSpecifier("/Audio/ADT/Shadowling/bamf.ogg");

    [DataField]
    public SoundSpecifier DeathSound = new SoundPathSpecifier("/Audio/Effects/demon_dies.ogg");

    [DataField]
    public ProtoId<TagPrototype> TreeTag = "ADTTree";

    [DataField]
    public float TreeSmashRange = 1.15f;

    [DataField]
    public TimeSpan TreeSmashDelay = TimeSpan.FromSeconds(0.15);

    [DataField]
    public TimeSpan TreeSmashCooldown = TimeSpan.FromSeconds(0.45);

    [DataField]
    public DamageSpecifier TreeSmashDamage = new()
    {
        DamageDict =
        {
            { "Slash", 50 },
            { "Structural", 200 },
        },
    };

    [ViewVariables]
    public MapCoordinates? StartingCoords;

    [ViewVariables]
    public TimeSpan NextStalkAt;

    [ViewVariables]
    public TimeSpan NextPounceAt;

    [ViewVariables]
    public TimeSpan NextFrostAt;

    [ViewVariables]
    public TimeSpan NextHowlAt;

    [ViewVariables]
    public TimeSpan NextFeastAt;

    [ViewVariables]
    public TimeSpan NextStompAt;

    [ViewVariables]
    public TimeSpan StalkUntil;

    [ViewVariables]
    public uint StalkSequence;

    [ViewVariables]
    public TimeSpan BloodFrenzyUntil;

    [ViewVariables]
    public TimeSpan ImmobilizedUntil;

    [ViewVariables]
    public TimeSpan PounceUntil;

    [ViewVariables]
    public TimeSpan NextTreeSmashAt;

    [ViewVariables]
    public EntityUid? BlockedByTree;

    [ViewVariables]
    public TimeSpan BlockedByTreeAt;

    [ViewVariables]
    public bool Enraged;

    [ViewVariables]
    public bool PendingStomp;
}

[Serializable, NetSerializable]
public enum ADTWendigoVisuals : byte
{
    Frenzied,
}
