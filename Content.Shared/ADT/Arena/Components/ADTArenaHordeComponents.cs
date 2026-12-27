using System.Numerics;
using Content.Shared.Damage.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Arena.Components;

[RegisterComponent]
public sealed partial class ADTArenaHordeRuleComponent : Component
{
    [DataField]
    public float Duration = 900f;

    [DataField]
    public List<ADTArenaHordeWave> Waves = new();

    [DataField]
    public List<ADTArenaHordeSwarm> Swarms = new();

    [DataField]
    public List<ProtoId<ADTArenaHordeUpgradePrototype>> Upgrades = new();

    [DataField]
    public ProtoId<ADTArenaHordeUpgradePrototype> StartingWeapon = "ADTArenaHordeBolt";

    [DataField]
    public int MaxWeapons = 6;

    [DataField]
    public int MaxPassives = 6;

    [DataField]
    public int MaxEnemies = 180;

    [DataField]
    public int MaxEnemiesPerPlayer = 30;

    [DataField]
    public int MaxGems = 150;

    [DataField]
    public float SpawnMin = 12.5f;

    [DataField]
    public float SpawnMax = 16f;

    [DataField]
    public float RelocateDistance = 20f;

    [DataField]
    public float PlayerScaling = 0.85f;

    [DataField]
    public float HealthPerPlayer = 0.25f;

    [DataField]
    public float DamagePerPlayer = 0.1f;

    [DataField]
    public float XpSharePerPlayer = 0.3f;

    [DataField]
    public float HealthPerMinute = 0.06f;

    [DataField]
    public float HealthPerMinuteSquared = 0.012f;

    [DataField]
    public float BossPlayerScaling = 0.6f;

    [DataField]
    public int XpBase = 5;

    [DataField]
    public int XpPerLevel = 6;

    [DataField]
    public float BaseMagnet = 1.6f;

    [DataField]
    public float GemSpeed = 9f;

    [DataField]
    public ProtoId<DamageTypePrototype> DamageType = "Blunt";

    [DataField]
    public float ContactRange = 0.4f;

    [DataField]
    public float ContactCooldown = 0.5f;

    [DataField]
    public float ReviveTime = 3f;

    [DataField]
    public float ReviveRange = 1.3f;

    [DataField]
    public float ReviveDamage = 50f;

    [DataField]
    public float HealChance = 0.012f;

    [DataField]
    public float HealAmount = 30f;

    [DataField]
    public float MagnetChance = 0.003f;

    [DataField]
    public float LevelUpHeal = 5f;

    [DataField]
    public EntProtoId GemSmall = "ADTArenaHordeGemSmall";

    [DataField]
    public EntProtoId GemMedium = "ADTArenaHordeGemMedium";

    [DataField]
    public EntProtoId GemLarge = "ADTArenaHordeGemLarge";

    [DataField]
    public EntProtoId HealPickup = "ADTArenaHordeHeal";

    [DataField]
    public EntProtoId MagnetPickup = "ADTArenaHordeMagnet";

    [DataField]
    public EntProtoId BombMarker = "ADTArenaHordeBombPrimed";

    [DataField]
    public SoundSpecifier GemSound = new SoundPathSpecifier("/Audio/Effects/pop_high.ogg", AudioParams.Default.WithVolume(-8f));

    [DataField]
    public SoundSpecifier LevelSound = new SoundPathSpecifier("/Audio/Effects/Arcade/player_charge.ogg");

    [DataField]
    public SoundSpecifier HealSound = new SoundPathSpecifier("/Audio/Effects/Arcade/player_heal.ogg");

    [DataField]
    public SoundSpecifier HitSound = new SoundPathSpecifier("/Audio/Effects/weak_hit1.ogg", AudioParams.Default.WithVolume(-6f));

    [DataField]
    public SoundSpecifier DeathSound = new SoundPathSpecifier("/Audio/Effects/pop.ogg", AudioParams.Default.WithVolume(-4f));

    [DataField]
    public SoundSpecifier HurtSound = new SoundPathSpecifier("/Audio/Effects/bite.ogg");

    [DataField]
    public SoundSpecifier BossSound = new SoundPathSpecifier("/Audio/Effects/alert.ogg");

    [DataField]
    public SoundSpecifier VictorySound = new SoundPathSpecifier("/Audio/Effects/Arcade/win.ogg");

    [DataField]
    public SoundSpecifier DefeatSound = new SoundPathSpecifier("/Audio/Effects/Arcade/gameover.ogg");

