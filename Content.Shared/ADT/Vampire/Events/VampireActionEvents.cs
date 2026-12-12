// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.ADT.Vampire.Prototypes;
using Content.Shared.Actions;
using Content.Shared.ADT.Damage;
using Content.Shared.Alert;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Cloning;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Content.Shared.Polymorph;
using Content.Shared.Projectiles;
using Content.Shared.Roles;
using Content.Shared.Tag;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire;

public sealed partial class VampireDrinkingBloodActionEvent : EntityTargetActionEvent;

public sealed partial class VampireSelectClassActionEvent : InstantActionEvent;

public sealed partial class VampireRejuvenateActionEvent : InstantActionEvent
{
    [DataField]
    public bool Advanced = false;

    [DataField]
    public bool NoHeal = false;

    [DataField]
    public int Repeats = 5;

    [DataField]
    public DamageSpecifier Heal = default!;

    [DataField]
    public GroupHealSpecifier HealGroups = default!;

    [DataField]
    public TimeSpan TimeInterval = TimeSpan.FromSeconds(3.5);

    [DataField]
    public int HealRequiredVitae = 200;

    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public EntProtoId? HealEffect;
}

public sealed partial class VampireGlareActionEvent : EntityTargetActionEvent
{
    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public EntProtoId? CasterEffect;

    [DataField]
    public float AreaRange = 4f;

    [DataField]
    public EntProtoId MutedStatusEffect = "StatusEffectMuted";
}

public sealed partial class VampireSacramentInitiationActionEvent : EntityTargetActionEvent;

public sealed partial class VampireClawsActionEvent : InstantActionEvent
{
    [DataField]
    public ProtoId<StartingGearPrototype> ProtoId = "VampireClawsGear";
}

public sealed partial class VampireBloodTentacleAction : WorldTargetActionEvent
{
    [DataField]
    public EntProtoId EntityId = "EffectBloodTentacleSpawn";

    [DataField]
    public List<Direction> OffsetDirections = new()
    {
        Direction.North,
        Direction.South,
        Direction.East,
        Direction.West,
        Direction.NorthEast,
        Direction.NorthWest,
        Direction.SouthEast,
        Direction.SouthWest,
    };

    [DataField]
    public int ExtraSpawns = 8;
}

public sealed partial class VampireBloodBarrierActionEvent : WorldTargetActionEvent
{
    [DataField]
    public EntProtoId EntityId = "BloodBarrier";
}

public sealed partial class VampireSanguinePoolActionEvent : InstantActionEvent
{
    [DataField]
    public ProtoId<PolymorphPrototype> PolymorphProto = "VampireBlood";
}

public sealed partial class VampirePredatorSensesActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId EntityId = "PuddleBlood";

    [DataField]
    public SoundSpecifier Sound;
}

public sealed partial class VampireBloodEruptionActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public VampireImpact? Impact;

    [DataField]
    public DamageSpecifier Damage = default!;

    [DataField]
    public List<ProtoId<ReagentPrototype>> Reagents = new()
    {
        "Blood",
        "CopperBlood",
        "InsectBlood",
        "SulfurBlood",
        "AmmoniaBlood",
        "ResomiBlood",
    };
}

public sealed partial class VampireBloodBringersRiteActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public ProtoId<AlertPrototype> Alert = "AlertBloodRite";

    [DataField]
    public DamageSpecifier Heal = default!;

    [DataField]
    public GroupHealSpecifier HealGroups = default!;

    [DataField]
    public float StaminaMod = -15f;

    [DataField]
    public SoundSpecifier Sound;

    [DataField]
    public TimeSpan TimeInterval = TimeSpan.FromSeconds(1);
}

public sealed partial class VampireCloakOfDarknessActionEvent : InstantActionEvent
{
    [DataField]
    public float SpeedMod = 1.3f;

    [DataField]
    public EntProtoId? EnableEffect;

    [DataField]
    public EntProtoId? DisableEffect;

