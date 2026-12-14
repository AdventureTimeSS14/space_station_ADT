using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Wendigo;

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTWendigoComponent : Component
{
    [DataField]
    public EntProtoId ShockwaveProto = "ADTWendigoShockwave";

    [DataField]
    public EntProtoId SpiralShockwaveProto = "ADTWendigoShockwaveSpiral";

    [DataField]
    public EntProtoId WaveShockwaveProto = "ADTWendigoShockwaveWave";

    [DataField]
    public EntProtoId WaveAlternateShockwaveProto = "ADTWendigoShockwaveWaveAlternate";

    [DataField]
    public EntProtoId SlamSmokeProto = "ADTWendigoSlamSmoke";

    [DataField]
    public EntProtoId ExitPortalProto = "ADTWendigoExitPortal";

    [DataField]
    public float ShockwaveSpeed = 9f;

    [DataField]
    public float ShotgunShockwaveSpeed = 14f;

    [DataField]
    public float SpiralShockwaveSpeed = 8f;

    [DataField]
    public float WaveShockwaveSpeed = 5f;

    [DataField]
    public float AlternatingShockwaveSpeed = 10f;

    [DataField]
    public float AlternatingEnragedShockwaveSpeed = 7f;

    [DataField]
    public float ShockwaveRange = 32f;

    [DataField]
    public TimeSpan OpenFireCooldown = TimeSpan.FromSeconds(10);

    [DataField]
    public TimeSpan ShockwaveCooldown = TimeSpan.FromSeconds(3);

    [DataField]
    public TimeSpan ScreamCooldown = TimeSpan.FromSeconds(10);

    [DataField]
    public TimeSpan StompCooldown = TimeSpan.FromSeconds(0.5);

    [DataField]
    public float EnrageHealthFraction = 0.5f;

    [DataField]
    public float EnrageSpeedMultiplier = 1.5f;

    [DataField]
    public int StompRange = 1;

    [DataField]
    public TimeSpan StompStepDelay = TimeSpan.FromSeconds(0.1);

    [DataField]
    public float StompThrowDistance = 8f;

    [DataField]
    public int GroundSlamRange = 5;

    [DataField]
    public TimeSpan GroundSlamStepDelay = TimeSpan.FromSeconds(0.3);

    [DataField]
    public float GroundSlamThrowDistance = 8f;

    [DataField]
    public float SlamThrowSpeed = 14f;

    [DataField]
    public float SlamShakeRange = 4f;

    [DataField]
    public float SlamShakeDuration = 4f;

    [DataField]
    public float SlamShakeStrength = 0.6f;

    [DataField]
    public DamageSpecifier SlamDamage = new()
    {
        DamageDict = { { "Blunt", 20 } },
    };

    [DataField]
    public int TeleportRadius = 6;

    [DataField]
    public float ArenaRadius = 11f;

    [DataField]
    public List<float> ShotgunAngles = new() { -20f, -10f, 0f, 10f, 20f };

    [DataField]
    public int SpiralShots = 40;

    [DataField]
    public TimeSpan SpiralStepDelay = TimeSpan.FromSeconds(0.1);

    [DataField]
    public int SpiralNormalArms = 5;

    [DataField]
    public int SpiralEnragedArms = 2;

    [DataField]
    public float SpiralBaseAngleStep = 5f;

    [DataField]
    public float SpiralEnrageAccelDivisor = 6f;

    [DataField]
    public int AlternatingShotsPerWave = 24;

    [DataField]
    public int AlternatingWaves = 8;

    [DataField]
    public TimeSpan AlternatingDelay = TimeSpan.FromSeconds(0.6);

    [DataField]
    public TimeSpan AlternatingEnragedDelay = TimeSpan.FromSeconds(0.4);

    [DataField]
    public int WaveShotsPerRing = 6;

    [DataField]
    public int WaveRings = 12;

    [DataField]
    public TimeSpan WaveStepDelay = TimeSpan.FromSeconds(0.6);

    [DataField]
    public float WaveAngleStep = 5f;

    [DataField]
    public int ScreamRange = 7;

    [DataField]
    public TimeSpan ScreamDizzyDuration = TimeSpan.FromSeconds(12);

    [DataField]
    public TimeSpan ScreamDizzyPower = TimeSpan.FromSeconds(100);

    [DataField]
    public TimeSpan ScreamPreDelay = TimeSpan.FromSeconds(0.5);

    [DataField]
    public TimeSpan ScreamPostDelay = TimeSpan.FromSeconds(1);

    [DataField]
    public Color ScreamFlashColor = Color.FromHex("#88CCFF");

    [DataField]
    public TimeSpan ScreamFlashDuration = TimeSpan.FromSeconds(0.2);

    [DataField]
    public float ScreamShakeDuration = 12f;

    [DataField]
    public float ScreamShakeStrength = 0.8f;

    [DataField]
    public SoundSpecifier SlamSound = new SoundPathSpecifier("/Audio/ADT/Shadowling/bamf.ogg");

    [DataField]
    public SoundSpecifier ScreamSound = new SoundPathSpecifier("/Audio/Effects/demon_dies.ogg");

    [DataField]
    public SoundSpecifier TeleportSound = new SoundPathSpecifier("/Audio/Effects/teleport_arrival.ogg");

    [DataField]
    public SoundSpecifier ShotSound = new SoundPathSpecifier("/Audio/ADT/Colossus/invoke_general.ogg");

    [DataField]
    public SoundSpecifier DeathSound = new SoundPathSpecifier("/Audio/Effects/demon_dies.ogg");

    [DataField]
    public float ShotVolume = -8f;

    [DataField]
    public LocId SummonSpeech = "adt-wendigo-summon";

    [ViewVariables]
    public MapCoordinates? StartingCoords;

    [ViewVariables]
    public TimeSpan NextScreamTime;

    [ViewVariables]
    public TimeSpan NextStompTime;

    [ViewVariables]
    public TimeSpan ImmobilizedUntil;

    [ViewVariables]
    public bool Enraged;
}
