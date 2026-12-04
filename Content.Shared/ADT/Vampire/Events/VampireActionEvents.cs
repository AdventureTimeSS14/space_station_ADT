// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.Actions;
using Content.Shared.ADT.Damage;
using Content.Shared.ADT.Virology.Prototypes;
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
}

public sealed partial class VampireGlareActionEvent : EntityTargetActionEvent
{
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
}

public sealed partial class VampireSoulAnchorActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId Beacon = "BeaconSoul";
}

public sealed partial class VampireDarkPassageActionEvent : WorldTargetActionEvent
{
    [DataField]
    public EntProtoId MistEffect = "VampireMistEffect";

    [DataField]
    public EntProtoId MistReappearEffect = "VampireMistReappearEffect";
}

public sealed partial class VampireExtinguishActionEvent : InstantActionEvent
{
    [DataField]
    public DamageSpecifier Damage = default!;
}

public sealed partial class VampireShadowBoxingActionEvent : EntityTargetActionEvent
{
    [DataField]
    public EntProtoId EntityId = "MobFollowerShadow";

    [DataField]
    public int Repeats = 10;

    [DataField]
    public TimeSpan TimeInterval = TimeSpan.FromSeconds(1);
}

public sealed partial class VampireEternalDarknessActionEvent : InstantActionEvent
{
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
    public SoundSpecifier Sound;
}

public sealed partial class VampireOverwhelmingForceActionEvent : InstantActionEvent;

public sealed partial class VampireDemonicGraspActionEvent : EntityTargetActionEvent;

public sealed partial class VampireChargeActionEvent : WorldTargetActionEvent
{
    [DataField("components")]
    public ComponentRegistry EnsurableComponents;

    [DataField]
    public SoundSpecifier Sound;
}

public sealed partial class VampireEnthrallActionEvent : EntityTargetActionEvent;

public sealed partial class VampireCommuneActionEvent : InstantActionEvent { }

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
    public EntProtoId SlowdownStatusEffect = "BasicSlowdownStatusEffect";

    [DataField]
    public string Hallucination = "Vampire";
}

public sealed partial class VampireDeployDecoyActionEvent : InstantActionEvent
{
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
    public List<EntProtoId> RemovedStatusEffects = new()
    {
        "StatusEffectForcedSleeping",
    };
}

public sealed partial class VampireBloodBondActionEvent : InstantActionEvent
{
    [DataField]
    public TimeSpan TimeInterval = TimeSpan.FromSeconds(1);
}

public sealed partial class VampireMassHysteriaActionEvent : InstantActionEvent
{
    [DataField]
    public string Hallucination = "VampireUlt";
}

public sealed partial class VampireThrallHealActionEvent : InstantActionEvent
{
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

public sealed partial class VampireInfectedTrophyActionEvent : EntityTargetActionEvent
{
    [DataField]
    public EntProtoId<ProjectileComponent> ProjectileId = "ProjectileInfectedTrophy";
}

public sealed partial class VampireLungeActionEvent : WorldTargetActionEvent;

public sealed partial class VampireMarkPreyActionEvent : EntityTargetActionEvent
{
    [DataField]
    public ProtoId<DamageTypePrototype> DamageType = "Heat";

    [DataField]
    public EntProtoId SlowdownStatusEffect = "BasicSlowdownStatusEffect";
}

public sealed partial class VampireMetamorphosisBatsActionEvent : InstantActionEvent
{
    [DataField]
    public ProtoId<PolymorphPrototype> PolymorphProto = "VampireBats";

    [DataField]
    public ProtoId<DamageTypePrototype> BonusDamageType = "Piercing";

    [DataField]
    public EntProtoId MistEffect = "VampireMistEffect";

    [DataField]
    public EntProtoId MistReappearEffect = "VampireMistReappearEffect";
}

public sealed partial class VampireAnabiosisActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId CoffinProto = "CrateCoffinVampire";

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(30);
}

public sealed partial class VampireSummonBatsActionEvent : InstantActionEvent
{
    [DataField]
    public EntProtoId BatsProto = "MobBats";

    [DataField]
    public ProtoId<DamageTypePrototype> BonusDamageType = "Piercing";

    [DataField]
    public SoundSpecifier Sound;
}

public sealed partial class VampireMetamorphosisHoundActionEvent : InstantActionEvent
{
    [DataField]
    public ProtoId<PolymorphPrototype> PolymorphProto = "VampireHound";

    [DataField]
    public ProtoId<DamageTypePrototype> BonusDamageType = "Piercing";

    [DataField]
    public EntProtoId MistEffect = "VampireMistEffect";

    [DataField]
    public EntProtoId MistReappearEffect = "VampireMistReappearEffect";
}

public sealed partial class VampireResonantShriekActionEvent : InstantActionEvent
{
    [DataField]
    public DamageSpecifier Damage = default!;

    [DataField]
    public SoundSpecifier Sound;
}

public sealed partial class VampireLungeFinaleActionEvent : InstantActionEvent;

public sealed partial class VampireThrallCommuneActionEvent : InstantActionEvent { }

public sealed partial class VampireGoonDiseaseActionEvent : EntityTargetActionEvent
{
    [DataField]
    public ProtoId<ADTDiseasePrototype> Disease = "VampireGraveFever";
}

public sealed partial class VampireBlinkActionEvent : InstantActionEvent
{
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
    public TimeSpan Delay = TimeSpan.FromSeconds(6);

    [DataField]
    public TimeSpan SleepTime = TimeSpan.FromSeconds(40);

    [DataField]
    public EntProtoId SleepStatusEffect = "StatusEffectForcedSleeping";
}

public sealed partial class VampireScreechActionEvent : InstantActionEvent
{
    [DataField]
    public float Range = 4f;

    [DataField]
    public ProtoId<TagPrototype> WindowTag = "Window";

    [DataField]
    public DamageSpecifier WindowDamage = new()
    {
        DamageDict =
        {
            { "Structural", 60 },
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
