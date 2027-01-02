using System.Numerics;
using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.SpaceWhale;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class ADTSpaceWhaleComponent : Component
{
    [DataField]
    public float CruiseSpeed = 11f;

    [DataField]
    public float ChaseSpeed = 26f;

    [DataField]
    public float Acceleration = 12f;

    [DataField]
    public Angle TurnRate = Angle.FromDegrees(80);

    [DataField]
    public Angle WanderTurn = Angle.FromDegrees(15);

    [DataField]
    public float PassDistance = 2.5f;

    [DataField]
    public float OvershootDistance = 45f;

    [DataField]
    public float HeadReach = 1.2f;

    [DataField]
    public float BreachDistance = 4f;

    [DataField]
    public float HullMargin = 2.2f;

    [DataField]
    public float HullCover = 0.6f;

    [DataField]
    public float MinTurnRadius = 4f;

    [DataField]
    public float CoilRelief = 0.08f;

    [DataField]
    public Angle CoilLimit = Angle.FromDegrees(300);

    [DataField]
    public float CoilEscape = 25f;

    [DataField]
    public Angle Wiggle = Angle.FromDegrees(7);

    [DataField]
    public float WiggleFrequency = 0.3f;

    [DataField]
    public float FrameRate = 5f;

    [DataField]
    public float FrameRange = 60f;

    [DataField]
    public float FrameLimitFactor = 0.6f;

    [DataField]
    public float MaxTotalSpeed = 50f;

    [DataField]
    public float StrikeRadius = 1.8f;

    [DataField]
    public DamageSpecifier BiteDamage = new();

    [DataField]
    public float WallDamageFraction = 0.3f;

    [DataField]
    public float StructureDamageFraction = 0.5f;

    [DataField]
    public SoundSpecifier? BiteSound;

    [DataField]
    public SoundSpecifier? BreachSound;

    [DataField]
    public float ShakeRange = 12f;

    [DataField]
    public float ShakeStrength = 1f;

    [DataField]
    public bool Fighting;

    [DataField]
    public float MaxSpeed = 45f;

    [DataField]
    public float OrbitSpeed = 18f;

    [DataField]
    public float OrbitPadding = 12f;

    [DataField]
    public Angle AttackTurnRate = Angle.FromDegrees(240);

    [DataField]
    public float AttackAcceleration = 60f;

    [DataField]
    public TimeSpan AttackCooldown = TimeSpan.FromSeconds(6);

    [DataField]
    public TimeSpan EnragedCooldown = TimeSpan.FromSeconds(4);

    [DataField]
    public TimeSpan AttackTimeout = TimeSpan.FromSeconds(8);

    [DataField]
    public float EnrageFraction = 0.5f;

    [DataField]
    public Color FlashColor = Color.FromHex("#8172B7");

    [DataField]
    public SoundSpecifier? RoarSound;

    [DataField]
    public Dictionary<ADTSpaceWhaleAttack, float> AttackWeights = new();

    [DataField]
    public TimeSpan EmergeTelegraph = TimeSpan.FromSeconds(1.8);

    [DataField]
    public TimeSpan EmergeTimeout = TimeSpan.FromSeconds(4.5);

    [DataField]
    public float EmergeLength = 12f;

    [DataField]
    public float EmergeWidth = 1.5f;

    [DataField]
    public float EmergeSpeed = 20f;

    [DataField]
    public float EmergeDamageFactor = 0.4f;

    [DataField]
    public float EmergeThrowDistance = 2f;

    [DataField]
    public float EmergeThrowSpeed = 7f;

    [DataField]
    public TimeSpan RumbleInterval = TimeSpan.FromSeconds(0.35);

    [DataField]
    public float RumbleStrength = 0.15f;

    [DataField]
    public SoundSpecifier? RumbleSound;

    [DataField]
    public List<EntProtoId> CrackPrototypes = new();

    [DataField]
    public EntProtoId? DustPrototype;

    [DataField]
    public TimeSpan SpitWindup = TimeSpan.FromSeconds(0.9);

    [DataField]
    public TimeSpan SpitInterval = TimeSpan.FromSeconds(0.6);

    [DataField]
    public int SpitCount = 1;

    [DataField]
    public int EnragedSpitCount = 3;

    [DataField]
    public float SpitSpeed = 14f;

    [DataField]
    public float SpitOffset = 2.2f;

    [DataField]
    public EntProtoId? SpitPrototype;

    [DataField]
    public SoundSpecifier? SpitSound;

    [DataField]
    public TimeSpan RamWindup = TimeSpan.FromSeconds(1.6);

    [DataField]
    public float RamSpeed = 45f;

    [DataField]
    public float RamRadius = 2.8f;

    [DataField]
    public float RamPush = 6f;

    [DataField]
    public float PushDuration = 1.2f;

    [DataField]
    public TimeSpan RamStun = TimeSpan.FromSeconds(2);

    [DataField]
    public LocId RamWarning = "adt-space-whale-ram-warning";

    [DataField]
    public SoundSpecifier? RamSound;

    [DataField]
    public float ArmorFactor = 0.1f;

    [DataField]
    public float ExposedFactor = 1.5f;

    [DataField]
    public TimeSpan ExposeTime = TimeSpan.FromSeconds(8);

    [DataField]
    public TimeSpan SlowTime = TimeSpan.FromSeconds(4);

    [DataField]
    public float SlowFactor = 0.6f;

    [DataField]
    public int MinSegments = 8;

    [DataField]
    public TimeSpan SeverInterval = TimeSpan.FromSeconds(0.12);

    [DataField]
    public EntProtoId? SeverEffect;

    [DataField]
    public SoundSpecifier? SeverSound;

    [DataField]
    public TimeSpan WatchInterval = TimeSpan.FromSeconds(0.5);

    [DataField]
    public float WatchRange = 90f;

    [DataField]
    public SoundSpecifier? HurtSound;

    [DataField]
    public TimeSpan ForgetTime = TimeSpan.FromSeconds(20);

    [DataField]
    public TimeSpan RetreatTime = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan LeaveTime = TimeSpan.FromSeconds(15);

    [DataField]
    public float CrewRange = 100f;

    [DataField]
    public TimeSpan CrewCheckInterval = TimeSpan.FromSeconds(1);

    [DataField]
    public TimeSpan WarnTime = TimeSpan.FromMinutes(2);

    [DataField]
    public float WarnOrbitPadding = 10f;

    [DataField]
    public List<LocId> WarnLines = new();

    [DataField]
    public LocId HuntLine = "adt-space-whale-hunt-line";

    [DataField]
    public LocId RetreatLine = "adt-space-whale-retreat-line";

    [DataField]
    public TimeSpan CorpseLifetime = TimeSpan.FromMinutes(10);

    [DataField]
    public float RiftDistance = 500f;

    [DataField]
    public float RiftRange = 40f;

    [DataField]
    public TimeSpan RiftDelay = TimeSpan.FromSeconds(2.5);

    [DataField]
    public TimeSpan RiftLinger = TimeSpan.FromSeconds(4);

    [DataField]
    public TimeSpan RiftCooldown = TimeSpan.FromSeconds(10);

    [DataField]
    public EntProtoId? RiftPrototype;

    [DataField]
    public SoundSpecifier? RiftSound;

    [DataField]
    public LocId RiftLine = "adt-space-whale-rift-line";

    [DataField]
    public float BiteChaseRange = 200f;

    [DataField]
    public TimeSpan BiteRiftDelay = TimeSpan.FromSeconds(1.2);

    [DataField]
    public float BiteRiftOffset = 12f;

    [DataField]
    public TimeSpan BiteWindup = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan BiteReserve = TimeSpan.FromSeconds(5);

    [DataField]
    public float BiteDistance = 20f;

    [DataField]
    public float BiteSpeed = 25f;

    [DataField]
    public float BiteRadius = 4f;

    [DataField]
    public float BiteWallFraction = 0.5f;

    [DataField]
    public float BiteStructureFraction = 0.7f;

    [DataField]
    public float BitePush = 4f;

    [DataField]
    public float BiteCoast = 45f;

    [DataField]
    public LocId BiteLine = "adt-space-whale-bite-line";

    [DataField]
    public LocId BiteWarning = "adt-space-whale-bite-warning";

    [DataField]
    public LocId HyperspaceWarning = "adt-space-whale-hyperspace-warning";

    [ViewVariables]
    public Vector2 Direction = new(0f, -1f);

    [ViewVariables]
    public float Speed;

    [ViewVariables]
    public bool Leaving;

    [ViewVariables]
    public bool Overshooting;

    [ViewVariables]
    public float OvershootStart;

    [ViewVariables]
    public Vector2 LastPosition;

    [ViewVariables]
    public float Travelled;

    [ViewVariables]
    public Vector2 FrameVelocity;

    [ViewVariables]
    public float CoastUntil;

    [ViewVariables]
    public float OrbitSide;

    [ViewVariables]
    public float Coil;

    [ViewVariables, AutoPausedField]
    public TimeSpan NextSever;

    [ViewVariables, AutoPausedField]
    public TimeSpan NextWatch;

    [ViewVariables]
    public Dictionary<ICommonSession, HashSet<EntityUid>> Watchers = new();

    [ViewVariables]
    public EntityUid? NoseHull;

    [ViewVariables]
    public bool OverHull;

    [ViewVariables]
    public float BreachStart;

    [ViewVariables]
    public List<ADTSpaceWhaleSurface> Surfaces = new();

    [ViewVariables]
    public HashSet<EntityUid> Struck = new();

    [ViewVariables]
    public bool Enraged;

    [ViewVariables]
    public ADTSpaceWhaleAttack Attack;

    [ViewVariables]
    public ADTSpaceWhaleAttack LastAttack;

    [ViewVariables, AutoPausedField]
    public TimeSpan AttackStart;

    [ViewVariables, AutoPausedField]
    public TimeSpan NextStep;

    [ViewVariables, AutoPausedField]
    public TimeSpan SlowedUntil;

    [ViewVariables, AutoPausedField]
    public TimeSpan? ForgetAt;

    [ViewVariables]
    public EntityUid? Prey;

    [ViewVariables]
    public EntityUid? PreyGrid;

    [ViewVariables]
    public bool Summoned;

    [ViewVariables]
    public bool Hunting;

    [ViewVariables, AutoPausedField]
    public TimeSpan? WarnUntil;

    [ViewVariables]
    public int WarnedLines;

    [ViewVariables, AutoPausedField]
    public TimeSpan NextCrewCheck;

    [ViewVariables]
    public EntityUid? HomeMap;

    [ViewVariables]
    public EntityUid? Rift;

    [ViewVariables, AutoPausedField]
    public TimeSpan? RiftAt;

    [ViewVariables, AutoPausedField]
    public TimeSpan NextRift;

    [ViewVariables]
    public bool InHyperspace;

    [ViewVariables]
    public bool Landed;

    [ViewVariables]
    public bool Executing;

    [ViewVariables]
    public bool Passing;

    [ViewVariables]
    public bool Passed;

    [ViewVariables]
    public int StepsLeft;

    [ViewVariables]
    public EntityUid AttackGrid;

    [ViewVariables]
    public Vector2 RunStart;

    [ViewVariables]
    public Vector2 RunEnd;

    [ViewVariables]
    public List<EntityUid> Cracks = new();
}

public enum ADTSpaceWhaleAttack : byte
{
    None,
    Emerge,
    Spit,
    Ram,
    Bite,
}

public sealed class ADTSpaceWhaleSurface(EntityUid grid, Vector2 start, Vector2 end)
{
    public readonly EntityUid Grid = grid;
    public readonly Vector2 Start = start;
    public readonly Vector2 End = end;
    public bool HeadInside = true;
    public bool Occupied = true;
}