    [DataField]
    public SoundSpecifier? EnableSound;

    [DataField]
    public SoundSpecifier? DisableSound;

    [DataField]
    public float LightCheckRange = 4f;

    [DataField]
    public DamageModifierSet Vulnerability = new()
    {
        Coefficients = new()
        {
            { "Heat", 1.3f },
            { "Shock", 1.3f },
        },
    };
}

public sealed partial class VampireShadowSnareActionEvent : WorldTargetActionEvent
{
    [DataField]
    public EntProtoId EntityId = "ShadowTrap";

    [DataField]
    public EntProtoId? PlaceEffect;
}

public sealed partial class VampireSoulAnchorActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId? DepartureEffect;

    [DataField]
    public EntProtoId? ArrivalEffect;

    [DataField]
    public EntProtoId Beacon = "BeaconSoul";

    [DataField]
    public TimeSpan PlaceTime = TimeSpan.FromSeconds(15);

    [DataField]
    public TimeSpan PlaceCooldown = TimeSpan.FromSeconds(5);

    [DataField]
    public EntProtoId? ChannelEffect;

    [DataField]
    public SoundSpecifier? PlaceSound;
}

public sealed partial class VampireDarkPassageActionEvent : WorldTargetActionEvent
{
    [DataField]
    public VampireImpact? Impact;

    [DataField]
    public EntProtoId MistEffect = "VampireMistEffect";

    [DataField]
    public EntProtoId MistReappearEffect = "VampireMistReappearEffect";
}

public sealed partial class VampireExtinguishActionEvent : InstantActionEvent
{
    [DataField]
    public DamageSpecifier Damage = default!;

    [DataField]
    public float Range = 15f;

    [DataField]
    public float WaveSpeed = 12f;

    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public EntProtoId? SnuffEffect;

    [DataField]
    public SoundSpecifier? SnuffSound;
}

public sealed partial class VampireShadowBoxingActionEvent : EntityTargetActionEvent
{
    [DataField]
    public ProtoId<CloningSettingsPrototype> CloneSettings = "VampireShadowClone";

    [DataField("components")]
    public ComponentRegistry CloneComponents = new();

    [DataField]
    public int Clones = 3;

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(8);

    [DataField]
    public float MaxRange = 10f;

    [DataField]
    public float SplitDistance = 1.5f;

    [DataField]
    public float SplitSpeed = 8f;

    [DataField]
    public EntProtoId? SpawnEffect;

    [DataField]
    public EntProtoId? VanishEffect;
}

public sealed partial class VampireEternalDarknessActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public ProtoId<AlertPrototype> Alert = "AlertEternalDarkness";

    [DataField]
    public DamageSpecifier Damage = default!;

    [DataField]
    public TimeSpan TimeInterval = TimeSpan.FromSeconds(1);

    [DataField]
    public float TargetTemperature = 233.15f;

    [DataField]
    public float CoolingRate = 20000f;
}

public sealed partial class VampireBloodSwellActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public TimeSpan Time = TimeSpan.FromSeconds(30);

    [DataField]
    public bool Advanced = false;

    [DataField]
    public ProtoId<DamageTypePrototype> BonusDamageType = "Blunt";

    [DataField]
    public float AttackRate = 2;

    [DataField]
    public float BonusDamageAmount = 20f;

    [DataField]
    public ProtoId<DamageModifierSetPrototype> AdvancedModifierSet = "VampireBloodSwell";
}

public sealed partial class VampireBloodRushActionEvent : InstantActionEvent
{
    [DataField]
    public TimeSpan Time = TimeSpan.FromSeconds(10);
}

public sealed partial class VampireSeismicStompActionEvent : InstantActionEvent
{
    [DataField]
    public VampireImpact? Impact;

    [DataField]
    public SoundSpecifier Sound;
}

public sealed partial class VampireOverwhelmingForceActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId? Effect;
}

public sealed partial class VampireDemonicGraspActionEvent : EntityTargetActionEvent;