    [DataField]
    public SoundSpecifier ReviveSound = new SoundPathSpecifier("/Audio/Effects/Arcade/player_heal.ogg");

    [ViewVariables]
    public TimeSpan StartedAt;

    [ViewVariables]
    public bool Running;

    [ViewVariables]
    public bool Finished;

    [ViewVariables]
    public MapId MapId = MapId.Nullspace;

    [ViewVariables]
    public EntityUid? Grid;

    [ViewVariables]
    public Matrix3x2 InvGridMatrix = Matrix3x2.Identity;

    [ViewVariables]
    public List<Vector2> SpawnSpots = new();

    [ViewVariables]
    public HashSet<Vector2i> Floor = new();

    [ViewVariables]
    public HashSet<Vector2i> Blocked = new();

    [ViewVariables]
    public Dictionary<int, float> NextWave = new();

    [ViewVariables]
    public int NextSwarm;

    [ViewVariables]
    public List<ADTArenaHordeBomb> Bombs = new();

    [ViewVariables]
    public TimeSpan NextHud;

    [ViewVariables]
    public TimeSpan NextRelocate;

    [ViewVariables]
    public TimeSpan BannerUntil;

    [ViewVariables]
    public bool HudDirty;
}

[DataDefinition]
public sealed partial class ADTArenaHordeWave
{
    [DataField(required: true)]
    public EntProtoId Enemy;

    [DataField]
    public float Start;

    [DataField]
    public float End = 9999f;

    [DataField]
    public float Interval = 2f;

    [DataField]
    public int Amount = 1;
}

[DataDefinition]
public sealed partial class ADTArenaHordeSwarm
{
    [DataField(required: true)]
    public EntProtoId Enemy;

    [DataField]
    public float Time;

    [DataField]
    public int Amount = 12;

    [DataField]
    public bool Ring;

    [DataField]
    public LocId? Banner;
}

public sealed class ADTArenaHordeBomb
{
    public Vector2 Position;
    public TimeSpan At;
    public float Damage;
    public float Radius;
    public float Knockback;
    public ADTArenaTeam Team;
    public EntProtoId? Effect;
    public SoundSpecifier? Sound;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ADTArenaHordeSurvivorComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Level = 1;

    [DataField, AutoNetworkedField]
    public int Xp;

    [DataField, AutoNetworkedField]
    public int XpNext = 5;

    [DataField, AutoNetworkedField]
    public Dictionary<ProtoId<ADTArenaHordeUpgradePrototype>, int> Upgrades = new();

    [DataField, AutoNetworkedField]
    public List<ProtoId<ADTArenaHordeUpgradePrototype>> Choices = new();

    [DataField, AutoNetworkedField]
    public int ChoiceVersion;

    [DataField, AutoNetworkedField]
    public int PendingLevels;

    [DataField, AutoNetworkedField]
    public float SpeedModifier = 1f;

    [DataField, AutoNetworkedField]
    public int OrbitCount;

    [DataField, AutoNetworkedField]
    public float OrbitRadius;

    [DataField, AutoNetworkedField]
    public float OrbitSpeed;

    [DataField, AutoNetworkedField]
    public float AuraRadius;

    [DataField, AutoNetworkedField]
    public bool Downed;

    [DataField, AutoNetworkedField]
    public float ReviveProgress;

    [DataField, AutoNetworkedField]
    public float ReviveTime = 3f;

    [DataField]
    public ProtoId<SoundCollectionPrototype> Music = "ADTArenaHordeMusic";

    [DataField]
    public float MusicVolume = -6f;

    [DataField]
    public EntProtoId OrbitVisual = "ADTArenaHordeOrbitVisual";

    [DataField]
    public EntProtoId AuraVisual = "ADTArenaHordeAuraVisual";

    [ViewVariables]
    public EntityUid? Console;

    [ViewVariables]
    public float XpCarry;

    [ViewVariables]
    public float Might = 1f;

    [ViewVariables]
    public float Haste = 1f;

    [ViewVariables]
    public float Area = 1f;

    [ViewVariables]
    public float Magnet = 1.6f;

    [ViewVariables]
    public float Armor;

    [ViewVariables]
    public float Regen;

    [ViewVariables]
    public int Amount;

    [ViewVariables]
    public float Growth = 1f;

    [ViewVariables]
    public float Duration = 1f;

    [ViewVariables]
    public float Velocity = 1f;

    [ViewVariables]
    public float Luck;

