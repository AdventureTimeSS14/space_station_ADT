using Content.Shared.ADT.Cult;
using Content.Shared.Damage;
using Content.Shared.Maps;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Cult;

[RegisterComponent]
public sealed partial class ADTCultTomeComponent : Component
{
    [DataField]
    public TimeSpan BuildCooldown = TimeSpan.FromSeconds(60);

    [DataField]
    public TimeSpan DismantleCooldown = TimeSpan.FromSeconds(30);

    [DataField]
    public TimeSpan RuneCooldown = TimeSpan.FromSeconds(10);

    [DataField]
    public TimeSpan ScribeTime = TimeSpan.FromSeconds(3);

    [DataField]
    public TimeSpan DismantleTime = TimeSpan.FromSeconds(2);

    [DataField]
    public float CostMultiplier = 1f;

    [DataField]
    public bool OnlyTerritory;

    [DataField]
    public bool RepeatBuild;

    [DataField]
    public float HereticBurn;

    [DataField]
    public EntProtoId HereticEffect = "StatusEffectBlindness";

    [DataField]
    public TimeSpan HereticEffectTime = TimeSpan.FromSeconds(3);

    [DataField]
    public SoundSpecifier ReactionSound = new SoundPathSpecifier("/Audio/ADT/Cult/holy.ogg");

    [ViewVariables]
    public bool Dismantling;

    [ViewVariables]
    public EntityUid? ReactionTarget;
}

public enum ADTCultRuneKind : byte
{
    Heaven,
    FromHeaven,
    Teleport,
    Capture,
    Beacon,
    Future,
    ItemTeleport,
    Wall,
    BloodBoil,
    ChargePylons,
}

[RegisterComponent]
public sealed partial class ADTCultRuneComponent : Component
{
    [DataField(required: true)]
    public ADTCultRuneKind Kind;

    [DataField]
    public bool SingleUse;

    [DataField]
    public string Product = string.Empty;

    [DataField]
    public LocId RuneName;

    [ViewVariables]
    public NetUserId? Owner;

    [ViewVariables]
    public string? TeleportId;

    [ViewVariables]
    public EntityCoordinates? Destination;

    [ViewVariables]
    public EntityUid? Spawned;

    [DataField]
    public EntProtoId? SpawnedPrototype;

    [DataField]
    public EntProtoId? FromHeavenRune;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(2);

    [DataField]
    public float HereticDamage = 120;

    [DataField]
    public float MaxHereticDamage = 45;

    [DataField]
    public float CultistDamage = 65;

    [DataField]
    public float GibChance = 0.05f;

    [DataField]
    public SoundSpecifier ItemSound = new SoundPathSpecifier("/Audio/ADT/Cult/summon_items.ogg");
}

[RegisterComponent]
public sealed partial class ADTCultCaptureComponent : Component
{
    [ViewVariables]
    public EntityUid Rune;

    [ViewVariables]
    public EntityUid Grid;

    [ViewVariables]
    public EntProtoId Area;

    [ViewVariables]
    public List<(EntityUid? Entity, Vector2i Tile)> Queue = new();

    [ViewVariables]
    public int Index;

    [ViewVariables]
    public int Quarter;

    [ViewVariables]
    public TimeSpan Next;

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(1);

    [ViewVariables]
    public bool Finished;

    [DataField]
    public EntProtoId Effect = "ADTEffectCultCapture";
}

[RegisterComponent]
public sealed partial class ADTCultConvertedComponent : Component
{
    [DataField]
    public EntProtoId? Original;
}

[RegisterComponent]
public sealed partial class ADTCultPylonComponent : Component
{
    [DataField]
    public EntProtoId ChargedPrototype = "ADTCultPylonCharged";

    [DataField]
    public TimeSpan ChargedTime = TimeSpan.FromMinutes(2);

    [DataField]
    public int Range = 5;

    [DataField]
    public DamageSpecifier Healing = new();

    [DataField]
    public TimeSpan CorruptionDelay = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan CorruptionDelayGrowth = TimeSpan.FromSeconds(0.5);

    [ViewVariables]
    public TimeSpan NextCorruption;

    [ViewVariables]
    public TimeSpan NextHeal;

    [ViewVariables]
    public List<Vector2i> Tiles = new();
}

[RegisterComponent]
public sealed partial class ADTCultChargedPylonComponent : Component
{
    [DataField]
    public EntProtoId Prototype = "ADTCultPylon";

    [ViewVariables]
    public TimeSpan? RevertTime;
}

[RegisterComponent]
public sealed partial class ADTCultForgeComponent : Component
{
    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/ADT/Cult/cult_equip.ogg");

    [DataField]
    public TimeSpan ActiveTime = TimeSpan.FromSeconds(1);

    [ViewVariables]
    public TimeSpan? ActiveUntil;
}

[RegisterComponent]
public sealed partial class ADTCultTechTableComponent : Component
{
    [DataField]
    public TimeSpan ResearchTime = TimeSpan.FromMinutes(15);

    [DataField]
    public float PylonReduction = 2.2f;

    [DataField]
    public float PylonRange = 3f;

    [DataField]
    public int AspectUpgradeCost = 50;

    [DataField]
    public int AspectNewBase = 50;

    [DataField]
    public int AspectNewPerAspect = 25;

    [DataField]
    public int AspectNewMin = 100;

    [ViewVariables]
    public string? Current;

    [ViewVariables]
    public string CurrentName = string.Empty;

    [ViewVariables]
    public TimeSpan EndTime;

    [ViewVariables]
    public List<EntityUid> Pylons = new();
}

[RegisterComponent]
public sealed partial class ADTCultTortureTableComponent : Component
{
    [ViewVariables]
    public bool Charged;
}

[RegisterComponent]
public sealed partial class ADTCultAnomalyComponent : Component
{
    [DataField]
    public int MinFavor = 1;

    [DataField]
    public int MaxFavor = 5;
}

[RegisterComponent]
public sealed partial class ADTCultStationPortalComponent : Component
{
    [DataField]
    public TimeSpan Paralyze = TimeSpan.FromSeconds(5);
}

[RegisterComponent]
public sealed partial class ADTCultStatueComponent : Component
{
    [DataField]
    public SoundSpecifier BreakSound = new SoundPathSpecifier("/Audio/ADT/Cult/ghost2.ogg");

    [DataField]
    public EntProtoId Smoke = "Smoke";

    [DataField]
    public string Reagent = "Blood";

    [DataField]
    public float Amount = 10;

    [DataField]
    public float SmokeDuration = 5;

    [DataField]
    public int SmokeSpread = 10;

    [DataField]
    public bool Viewpoint = true;
}

[RegisterComponent]
public sealed partial class ADTCultHardStructureComponent : Component
{
    [DataField]
    public float Damage = 3;

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/ADT/Cult/hit_statue.ogg");
}

public sealed class ADTCultTomeRejectEvent(EntityUid tome, EntityUid user) : EntityEventArgs
{
    public readonly EntityUid Tome = tome;
    public readonly EntityUid User = user;
}