public sealed partial class VampireChargeActionEvent : WorldTargetActionEvent
{
    [DataField]
    public VampireImpact? Impact;

    [DataField("components")]
    public ComponentRegistry EnsurableComponents;

    [DataField]
    public SoundSpecifier Sound;

    [DataField]
    public float Distance = 8f;

    [DataField]
    public float Speed = 22f;
}

public sealed partial class VampireEnthrallActionEvent : EntityTargetActionEvent
{
    [DataField]
    public EntProtoId? Effect;
}


public sealed partial class VampirePacifyActionEvent : EntityTargetActionEvent
{
    [DataField]
    public TimeSpan Time = TimeSpan.FromSeconds(20);

    [DataField]
    public EntProtoId PacifiedStatusEffect = "StatusEffectVampirePacified";
}

public sealed partial class VampireSubspaceSwapActionEvent : EntityTargetActionEvent
{
    [DataField]
    public EntProtoId? DepartureEffect;

    [DataField]
    public EntProtoId? ArrivalEffect;

    [DataField]
    public EntProtoId SlowdownStatusEffect = "BasicSlowdownStatusEffect";

    [DataField]
    public string Hallucination = "Vampire";
}

public sealed partial class VampireDeployDecoyActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId? Effect;

    [DataField("components")]
    public ComponentRegistry EnsurableComponents;

    [DataField]
    public ProtoId<CloningSettingsPrototype> Settings = "BaseClone";

    [DataField]
    public TimeSpan Time = TimeSpan.FromSeconds(6);
}

public sealed partial class VampireRallyThrallsActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public List<EntProtoId> RemovedStatusEffects = new()
    {
        "StatusEffectForcedSleeping",
    };
}

public sealed partial class VampireBloodBondActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public TimeSpan TimeInterval = TimeSpan.FromSeconds(1);
}

public sealed partial class VampireMassHysteriaActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public string Hallucination = "VampireUlt";
}

public sealed partial class VampireThrallHealActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public int Repeats = 3;

    [DataField]
    public DamageSpecifier Heal = default!;

    [DataField]
    public GroupHealSpecifier HealGroups = default!;

    [DataField]
    public TimeSpan TimeInterval = TimeSpan.FromSeconds(4);
}

public sealed partial class VampirePacifyNearbyActionEvent : InstantActionEvent
{
    [DataField]
    public TimeSpan Time = TimeSpan.FromSeconds(8);

    [DataField]
    public EntProtoId PacifiedStatusEffect = "StatusEffectVampirePacified";
}

public sealed partial class VampireCheckTrophiesActionEvent : InstantActionEvent { }

public sealed partial class VampireDevourActionEvent : EntityTargetActionEvent;

public sealed partial class VampireInfectedTrophyActionEvent : WorldTargetActionEvent, IBestiaScaledAction
{
    [DataField]
    public EntProtoId<ProjectileComponent> ProjectileId = "ProjectileInfectedTrophy";

    [DataField]
    public BestiaTrophyScaling DamageMultiplier = new(BestiaOrganType.Heart, 1f, 0.5f, float.MaxValue, "vampire-bestia-bonus-infected-trophy-heart");

    [DataField]
    public BestiaTrophyScaling InfectChance = new(BestiaOrganType.Liver, 0f, 0.03f, 0.4f, "vampire-bestia-bonus-infected-trophy-liver");

    [DataField]
    public BestiaTrophyScaling Lifetime = new(BestiaOrganType.Eyes, 0f, 0.035f, 0.525f, "vampire-bestia-bonus-infected-trophy-eyes");

    [DataField]
    public BestiaTrophyScaling ExtraRadius = new(BestiaOrganType.Stomach, 0f, 1f, 5f, "vampire-bestia-bonus-infected-trophy-stomach");

    public IEnumerable<BestiaTrophyScaling> Scalings => new[]
    {
        DamageMultiplier,
        InfectChance,
        Lifetime,
        ExtraRadius,
    };
}