    [ViewVariables]
    public int Revivals;

    [ViewVariables]
    public int RevivalsUsed;

    [ViewVariables]
    public Vector2 Facing = new(0f, -1f);

    [ViewVariables]
    public Dictionary<ProtoId<ADTArenaHordeUpgradePrototype>, TimeSpan> NextFire = new();

    [ViewVariables]
    public Dictionary<EntityUid, TimeSpan> OrbitHits = new();

    [ViewVariables]
    public TimeSpan NextContact;

    [ViewVariables]
    public TimeSpan NextRegen;

    [ViewVariables]
    public TimeSpan NextGemSound;
}

[RegisterComponent]
public sealed partial class ADTArenaHordeEnemyComponent : Component
{
    [DataField]
    public float Health = 10f;

    [DataField]
    public float Speed = 2f;

    [DataField]
    public float Damage = 5f;

    [DataField]
    public int Xp = 1;

    [DataField]
    public float Radius = 0.3f;

    [DataField]
    public float KnockbackResistance;

    [DataField]
    public bool Boss;

    [DataField]
    public LocId? Banner;

    [ViewVariables]
    public EntityUid? Console;

    [ViewVariables]
    public float MaxHealth;

    [ViewVariables]
    public bool Dead;

    [ViewVariables]
    public TimeSpan StunUntil;

    [ViewVariables]
    public TimeSpan KnockbackReadyAt;

    [ViewVariables]
    public TimeSpan FlashUntil;

    [ViewVariables]
    public bool Flashing;

    [ViewVariables]
    public Angle Facing;
}

[RegisterComponent]
public sealed partial class ADTArenaHordePickupComponent : Component
{
    [DataField]
    public ADTArenaHordePickup Kind;

    [DataField]
    public int Xp = 1;

    [ViewVariables]
    public EntityUid? Console;

    [ViewVariables]
    public EntityUid? Target;
}

[RegisterComponent]
public sealed partial class ADTArenaHordeProjectileComponent : Component
{
    [DataField]
    public float Radius = 0.3f;

    [ViewVariables]
    public EntityUid? Console;

    [ViewVariables]
    public ADTArenaTeam Team;

    [ViewVariables]
    public float Damage;

    [ViewVariables]
    public int Pierce = 1;

    [ViewVariables]
    public float Knockback;

    [ViewVariables]
    public TimeSpan ExpireAt;

    [ViewVariables]
    public HashSet<EntityUid> Hit = new();

    [ViewVariables]
    public EntityUid? Owner;

    [ViewVariables]
    public TimeSpan? ReturnAt;

    [ViewVariables]
    public float Speed;
}

[RegisterComponent]
public sealed partial class ADTArenaHordeTurretComponent : Component
{
    [ViewVariables]
    public EntityUid? Console;

    [ViewVariables]
    public ADTArenaTeam Team;

    [ViewVariables]
    public EntProtoId? Projectile;

    [ViewVariables]
    public SoundSpecifier? Sound;

    [ViewVariables]
    public float Damage;

    [ViewVariables]
    public float Range;

    [ViewVariables]
    public float Speed;

    [ViewVariables]
    public float Lifetime;

    [ViewVariables]
    public float Knockback;

    [ViewVariables]
    public int Pierce = 1;

    [ViewVariables]
    public TimeSpan Interval;

    [ViewVariables]
    public TimeSpan NextFire;

    [ViewVariables]
    public TimeSpan ExpireAt;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ADTArenaHordeScaleComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Scale = 1f;
}

public enum ADTArenaHordeWeapon : byte
{
    Bolt,
    Shards,
    Orbit,
    Aura,
    Bomb,
    Lightning,
    Flame,
    Turret,
    Boomerang,
}

public enum ADTArenaHordePassive : byte
{
    Might,
    Haste,
    Area,
    Speed,
    Magnet,
    Armor,
    Regen,
    Amount,
    Growth,
    Duration,
    Velocity,
    Luck,
    Revival,
}

public enum ADTArenaHordePickup : byte
{
    Xp,
    Heal,
    Magnet,
}

[Serializable, NetSerializable]
public enum ADTArenaHordeVisuals : byte
{
    Hit,
}

[Serializable, NetSerializable]
public sealed class ADTArenaHordePickEvent : EntityEventArgs
{
    public int Version;

    public int Choice;

    public ADTArenaHordePickEvent(int version, int choice)
    {
        Version = version;
        Choice = choice;
    }
}
