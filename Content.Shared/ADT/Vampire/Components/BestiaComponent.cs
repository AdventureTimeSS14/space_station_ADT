// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.ADT.Vampire.Prototypes;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire.Components;

[Access(typeof(SharedVampireSystem))]
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BestiaComponent : Component
{
    [DataField]
    public EntProtoId? DevourEffect;

    [DataField, AutoNetworkedField]
    public Dictionary<BestiaOrganType, int> Trophies = new();

    [ViewVariables]
    public Dictionary<EntityUid, int> ExtractedByMind = new();

    [DataField, AutoNetworkedField]
    public int MaxRegularTrophies = 10;

    [DataField, AutoNetworkedField]
    public int MaxCriticalTrophies = 2;

    [DataField, AutoNetworkedField]
    public int MaxTrophiesPerVictim = 1;

    [DataField]
    public Dictionary<int, int> CriticalThresholds = new()
    {
        { 400, 2 },
        { 800, 2 }
    };

    [DataField]
    public Dictionary<int, int> PerVictimThresholds = new()
    {
        { 400, 1 },
        { 800, 1 }
    };

    [DataField]
    public HashSet<int> UnlockedCriticalThresholds = new();

    [DataField]
    public HashSet<int> UnlockedPerVictimThresholds = new();

    [DataField, AutoNetworkedField]
    public EntityUid? DevourTarget;

    [DataField]
    public TimeSpan DevourTime = TimeSpan.FromSeconds(5);

    [DataField]
    public SoundSpecifier DevourSound = new SoundPathSpecifier("/Audio/Effects/demon_consume.ogg");

    [DataField]
    public ProtoId<EmotePrototype> DevourEmote = "Scream";

    [DataField]
    public DamageSpecifier DevourDamage = new()
    {
        DamageDict =
        {
            { "Slash", 15 },
            { "Piercing", 10 },
        },
    };

    [DataField]
    public List<BestiaDamageProtection> Protections = new()
    {
        new BestiaDamageProtection
        {
            Percent = new(BestiaOrganType.Heart, 0f, 5f, float.MaxValue, "vampire-bestia-passive-physical-protection"),
            Types = new() { "Blunt", "Slash", "Piercing", "Heat", "Shock" },
        },
        new BestiaDamageProtection
        {
            Percent = new(BestiaOrganType.Lungs, 0f, 5f, float.MaxValue, "vampire-bestia-passive-oxy-protection"),
            Types = new() { "Asphyxiation" },
        },
        new BestiaDamageProtection
        {
            Percent = new(BestiaOrganType.Liver, 0f, 3f, float.MaxValue, "vampire-bestia-passive-toxin-protection"),
            Types = new() { "Poison" },
        },
        new BestiaDamageProtection
        {
            Percent = new(BestiaOrganType.Kidneys, 0f, 3f, float.MaxValue, "vampire-bestia-passive-cellular-protection"),
            Types = new() { "Cellular" },
        },
    };

    [DataField]
    public BestiaTrophyScaling StaminaProtection = new(BestiaOrganType.Lungs, 0f, 5f, float.MaxValue, "vampire-bestia-passive-stamina");

    [DataField]
    public BestiaTrophyScaling BloodCostReduction = new(BestiaOrganType.Liver, 0f, 2f, 50f, "vampire-bestia-passive-blood-cost-reduction");

    [DataField]
    public BestiaTrophyScaling BiteDelayReduction = new(BestiaOrganType.Kidneys, 0f, 0.1f, float.MaxValue, "vampire-bestia-passive-suck-rate");

    [DataField]
    public BestiaTrophyScaling BiteBloodBonus = new(BestiaOrganType.Stomach, 0f, 0.5f, float.MaxValue, "vampire-bestia-passive-blood-gain");

    [DataField]
    public BestiaTrophyScaling HealingBonus = new(BestiaOrganType.Stomach, 0f, 3f, float.MaxValue, "vampire-bestia-passive-healing-efficiency");

    [DataField]
    public List<BestiaTrophyUnlock> Unlocks = new();

    [DataField]
    public List<EntProtoId> TrophyActions = new()
    {
        "ActionVampireInfectedTrophy",
        "ActionVampireLunge",
        "ActionVampireMarkPrey",
        "ActionVampireMetamorphosisBats",
        "ActionVampireSummonBats",
        "ActionVampireMetamorphosisHound"
    };

    [DataField]
    public Dictionary<string, BestiaOrganType> OrganCategories = new()
    {
        { "Heart", BestiaOrganType.Heart },
        { "Lungs", BestiaOrganType.Lungs },
        { "Liver", BestiaOrganType.Liver },
        { "Kidneys", BestiaOrganType.Kidneys },
        { "Eyes", BestiaOrganType.Eyes },
        { "Stomach", BestiaOrganType.Stomach },
        { "Ears", BestiaOrganType.Ears }
    };

    [DataField]
    public Dictionary<BestiaOrganType, EntProtoId> OrganIcons = new()
    {
        { BestiaOrganType.Heart, "OrganHumanHeart" },
        { BestiaOrganType.Lungs, "OrganHumanLungs" },
        { BestiaOrganType.Liver, "OrganHumanLiver" },
        { BestiaOrganType.Kidneys, "OrganHumanKidneys" },
        { BestiaOrganType.Eyes, "OrganHumanEyes" },
        { BestiaOrganType.Stomach, "OrganHumanStomach" },
        { BestiaOrganType.Ears, "OrganHumanEars" }
    };
}