public sealed partial class VampireLungeActionEvent : WorldTargetActionEvent, IBestiaScaledAction
{
    [DataField]
    public VampireImpact? Impact;

    [DataField]
    public SoundSpecifier? LaunchSound;

    [DataField]
    public EntProtoId? VictimEffect;

    [DataField("components")]
    public ComponentRegistry LaunchComponents = new();

    [DataField]
    public BestiaTrophyScaling Radius = new(BestiaOrganType.Stomach, 0.5f, 0.5f, 1.5f, "vampire-bestia-bonus-lunge-stomach");

    [DataField]
    public BestiaTrophyScaling Stun = new(BestiaOrganType.Heart, 0.5f, 0.5f, float.MaxValue, "vampire-bestia-bonus-lunge-heart");

    [DataField]
    public BestiaTrophyScaling BloodSteal = new(BestiaOrganType.Kidneys, 5f, 5f, 50f, "vampire-bestia-bonus-lunge-kidneys");

    [DataField]
    public BestiaTrophyScaling Range = new(BestiaOrganType.Lungs, 5f, 1f, 11f, "vampire-bestia-bonus-lunge-lungs");

    public IEnumerable<BestiaTrophyScaling> Scalings => new[]
    {
        Radius,
        Stun,
        BloodSteal,
        Range,
    };
}

public sealed partial class VampireMarkPreyActionEvent : EntityTargetActionEvent, IBestiaScaledAction
{
    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public ProtoId<DamageTypePrototype> DamageType = "Heat";

    [DataField]
    public EntProtoId SlowdownStatusEffect = "BasicSlowdownStatusEffect";

    [DataField]
    public BestiaTrophyScaling BurnChance = new(BestiaOrganType.Heart, 0f, 0.1f, 0.6f, "vampire-bestia-bonus-mark-prey-chance");

    [DataField]
    public BestiaTrophyScaling BurnDamage = new(BestiaOrganType.Heart, 0f, 1f, 6f, "vampire-bestia-bonus-mark-prey-heart");

    [DataField]
    public BestiaTrophyScaling Range = new(BestiaOrganType.Eyes, 3f, 0.5f, 8f, "vampire-bestia-bonus-mark-prey-eyes");

    [DataField]
    public BestiaTrophyScaling Duration = new(BestiaOrganType.Kidneys, 5f, 1f, 15f, "vampire-bestia-bonus-mark-prey-kidneys");

    public IEnumerable<BestiaTrophyScaling> Scalings => new[]
    {
        BurnChance,
        BurnDamage,
        Range,
        Duration,
    };
}

public sealed partial class VampireMetamorphosisBatsActionEvent : InstantActionEvent, IBestiaScaledAction
{
    [DataField]
    public ProtoId<PolymorphPrototype> PolymorphProto = "VampireBats";

    [DataField]
    public ProtoId<DamageTypePrototype> BonusDamageType = "Piercing";

    [DataField]
    public EntProtoId MistEffect = "VampireMistEffect";

    [DataField]
    public EntProtoId MistReappearEffect = "VampireMistReappearEffect";

    [DataField]
    public BestiaTrophyScaling Health = new(BestiaOrganType.Heart, 130f, 20f, 250f, "vampire-bestia-bonus-metamorphosis-bats-health");

    [DataField]
    public BestiaTrophyScaling BonusDamage = new(BestiaOrganType.Heart, 0f, 0.75f, 8f, "vampire-bestia-bonus-metamorphosis-bats-heart");

    [DataField]
    public BestiaTrophyScaling SpeedMultiplier = new(BestiaOrganType.Lungs, 1f, 0.05f, 1.3f, "vampire-bestia-bonus-metamorphosis-bats-lungs");

    [DataField]
    public BestiaTrophyScaling HealMultiplier = new(BestiaOrganType.Kidneys, 1f, 1f, 10f, "vampire-bestia-bonus-metamorphosis-bats-kidneys");

    [DataField]
    public BestiaTrophyScaling BloodSteal = new(BestiaOrganType.Liver, 0f, 0.5f, 3f, "vampire-bestia-bonus-metamorphosis-bats-liver");

    public IEnumerable<BestiaTrophyScaling> Scalings => new[]
    {
        Health,
        BonusDamage,
        SpeedMultiplier,
        HealMultiplier,
        BloodSteal,
    };
}

public sealed partial class VampireAnabiosisActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId CoffinProto = "CrateCoffinVampire";

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(30);
}

public sealed partial class VampireSummonBatsActionEvent : InstantActionEvent, IBestiaScaledAction
{
    [DataField]
    public int TrophiesPerBat = 20;

    [DataField]
    public int MaxBats = 4;

    [DataField]
    public EntProtoId BatsProto = "MobBats";

    [DataField]
    public ProtoId<DamageTypePrototype> BonusDamageType = "Piercing";

    [DataField]
    public SoundSpecifier Sound;

    [DataField]
    public BestiaTrophyScaling Health = new(BestiaOrganType.Heart, 80f, 10f, 140f, "vampire-bestia-bonus-summon-bats-health");

    [DataField]
    public BestiaTrophyScaling BonusDamage = new(BestiaOrganType.Heart, 0f, 0.75f, 6f, "vampire-bestia-bonus-summon-bats-heart");

    [DataField]
    public BestiaTrophyScaling SpeedMultiplier = new(BestiaOrganType.Lungs, 1f, 0.1f, 1.6f, "vampire-bestia-bonus-summon-bats-lungs");

    [DataField]
    public BestiaTrophyScaling HealMultiplier = new(BestiaOrganType.Kidneys, 1f, 1f, 10f, "vampire-bestia-bonus-summon-bats-kidneys");

    [DataField]
    public BestiaTrophyScaling BloodSteal = new(BestiaOrganType.Liver, 0f, 0.5f, 10f, "vampire-bestia-bonus-summon-bats-liver");

    public IEnumerable<BestiaTrophyScaling> Scalings => new[]
    {
        Health,
        BonusDamage,
        SpeedMultiplier,
        HealMultiplier,
        BloodSteal,
    };
}

public sealed partial class VampireMetamorphosisHoundActionEvent : InstantActionEvent, IBestiaScaledAction
{
    [DataField]
    public ProtoId<PolymorphPrototype> PolymorphProto = "VampireHound";

    [DataField]
    public ProtoId<DamageTypePrototype> BonusDamageType = "Piercing";

    [DataField]
    public EntProtoId MistEffect = "VampireMistEffect";

    [DataField]
    public EntProtoId MistReappearEffect = "VampireMistReappearEffect";

    [DataField]
    public BestiaTrophyScaling Health = new(BestiaOrganType.Heart, 140f, 30f, 320f, "vampire-bestia-bonus-metamorphosis-hound-health");

    [DataField]
    public BestiaTrophyScaling BonusDamage = new(BestiaOrganType.Heart, 0f, 1f, 6f, "vampire-bestia-bonus-metamorphosis-hound-heart");

    [DataField]
    public BestiaTrophyScaling SpeedMultiplier = new(BestiaOrganType.Lungs, 1f, 0.05f, 1.3f, "vampire-bestia-bonus-metamorphosis-hound-lungs");

    [DataField]
    public BestiaTrophyScaling HealMultiplier = new(BestiaOrganType.Kidneys, 1f, 1f, 10f, "vampire-bestia-bonus-metamorphosis-hound-kidneys");

    [DataField]
    public BestiaTrophyScaling BloodSteal = new(BestiaOrganType.Liver, 0f, 0.5f, 10f, "vampire-bestia-bonus-metamorphosis-hound-liver");

    public IEnumerable<BestiaTrophyScaling> Scalings => new[]
    {
        Health,
        BonusDamage,
        SpeedMultiplier,
        HealMultiplier,
        BloodSteal,
    };
}

public sealed partial class VampireResonantShriekActionEvent : InstantActionEvent, IBestiaScaledAction
{
    [DataField]
    public ProtoId<TagPrototype> WindowTag = "Window";

    [DataField]
    public VampireImpact? Impact;

    [DataField]
    public DamageSpecifier Damage = default!;

    [DataField]
    public SoundSpecifier Sound;

    [DataField]
    public BestiaTrophyScaling Range = new(BestiaOrganType.Stomach, 2f, 0.33f, 5f, "vampire-bestia-bonus-shriek-range");

    [DataField]
    public BestiaTrophyScaling Stun = new(BestiaOrganType.Heart, 0.5f, 0.33f, 2f, "vampire-bestia-bonus-shriek-stun");

    public IEnumerable<BestiaTrophyScaling> Scalings => new[]
    {
        Range,
        Stun,
    };
}

public sealed partial class VampireLungeFinaleActionEvent : InstantActionEvent, IBestiaScaledAction
{
    [DataField]
    public VampireImpact? Impact;

    [DataField]
    public SoundSpecifier? LaunchSound;

    [DataField]
    public EntProtoId? VictimEffect;

    [DataField("components")]
    public ComponentRegistry LaunchComponents = new();

    [DataField]
    public int TrophiesPerJump = 10;

    [DataField]
    public int MaxJumps = 5;

    [DataField]
    public BestiaTrophyScaling Radius = new(BestiaOrganType.Stomach, 0.5f, 0.5f, 1.5f, "vampire-bestia-bonus-lunge-stomach");

    [DataField]
    public BestiaTrophyScaling Stun = new(BestiaOrganType.Heart, 0.5f, 0.5f, float.MaxValue, "vampire-bestia-bonus-lunge-heart");

    [DataField]
    public BestiaTrophyScaling BloodSteal = new(BestiaOrganType.Kidneys, 5f, 5f, 50f, "vampire-bestia-bonus-lunge-kidneys");

    [DataField]
    public BestiaTrophyScaling Range = new(BestiaOrganType.Lungs, 5f, 0.5f, 8f, "vampire-bestia-bonus-lunge-finale-lungs");

    public IEnumerable<BestiaTrophyScaling> Scalings => new[]
    {
        Radius,
        Stun,
        BloodSteal,
        Range,
    };
}


public sealed partial class VampireBlinkActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId? DepartureEffect;

    [DataField]
    public EntProtoId? ArrivalEffect;

    [DataField]
    public VampireImpact? Impact;

    [DataField]
    public float InnerRadius = 2f;

    [DataField]
    public float OuterRadius = 6f;

    [DataField]
    public int Attempts = 12;
}

public sealed partial class VampireHypnotiseActionEvent : EntityTargetActionEvent
{
    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(6);

    [DataField]
    public TimeSpan SleepTime = TimeSpan.FromSeconds(40);

    [DataField]
    public EntProtoId SleepStatusEffect = "StatusEffectForcedSleeping";
}

public sealed partial class VampireScreechActionEvent : InstantActionEvent
{
    [DataField]
    public VampireImpact? Impact;

    [DataField]
    public float Range = 4f;

    [DataField]
    public ProtoId<TagPrototype> WindowTag = "Window";

    [DataField]
    public DamageSpecifier WindowDamage = new()
    {
        DamageDict =
        {
            { "Blunt", 90 },
        },
    };

    [DataField]
    public EntProtoId StutterStatusEffect = "StatusEffectStutter";

    [DataField]
    public float StaminaDamage = 60f;

    [DataField]
    public TimeSpan KnockdownTime = TimeSpan.FromSeconds(4);

    [DataField]
    public TimeSpan JitterTime = TimeSpan.FromSeconds(60);

    [DataField]
    public TimeSpan StutterTime = TimeSpan.FromSeconds(40);

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/ADT/Vampire/Effects/Vampire/creepyshriek.ogg");
}
