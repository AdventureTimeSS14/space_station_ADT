// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using System.Linq;
using System.Numerics;
using Content.Shared.ADT.Damage.Components;
using Content.Shared.ADT.Projectiles;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Cuffs;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Events;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Destructible;
using Content.Shared.DoAfter;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Flash.Components;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.SSDIndicator;
using Content.Shared.Storage.Components;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Spawners;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem
{
    [Dependency] private SharedCuffableSystem _cuffable = default!;
    [Dependency] private SharedGunSystem _gun = default!;
    [Dependency] private SleepingSystem _sleeping = default!;

    private void InitializeBestia()
    {
        SubscribeLocalEvent<BestiaComponent, DamageModifyEvent>(OnBestiaDamageModify);
        SubscribeLocalEvent<BestiaComponent, BeforeStaminaDamageEvent>(OnBestiaStaminaModify);

        SubscribeLocalEvent<VampireBloodAbsorptionComponent, MeleeHitEvent>(OnAbsorptionHit);
        SubscribeLocalEvent<VampireCoffinComponent, DestructionAttemptEvent>(OnCoffinDestruction);
        SubscribeLocalEvent<VampireCoffinComponent, EntityTerminatingEvent>(OnCoffinTerminating);

        SubscribeLocalEvent<VampireComponent, VampireCheckTrophiesActionEvent>(OnCheckTrophies);
        SubscribeLocalEvent<VampireComponent, VampireDevourActionEvent>(OnDevour);
        SubscribeLocalEvent<VampireComponent, VampireDevourDoAfterEvent>(OnDevourDoAfter);
        SubscribeLocalEvent<VampireComponent, VampireInfectedTrophyActionEvent>(OnInfectedTrophy);
        SubscribeLocalEvent<VampireComponent, VampireLungeActionEvent>(OnLunge);
        SubscribeLocalEvent<VampireComponent, VampireMarkPreyActionEvent>(OnMarkPrey);
        SubscribeLocalEvent<VampireComponent, VampireMetamorphosisBatsActionEvent>(OnMetamorphosisBats);
        SubscribeLocalEvent<VampireComponent, VampireAnabiosisActionEvent>(OnAnabiosis);
        SubscribeLocalEvent<VampireComponent, VampireSummonBatsActionEvent>(OnSummonBats);
        SubscribeLocalEvent<VampireComponent, VampireMetamorphosisHoundActionEvent>(OnMetamorphosisHound);

        SubscribeLocalEvent<VampirePolymorphComponent, VampireResonantShriekActionEvent>(OnResonantShriek);
        SubscribeLocalEvent<VampirePolymorphComponent, VampireLungeFinaleActionEvent>(OnLungeFinale);

        Subs.BuiEvents<VampireComponent>(VampireUiKey.Devour, subs =>
        {
            subs.Event<VampireDevourOrganSelectedMessage>(OnDevourOrganSelected);
        });
    }

    public int GetTrophyCount(EntityUid uid, BestiaOrganType type)
    {
        return TryComp<BestiaComponent>(uid, out var bestia) ? bestia.Trophies.GetValueOrDefault(type) : 0;
    }

    public int GetTotalTrophies(EntityUid uid) // todo fix that SHIT
    {
        return TryComp<BestiaComponent>(uid, out var bestia) ? bestia.Trophies.Values.Sum() : 0;
    }

    public static bool IsCriticalOrganType(BestiaOrganType type)
    {
        return type is BestiaOrganType.Heart or BestiaOrganType.Lungs;
    }

    public int GetMaxTrophies(BestiaComponent bestia, BestiaOrganType type)
    {
        return IsCriticalOrganType(type) ? bestia.MaxCriticalTrophies : bestia.MaxRegularTrophies;
    }

    private FixedPoint2 GetTrophyAdjustedCost(EntityUid uid, FixedPoint2 cost)
    {
        var reduction = Math.Min(GetTrophyCount(uid, BestiaOrganType.Liver) * 2, 50);
        return cost * (1f - reduction / 100f);
    }

    private static float CalculateValue(float baseValue, int count, float increment, float maxValue)
    {
        return Math.Min(maxValue, baseValue + count * increment);
    }

    private static int CalculateCountFromTrophies(int trophies, int baseCount, int step, int maxCount)
    {
        return Math.Clamp(baseCount + trophies / step, 1, maxCount);
    }

    private static float CalculateBonusMultiplier(int count, int max, float percentPerOrgan)
    {
        var bonus = Math.Clamp(count * percentPerOrgan, 0, max * percentPerOrgan);
        return 1f - bonus / 100f;
    }

    private void UpdateBestiaLimits(Entity<VampireComponent> vampire)
    {
        if (!TryComp<BestiaComponent>(vampire, out var bestia))
            return;

        var changed = false;
        foreach (var (threshold, amount) in bestia.CriticalThresholds)
        {
            if (vampire.Comp.Vitae < threshold || !bestia.UnlockedCriticalThresholds.Add(threshold))
                continue;

            bestia.MaxCriticalTrophies += amount;
            changed = true;
        }

        foreach (var (threshold, amount) in bestia.PerVictimThresholds)
        {
            if (vampire.Comp.Vitae < threshold || !bestia.UnlockedPerVictimThresholds.Add(threshold))
                continue;

            bestia.MaxTrophiesPerVictim += amount;
            changed = true;
        }

        if (changed)
            Dirty(vampire, bestia);
    }

    private void UpdateTrophyProtections(Entity<VampireComponent> vampire)
    {
        var eyes = GetTrophyCount(vampire, BestiaOrganType.Eyes);
        var ears = GetTrophyCount(vampire, BestiaOrganType.Ears);

        if (eyes >= 2 || ears >= 4)
            EnsureComp<FlashImmunityComponent>(vampire);

        if (eyes >= 4)
            EnsureComp<EyeProtectionComponent>(vampire);

        UpdateXrayVision(vampire);
    }

    private void OnBestiaDamageModify(Entity<BestiaComponent> ent, ref DamageModifyEvent args)
    {
        var modifiers = new Dictionary<ProtoId<DamageTypePrototype>, float>();

        foreach (var (organ, types) in ent.Comp.ProtectedDamageTypes)
        {
            var percent = ent.Comp.ProtectionPerTrophy.GetValueOrDefault(organ);
            var multiplier = CalculateBonusMultiplier(ent.Comp.Trophies.GetValueOrDefault(organ), GetMaxTrophies(ent.Comp, organ), percent);
            if (multiplier >= 1f)
                continue;

            foreach (var type in types)
                modifiers[type] = modifiers.TryGetValue(type, out var existing) ? existing * multiplier : multiplier;
        }

        if (modifiers.Count == 0)
            return;

        var modifierSet = new DamageModifierSet
        {
            Coefficients = modifiers,
        };
        args.Damage = DamageSpecifier.ApplyModifierSet(args.Damage, modifierSet);
    }

    private void OnBestiaStaminaModify(Entity<BestiaComponent> ent, ref BeforeStaminaDamageEvent args)
    {
        var lungs = ent.Comp.Trophies.GetValueOrDefault(BestiaOrganType.Lungs);
        args.Value *= CalculateBonusMultiplier(lungs, ent.Comp.MaxCriticalTrophies, 5f);
    }

    private void OnAbsorptionHit(Entity<VampireBloodAbsorptionComponent> ent, ref MeleeHitEvent args)
    {
        if (ent.Comp.BloodStealAmount <= 0 || args.HitEntities.Count == 0)
            return;

        if (!TryComp<VampireComponent>(ent.Comp.VampireOwner, out var vampire))
            return;

        foreach (var hit in args.HitEntities)
        {
            if (MobState.IsDead(hit) || HasComp<ThrallComponent>(hit) || !HasComp<BloodstreamComponent>(hit))
                continue;

            if (TryComp<SSDIndicatorComponent>(hit, out var ssd) && ssd.IsSSD)
                continue;

            if (IsNonPlayerHumanoid(hit))
                continue;

            AddBlood((ent.Comp.VampireOwner, vampire), ent.Comp.BloodStealAmount);
        }
    }

    private void OnCoffinDestruction(Entity<VampireCoffinComponent> ent, ref DestructionAttemptEvent args)
    {
        if (!HasComp<EntityStorageComponent>(ent))
            return;

        var coords = Transform(ent).Coordinates;
        Audio.PlayPvs(ent.Comp.DestroySound, coords);

        foreach (var mob in Lookup.GetEntitiesInRange<MobStateComponent>(coords, 5f))
        {
            if (MobState.IsDead(mob) || HasComp<VampireComponent>(mob))
                continue;

            Stun.TryUpdateParalyzeDuration(mob, TimeSpan.FromSeconds(2));
        }

        args.Cancel();
        QueueDel(ent);
    }

    private void OnCoffinTerminating(Entity<VampireCoffinComponent> ent, ref EntityTerminatingEvent args)
    {
        if (!TryComp<EntityStorageComponent>(ent, out var storage))
            return;

        foreach (var contained in storage.Contents.ContainedEntities.ToList())
        {
            Container.Remove(contained, storage.Contents);
            Status.TryRemoveStatusEffect(contained, ent.Comp.SleepStatusEffect);
            _sleeping.TryWaking(contained, true);
        }
    }

    private void OnCheckTrophies(Entity<VampireComponent> ent, ref VampireCheckTrophiesActionEvent args)
    {
        if (args.Handled || !TryComp<BestiaComponent>(ent, out var bestia))
            return;

        args.Handled = true;

        if (Net.IsClient)
            return;

        Ui.SetUiState(ent.Owner, VampireUiKey.Trophies, BuildTrophiesState((ent, ent.Comp, bestia)));
        Ui.TryToggleUi(ent.Owner, VampireUiKey.Trophies, args.Performer);
    }

    private void RefreshTrophiesUi(Entity<VampireComponent, BestiaComponent> ent)
    {
        if (Net.IsClient || !Ui.IsUiOpen(ent.Owner, VampireUiKey.Trophies))
            return;

        Ui.SetUiState(ent.Owner, VampireUiKey.Trophies, BuildTrophiesState(ent));
    }

    public TrophiesBoundUserInterfaceState BuildTrophiesState(Entity<VampireComponent, BestiaComponent> ent)
    {
        var bestia = ent.Comp2;
        var organs = new List<OrganDisplayInfo>();
        foreach (var type in Enum.GetValues<BestiaOrganType>())
        {
            if (type == BestiaOrganType.Unknown)
                continue;

            var count = bestia.Trophies.GetValueOrDefault(type);
            var max = GetMaxTrophies(bestia, type);
            organs.Add(new OrganDisplayInfo
            {
                Type = type,
                Icon = bestia.OrganIcons.GetValueOrDefault(type),
                Count = count,
                MaxCount = max,
                CountColor = GetOrganProgressColor(count, max).color,
            });
        }

        var abilities = new List<AbilityDisplayInfo>();
        foreach (var actionEntity in ent.Comp1.ActionEntities)
        {
            if (Prototype(actionEntity) is not { } actionProto || !bestia.TrophyActions.Contains(actionProto.ID))
                continue;

            abilities.Add(new AbilityDisplayInfo
            {
                ActionPrototype = actionProto.ID,
                Name = Name(actionEntity),
                Bonuses = GetBonusesForAbility(bestia, actionEntity)
            });
        }

        return new TrophiesBoundUserInterfaceState(organs, GetPassiveBonuses(bestia), abilities);
    }

    private static (Color color, bool isMaxed) GetOrganProgressColor(int current, int max)
    {
        if (current <= 0)
            return (Color.Orange, false);

        if (current >= max)
            return (Color.YellowGreen, true);

        return (Color.InterpolateBetween(Color.Orange, Color.YellowGreen, (float) current / max), false);
    }

    private void AddPassive(List<PassiveBonusInfo> list, string key, double value, int count, int max)
    {
        var (color, maxed) = GetOrganProgressColor(count, max);
        list.Add(new PassiveBonusInfo
        {
            Text = Loc.GetString(key, ("value", Math.Round(value, 2))),
            Color = color,
            IsMaxed = maxed,
        });
    }

    private void AddUnlockPassive(List<PassiveBonusInfo> list, string key, int count, int required, int max)
    {
        var unlocked = count >= required;
        var (color, maxed) = GetOrganProgressColor(count, max);
        list.Add(new PassiveBonusInfo
        {
            Text = Loc.GetString(key, ("unlocked", unlocked ? "yes" : "no"), ("required", required)),
            Color = unlocked ? color : Color.Orange,
            IsMaxed = maxed,
        });
    }

    private List<PassiveBonusInfo> GetPassiveBonuses(BestiaComponent bestia)
    {
        var heart = bestia.Trophies.GetValueOrDefault(BestiaOrganType.Heart);
        var lungs = bestia.Trophies.GetValueOrDefault(BestiaOrganType.Lungs);
        var liver = bestia.Trophies.GetValueOrDefault(BestiaOrganType.Liver);
        var kidneys = bestia.Trophies.GetValueOrDefault(BestiaOrganType.Kidneys);
        var eyes = bestia.Trophies.GetValueOrDefault(BestiaOrganType.Eyes);
        var stomach = bestia.Trophies.GetValueOrDefault(BestiaOrganType.Stomach);
        var ears = bestia.Trophies.GetValueOrDefault(BestiaOrganType.Ears);
        var critical = bestia.MaxCriticalTrophies;
        var regular = bestia.MaxRegularTrophies;

        var list = new List<PassiveBonusInfo>(); // TOFO REFACTOR THAT SHIT
        AddPassive(list, "vampire-bestia-passive-brute-protection", heart * 5, heart, critical);
        AddPassive(list, "vampire-bestia-passive-burn-protection", heart * 5, heart, critical);
        AddPassive(list, "vampire-bestia-passive-oxy-protection", lungs * 5, lungs, critical);
        AddPassive(list, "vampire-bestia-passive-stamina", lungs * 5, lungs, critical);
        AddPassive(list, "vampire-bestia-passive-toxin-protection", liver * 3, liver, regular);
        AddPassive(list, "vampire-bestia-passive-blood-cost-reduction", Math.Min(liver * 2, 50), liver, regular);
        AddPassive(list, "vampire-bestia-passive-suck-rate", kidneys * 0.1, kidneys, regular);
        AddPassive(list, "vampire-bestia-passive-cellular-protection", kidneys * 3, kidneys, regular);
        AddUnlockPassive(list, "vampire-bestia-passive-flash-protection", eyes, 2, regular);
        AddUnlockPassive(list, "vampire-bestia-passive-welding-protection", eyes, 4, regular);
        AddUnlockPassive(list, "vampire-bestia-passive-xray-vision", eyes, 8, regular);
        AddUnlockPassive(list, "vampire-bestia-passive-bang-protection", ears, 4, regular);
        AddPassive(list, "vampire-bestia-passive-blood-gain", stomach * 0.5, stomach, regular);
        AddPassive(list, "vampire-bestia-passive-healing-efficiency", stomach * 3, stomach, regular);
        return list;
    }

    private void AddBonus(List<OrganBonusDetail> list, string description, int count, int max)
    {
        list.Add(new OrganBonusDetail
        {
            Description = description,
            IsMaxed = count >= max,
        });
    }

    private List<OrganBonusDetail> GetBonusesForAbility(BestiaComponent bestia, EntityUid action)
    {
        var heart = bestia.Trophies.GetValueOrDefault(BestiaOrganType.Heart);
        var lungs = bestia.Trophies.GetValueOrDefault(BestiaOrganType.Lungs);
        var liver = bestia.Trophies.GetValueOrDefault(BestiaOrganType.Liver);
        var kidneys = bestia.Trophies.GetValueOrDefault(BestiaOrganType.Kidneys);
        var eyes = bestia.Trophies.GetValueOrDefault(BestiaOrganType.Eyes);
        var stomach = bestia.Trophies.GetValueOrDefault(BestiaOrganType.Stomach);
        var critical = bestia.MaxCriticalTrophies;
        var regular = bestia.MaxRegularTrophies;
        var list = new List<OrganBonusDetail>();

        switch (Actions.GetEvent(action))
        {
            case VampireInfectedTrophyActionEvent:
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-infected-trophy-heart", ("value", heart * 0.5f)), heart, critical);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-infected-trophy-liver", ("value", Math.Min(40, liver * 3))), liver, regular);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-infected-trophy-eyes", ("value", Math.Min(0.525f, eyes * 0.035f))), eyes, regular);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-infected-trophy-stomach", ("value", Math.Min(5, stomach))), stomach, regular);
                break;
            case VampireLungeActionEvent:
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-lunge-heart", ("value", heart * 0.5f)), heart, critical);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-lunge-lungs", ("value", Math.Min(11, 5 + lungs))), lungs, critical);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-lunge-kidneys", ("value", Math.Min(50, 5 + kidneys * 5))), kidneys, regular);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-lunge-stomach", ("value", Math.Min(1.5f, 0.5f + stomach * 0.5f))), stomach, regular);
                break;
            case VampireMarkPreyActionEvent:
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-mark-prey-heart", ("damage", Math.Min(6, heart)), ("chance", Math.Min(60, heart * 10))), heart, critical);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-mark-prey-eyes", ("value", Math.Min(8f, 3f + eyes * 0.5f))), eyes, regular);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-mark-prey-kidneys", ("value", Math.Min(15, 5 + kidneys))), kidneys, regular);
                break;
            case VampireMetamorphosisBatsActionEvent:
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-metamorphosis-bats-heart", ("health", Math.Min(250f, 130f + heart * 20f)), ("damage", Math.Min(8f, heart * 0.75f))), heart, critical);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-metamorphosis-bats-lungs", ("value", Math.Min(30, lungs * 5))), lungs, critical);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-metamorphosis-bats-liver", ("value", Math.Min(3f, liver * 0.5f))), liver, regular);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-metamorphosis-bats-kidneys", ("value", Math.Min(10, 1 + kidneys))), kidneys, regular);
                break;
            case VampireSummonBatsActionEvent:
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-summon-bats-heart", ("health", Math.Min(140f, 80f + heart * 10f)), ("damage", Math.Min(6f, heart * 0.75f))), heart, critical);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-summon-bats-lungs", ("value", Math.Min(60, lungs * 10))), lungs, critical);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-summon-bats-liver", ("value", Math.Min(10f, liver * 0.5f))), liver, regular);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-summon-bats-kidneys", ("value", kidneys)), kidneys, regular);
                break;
            case VampireMetamorphosisHoundActionEvent:
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-metamorphosis-hound-heart", ("health", Math.Min(320f, 140f + heart * 30f)), ("damage", Math.Min(6, heart))), heart, critical);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-metamorphosis-hound-lungs", ("value", Math.Min(30, lungs * 5))), lungs, critical);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-metamorphosis-hound-kidneys", ("value", kidneys)), kidneys, regular);
                AddBonus(list, Loc.GetString("vampire-bestia-bonus-metamorphosis-hound-liver", ("value", Math.Min(10f, liver * 0.5f))), liver, regular);
                break;
        }

        return list;
    }

    public HashSet<BestiaOrganType> GetDevourableOrgans(BestiaComponent bestia, EntityUid target)
    {
        var result = new HashSet<BestiaOrganType>();
        if (!TryComp<BodyComponent>(target, out var body) || body.Organs == null)
            return result;

        foreach (var organ in body.Organs.ContainedEntities)
        {
            if (TryComp<OrganComponent>(organ, out var organComp)
                && organComp.Category is { } category
                && bestia.OrganCategories.TryGetValue(category.Id, out var type))
                result.Add(type);
        }

        return result;
    }

    private bool CanDevour(Entity<VampireComponent> vampire, EntityUid target, out string? reason)
    {
        reason = null;

        if (target == vampire.Owner)
        {
            reason = Loc.GetString("vampire-bestia-dissect-self");
            return false;
        }

        if (!Interaction.InRangeUnobstructed(vampire.Owner, target))
        {
            reason = Loc.GetString("vampire-bestia-dissect-out-of-range");
            return false;
        }

        if (!MobState.IsIncapacitated(target))
        {
            reason = Loc.GetString("vampire-bestia-devour-conscious");
            return false;
        }

        if (TryComp<SSDIndicatorComponent>(target, out var ssd) && ssd.IsSSD && !MobState.IsDead(target))
        {
            reason = Loc.GetString("vampire-bestia-dissect-ssd");
            return false;
        }

        if (!HasComp<HumanoidProfileComponent>(target) || !HasComp<BodyComponent>(target) || HasComp<VampireComponent>(target))
        {
            reason = Loc.GetString("vampire-bestia-dissect-no-organs");
            return false;
        }

        if (!HasComp<BloodstreamComponent>(target))
        {
            reason = Loc.GetString("vampire-bestia-dissect-no-blood");
            return false;
        }

        if (TryComp<BestiaComponent>(vampire, out var bestia)
            && Mind.TryGetMind(target, out var mind, out _)
            && bestia.ExtractedByMind.GetValueOrDefault(mind) >= bestia.MaxTrophiesPerVictim)
        {
            reason = Loc.GetString("vampire-bestia-dissect-victim-limit-reached");
            return false;
        }

        return true;
    }

    private void OnDevour(Entity<VampireComponent> ent, ref VampireDevourActionEvent args)
    {
        if (args.Handled || !TryComp<BestiaComponent>(ent, out var bestia))
            return;

        if (!CanDevour(ent, args.Target, out var reason))
        {
            if (reason != null)
                Popup.PopupEntity(reason, ent, ent, PopupType.SmallCaution);
            return;
        }

        SkipCharge(args.Action);
        args.Handled = true;

        bestia.DevourTarget = args.Target;
        Dirty(ent, bestia);
        Ui.TryOpenUi(ent.Owner, VampireUiKey.Devour, args.Performer, true);
    }

    private void OnDevourOrganSelected(Entity<VampireComponent> ent, ref VampireDevourOrganSelectedMessage args)
    {
        Ui.CloseUi(ent.Owner, VampireUiKey.Devour, args.Actor, true);

        if (!TryComp<BestiaComponent>(ent, out var bestia) || bestia.DevourTarget is not { } target || !Exists(target))
            return;

        if (!CanDevour(ent, target, out var reason))
        {
            if (reason != null)
                Popup.PopupEntity(reason, ent, ent, PopupType.SmallCaution);
            return;
        }

        if (bestia.Trophies.GetValueOrDefault(args.Organ) >= GetMaxTrophies(bestia, args.Organ))
        {
            Popup.PopupEntity(Loc.GetString("vampire-bestia-devour-type-maxed"), ent, ent, PopupType.SmallCaution);
            return;
        }

        var devourAction = new VampireActionComponent
        {
            BloodCost = GetDevourCost(ent),
            AffectedByTrophies = true,
        };
        var cost = GetActionCost(ent, devourAction);
        if (!CanAfford(ent, cost))
        {
            SendNotEnoughBloodPopup(ent);
            return;
        }

        DoAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, ent, bestia.DevourTime, new VampireDevourDoAfterEvent(args.Organ, cost), ent, target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            MovementThreshold = 0.05f,
            DistanceThreshold = 1.5f
        });
    }

    private FixedPoint2 GetDevourCost(Entity<VampireComponent> ent)
    {
        return TryGetVampireAction<VampireDevourActionEvent>(ent.Comp, out var action)
            ? GetBaseCost(action)
            : FixedPoint2.Zero;
    }

    private void OnDevourDoAfter(Entity<VampireComponent> ent, ref VampireDevourDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        args.Handled = true;
        if (TryComp<BestiaComponent>(ent, out var devourer))
            Audio.PlayPredicted(devourer.DevourSound, target, ent);

        if (Net.IsClient || !TryComp<BestiaComponent>(ent, out var bestia))
            return;

        if (!CanDevour(ent, target, out var reason))
        {
            if (reason != null)
                Popup.PopupEntity(reason, ent, ent, PopupType.SmallCaution);
            return;
        }

        if (!GetDevourableOrgans(bestia, target).Contains(args.Organ))
        {
            Popup.PopupEntity(Loc.GetString("vampire-bestia-dissect-extract-fail"), ent, ent, PopupType.SmallCaution);
            return;
        }

        if (bestia.Trophies.GetValueOrDefault(args.Organ) >= GetMaxTrophies(bestia, args.Organ))
            return;

        if (!TryUseBlood(ent, args.BloodCost))
            return;

        bestia.Trophies[args.Organ] = bestia.Trophies.GetValueOrDefault(args.Organ) + 1;
        if (Mind.TryGetMind(target, out var mind, out _))
            bestia.ExtractedByMind[mind] = bestia.ExtractedByMind.GetValueOrDefault(mind) + 1;

        Dirty(ent, bestia);

        Damage.TryChangeDamage(target, bestia.DevourDamage, origin: ent);
        Bloodstream.TryBleedOut(target, 20);
        Chat.TryEmoteWithoutChat(target, ProtoMan.Index(bestia.DevourEmote), true);

        Popup.PopupEntity(Loc.GetString("vampire-bestia-devour-success",
            ("organ", Loc.GetString($"vampire-bestia-{args.Organ.ToString().ToLowerInvariant()}"))), ent, ent, PopupType.Medium);

        AdminLog.Add(Content.Shared.Database.LogType.Action, Content.Shared.Database.LogImpact.Medium,
            $"{ToPrettyString(ent):user} devoured the {args.Organ} essence of {ToPrettyString(target):target}");

        UpdateTrophyProtections(ent);
        RefreshTrophiesUi((ent, ent.Comp, bestia));
    }

    private void OnInfectedTrophy(Entity<VampireComponent> ent, ref VampireInfectedTrophyActionEvent args)
    {
        if (args.Handled || ent.Owner == args.Target)
            return;

        args.Handled = true;

        var heart = GetTrophyCount(ent, BestiaOrganType.Heart);
        var liver = GetTrophyCount(ent, BestiaOrganType.Liver);
        var eyes = GetTrophyCount(ent, BestiaOrganType.Eyes);
        var stomach = GetTrophyCount(ent, BestiaOrganType.Stomach);

        var shooterPos = TransformSys.GetMapCoordinates(args.Performer).Position;
        var direction = (TransformSys.GetMapCoordinates(args.Target).Position - shooterPos).Normalized();
        var projectile = PredictedSpawnAtPosition(args.ProjectileId, Transform(args.Performer).Coordinates);

        if (TryComp<ProjectileComponent>(projectile, out var projectileComp))
            projectileComp.Damage *= 1f + heart * 0.5f;

        if (TryComp<ProjectileAoEComponent>(projectile, out var aoe))
            aoe.DamageRadius += CalculateValue(0f, stomach, 1f, 5f);

        if (TryComp<ProjectileInfectComponent>(projectile, out var infect))
            infect.Prob = CalculateValue(0f, liver, 0.03f, 0.4f);

        if (TryComp<TimedDespawnComponent>(projectile, out var despawn))
            despawn.Lifetime = CalculateValue(0f, eyes, 0.035f, 0.525f);

        _gun.ShootProjectile(projectile, direction, Vector2.Zero, null, args.Performer, SharedGunSystem.ProjectileSpeed / 2);
    }

    private void OnLunge(Entity<VampireComponent> ent, ref VampireLungeActionEvent args)
    {
        if (args.Handled)
            return;

        var heart = GetTrophyCount(ent, BestiaOrganType.Heart);
        var lungs = GetTrophyCount(ent, BestiaOrganType.Lungs);
        var kidneys = GetTrophyCount(ent, BestiaOrganType.Kidneys);
        var stomach = GetTrophyCount(ent, BestiaOrganType.Stomach);

        var lunge = new VampireLungeComponent
        {
            Body = ent,
            Radius = CalculateValue(0.5f, stomach, 0.5f, 1.5f),
            StunSeconds = CalculateValue(0.5f, heart, 0.5f, float.MaxValue),
            BloodAmount = CalculateValue(5, kidneys, 5f, 50f),
            MaxRange = CalculateValue(5f, lungs, 1f, 11f)
        };

        LaunchLunge(args.Performer, TransformSys.ToMapCoordinates(args.Target).Position, lunge);
        args.Handled = true;
    }

    private void LaunchLunge(EntityUid performer, Vector2 targetPos, VampireLungeComponent settings)
    {
        var position = TransformSys.GetWorldPosition(performer);
        var raw = targetPos - position;
        var distance = Math.Min(settings.MaxRange, raw.Length());
        if (distance <= 0.01f)
            return;

        var speed = Math.Max(5f, distance / 0.5f);
        Throwing.TryThrow(performer, raw.Normalized() * distance, speed, compensateFriction: true);

        if (Net.IsClient)
            return;

        var lunge = EnsureComp<VampireLungeComponent>(performer);
        lunge.Body = settings.Body;
        lunge.Radius = settings.Radius;
        lunge.StunSeconds = settings.StunSeconds;
        lunge.BloodAmount = settings.BloodAmount;
        lunge.StealBlood = settings.StealBlood;
        lunge.JumpsLeft = settings.JumpsLeft;
        lunge.MaxRange = settings.MaxRange;
        lunge.ImpactTime = Timing.CurTime + TimeSpan.FromSeconds(distance / speed);
    }

    private void UpdateLunges()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<VampireLungeComponent>();
        while (query.MoveNext(out var uid, out var lunge))
        {
            if (now < lunge.ImpactTime)
                continue;

            foreach (var body in Lookup.GetEntitiesInRange<BodyComponent>(Transform(uid).Coordinates, lunge.Radius))
            {
                if (body.Owner == uid || body.Owner == lunge.Body)
                    continue;

                Bloodstream.TryBleedOut(body.Owner, lunge.BloodAmount);
                Stun.TryUpdateParalyzeDuration(body.Owner, TimeSpan.FromSeconds(lunge.StunSeconds));

                if (lunge.StealBlood && TryComp<VampireComponent>(lunge.Body, out var vampire))
                    AddBlood((lunge.Body, vampire), lunge.BloodAmount);
            }

            if (lunge.JumpsLeft <= 0)
            {
                RemCompDeferred<VampireLungeComponent>(uid);
                continue;
            }

            var victims = GetLungeVictims(uid, lunge.MaxRange);
            if (victims.Count == 0)
            {
                RemCompDeferred<VampireLungeComponent>(uid);
                continue;
            }

            lunge.JumpsLeft--;
            var next = Random.Pick(victims);
            var targetPos = TransformSys.GetWorldPosition(next);
            var distance = Math.Min(lunge.MaxRange, (targetPos - TransformSys.GetWorldPosition(uid)).Length());
            var speed = Math.Max(5f, distance / 0.5f);
            Throwing.TryThrow(uid, (targetPos - TransformSys.GetWorldPosition(uid)).Normalized() * distance, speed, compensateFriction: true);
            lunge.ImpactTime = now + lunge.JumpInterval + TimeSpan.FromSeconds(distance / speed);
        }
    }

    private List<EntityUid> GetLungeVictims(EntityUid uid, float range)
    {
        return Lookup.GetEntitiesInRange<BodyComponent>(Transform(uid).Coordinates, range)
            .Where(x => x.Owner != uid && !MobState.IsDead(x.Owner) && !HasComp<VampireComponent>(x.Owner))
            .Select(x => x.Owner)
            .ToList();
    }

    private void OnMarkPrey(Entity<VampireComponent> ent, ref VampireMarkPreyActionEvent args)
    {
        if (args.Handled || ent.Owner == args.Target)
            return;

        var heart = GetTrophyCount(ent, BestiaOrganType.Heart);
        var kidneys = GetTrophyCount(ent, BestiaOrganType.Kidneys);
        var eyes = GetTrophyCount(ent, BestiaOrganType.Eyes);

        var maxRange = CalculateValue(3f, eyes, 0.5f, 8f);
        if ((TransformSys.GetWorldPosition(args.Target) - TransformSys.GetWorldPosition(ent)).Length() > maxRange)
        {
            Popup.PopupEntity(Loc.GetString("vampire-bestia-mark-too-far"), ent, ent, PopupType.SmallCaution);
            return;
        }

        var duration = TimeSpan.FromSeconds(CalculateValue(5f, kidneys, 1f, 15f));
        MovementMod.TryUpdateMovementSpeedModDuration(args.Target, args.SlowdownStatusEffect, duration, 0.5f);

        if (Net.IsServer)
        {
            var mark = EnsureComp<VampireMarkedPreyComponent>(args.Target);
            mark.Vampire = ent;
            mark.EndTime = Timing.CurTime + duration;
            mark.NextTick = Timing.CurTime + TimeSpan.FromSeconds(1);
            mark.Chance = CalculateValue(0f, heart, 0.1f, 0.6f);
            mark.Damage = new DamageSpecifier
            {
                DamageDict =
                {
                    { args.DamageType, CalculateValue(0f, heart, 1f, 6f) },
                },
            };
        }

        args.Handled = true;
    }

    private void UpdateMarkedPrey()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<VampireMarkedPreyComponent>();
        while (query.MoveNext(out var uid, out var mark))
        {
            if (now >= mark.EndTime)
            {
                RemCompDeferred<VampireMarkedPreyComponent>(uid);
                continue;
            }

            if (now < mark.NextTick)
                continue;

            mark.NextTick = now + TimeSpan.FromSeconds(1);
            if (Random.Prob(mark.Chance))
                Damage.TryChangeDamage(uid, mark.Damage, true, origin: mark.Vampire);
        }
    }

    private bool TryRevertForm(EntityUid performer, EntProtoId reappearEffect)
    {
        if (!HasComp<VampirePolymorphComponent>(performer))
            return false;

        if (Net.IsServer)
        {
            SpawnAtPosition(reappearEffect, Transform(performer).Coordinates);
            RevertPolymorph(performer);
        }

        return true;
    }

    private EntityUid? TransformIntoForm(Entity<VampireComponent> ent, ProtoId<Content.Shared.Polymorph.PolymorphPrototype> proto, EntProtoId mistEffect)
    {
        if (_cuffable.TryGetLastCuff(ent.Owner, out var cuffs))
            _cuffable.Uncuff(ent.Owner, null, cuffs.Value);

        if (!TryPolymorphVampire(ent, proto, out var form) || form == null)
            return null;

        SpawnAtPosition(mistEffect, Transform(form.Value).Coordinates);
        return form;
    }

    private void ApplyFormStats(EntityUid form, float maxHealth, float bonusDamage, ProtoId<DamageTypePrototype> bonusType,
        float speedMultiplier, float healMultiplier, FixedPoint2 bloodSteal, EntityUid vampire)
    {
        MobThreshold.SetMobStateThreshold(form, maxHealth, Content.Shared.Mobs.MobState.Dead);

        if (TryComp<MeleeWeaponComponent>(form, out var weapon))
        {
            var damage = (int) Math.Round(bonusDamage);
            weapon.Damage.DamageDict[bonusType] = weapon.Damage.DamageDict.GetValueOrDefault(bonusType) + damage;
            Dirty(form, weapon);
        }

        if (TryComp<MovementSpeedModifierComponent>(form, out var speed))
        {
            MovementSpeed.ChangeBaseSpeed(form,
                speed.BaseWalkSpeed * speedMultiplier,
                speed.BaseSprintSpeed * speedMultiplier,
                speed.BaseAcceleration);
        }

        if (TryComp<LeechMeleeWeaponComponent>(form, out var leech))
        {
            if (leech.Heal != null)
                leech.Heal *= healMultiplier;
            if (leech.HealGroups != null)
                leech.HealGroups *= healMultiplier;
        }

        var absorption = EnsureComp<VampireBloodAbsorptionComponent>(form);
        absorption.VampireOwner = vampire;
        absorption.BloodStealAmount = bloodSteal;
    }

    private void OnMetamorphosisBats(Entity<VampireComponent> ent, ref VampireMetamorphosisBatsActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (TryRevertForm(args.Performer, args.MistReappearEffect))
        {
            SkipCharge(args.Action);
            return;
        }

        if (Net.IsClient)
            return;

        if (TransformIntoForm(ent, args.PolymorphProto, args.MistEffect) is not { } bats)
        {
            SkipCharge(args.Action);
            return;
        }

        var heart = GetTrophyCount(ent, BestiaOrganType.Heart);
        ApplyFormStats(bats,
            CalculateValue(130f, heart, 20f, 250f),
            CalculateValue(0f, heart, 0.75f, 8f),
            args.BonusDamageType,
            CalculateValue(1f, GetTrophyCount(ent, BestiaOrganType.Lungs), 0.05f, 1.3f),
            CalculateValue(1f, GetTrophyCount(ent, BestiaOrganType.Kidneys), 1f, 10f),
            CalculateValue(0f, GetTrophyCount(ent, BestiaOrganType.Liver), 0.5f, 3f),
            ent);
    }

    private void OnMetamorphosisHound(Entity<VampireComponent> ent, ref VampireMetamorphosisHoundActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (TryRevertForm(args.Performer, args.MistReappearEffect))
        {
            SkipCharge(args.Action);
            return;
        }

        if (Net.IsClient)
            return;

        if (TransformIntoForm(ent, args.PolymorphProto, args.MistEffect) is not { } hound)
        {
            SkipCharge(args.Action);
            return;
        }

        var heart = GetTrophyCount(ent, BestiaOrganType.Heart);
        ApplyFormStats(hound,
            CalculateValue(140f, heart, 30f, 320f),
            CalculateValue(0f, heart, 1f, 6f),
            args.BonusDamageType,
            CalculateValue(1f, GetTrophyCount(ent, BestiaOrganType.Lungs), 0.05f, 1.3f),
            CalculateValue(1f, GetTrophyCount(ent, BestiaOrganType.Kidneys), 1f, 10f),
            CalculateValue(0f, GetTrophyCount(ent, BestiaOrganType.Liver), 0.5f, 10f),
            ent);
    }

    private void OnAnabiosis(Entity<VampireComponent> ent, ref VampireAnabiosisActionEvent args)
    {
        if (args.Handled)
            return;

        if (HasComp<VampirePolymorphComponent>(args.Performer))
        {
            Popup.PopupEntity(Loc.GetString("vampire-bestia-anabiosis-polymorphed"), args.Performer, args.Performer, PopupType.SmallCaution);
            return;
        }

        args.Handled = true;

        if (Net.IsClient)
            return;

        var coffin = SpawnAtPosition(args.CoffinProto, Transform(ent).Coordinates);
        if (!TryComp<EntityStorageComponent>(coffin, out var storage))
        {
            Del(coffin);
            SkipCharge(args.Action);
            return;
        }

        Container.Insert(ent.Owner, storage.Contents, force: true);
        if (TryComp<VampireCoffinComponent>(coffin, out var coffinComp))
            Status.TryAddStatusEffectDuration(ent.Owner, coffinComp.SleepStatusEffect, args.Duration);
    }

    private void OnSummonBats(Entity<VampireComponent> ent, ref VampireSummonBatsActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        Audio.PlayPredicted(args.Sound, args.Performer, args.Performer);

        if (Net.IsClient)
            return;

        var heart = GetTrophyCount(ent, BestiaOrganType.Heart);
        var lungs = GetTrophyCount(ent, BestiaOrganType.Lungs);
        var liver = GetTrophyCount(ent, BestiaOrganType.Liver);
        var kidneys = GetTrophyCount(ent, BestiaOrganType.Kidneys);
        var count = CalculateCountFromTrophies(GetTotalTrophies(ent), 1, 20, 4);

        for (var i = 0; i < count; i++)
        {
            var offset = new Vector2(Random.NextFloat(-1.5f, 1.5f), Random.NextFloat(-1.5f, 1.5f));
            var bat = SpawnAtPosition(args.BatsProto, Transform(args.Performer).Coordinates.Offset(offset));

            ApplyFormStats(bat,
                CalculateValue(80f, heart, 10f, 140f),
                CalculateValue(0f, heart, 0.75f, 6f),
                args.BonusDamageType,
                CalculateValue(1f, lungs, 0.1f, 1.6f),
                Math.Max(1, kidneys),
                CalculateValue(0f, liver, 0.5f, 10f),
                ent);
        }
    }

    private void OnResonantShriek(Entity<VampirePolymorphComponent> ent, ref VampireResonantShriekActionEvent args)
    {
        if (args.Handled || !HasComp<VampireComponent>(ent.Comp.Body))
            return;

        args.Handled = true;

        var vampire = ent.Comp.Body;
        var range = CalculateValue(2f, GetTrophyCount(vampire, BestiaOrganType.Stomach), 0.33f, 5f);
        var stun = CalculateValue(0.5f, GetTrophyCount(vampire, BestiaOrganType.Heart), 0.33f, 2f);

        Audio.PlayPredicted(args.Sound, ent, ent);

        foreach (var target in Lookup.GetEntitiesInRange<DamageableComponent>(Transform(ent).Coordinates, range))
        {
            if (HasComp<MobStateComponent>(target))
                continue;

            var isGlass = TryComp<PhysicsComponent>(target, out var physics) && physics.CollisionLayer == (int) Content.Shared.Physics.CollisionGroup.GlassLayer;
            if (!isGlass && !IsLightSource(target))
                continue;

            Damage.TryChangeDamage(target.Owner, args.Damage, true);
        }

        foreach (var mob in Lookup.GetEntitiesInRange<MobStateComponent>(Transform(ent).Coordinates, range))
        {
            if (mob.Owner != ent.Owner)
                Stun.TryAddStunDuration(mob.Owner, TimeSpan.FromSeconds(stun));
        }
    }

    protected virtual bool IsLightSource(EntityUid uid)
    {
        return false;
    }

    private void OnLungeFinale(Entity<VampirePolymorphComponent> ent, ref VampireLungeFinaleActionEvent args)
    {
        if (args.Handled || !HasComp<VampireComponent>(ent.Comp.Body))
            return;

        var vampire = ent.Comp.Body;
        var range = CalculateValue(5f, GetTrophyCount(vampire, BestiaOrganType.Lungs), 0.5f, 8f);
        var victims = GetLungeVictims(ent, range);
        if (victims.Count == 0)
        {
            Popup.PopupEntity(Loc.GetString("vampire-bestia-lunge-no-targets"), ent, ent, PopupType.SmallCaution);
            return;
        }

        args.Handled = true;

        if (Net.IsClient)
            return;

        var settings = new VampireLungeComponent
        {
            Body = vampire,
            Radius = CalculateValue(0.5f, GetTrophyCount(vampire, BestiaOrganType.Stomach), 0.5f, 1.5f),
            StunSeconds = CalculateValue(0.5f, GetTrophyCount(vampire, BestiaOrganType.Heart), 0.5f, float.MaxValue),
            BloodAmount = CalculateValue(5, GetTrophyCount(vampire, BestiaOrganType.Kidneys), 5f, 50f),
            StealBlood = true,
            JumpsLeft = CalculateCountFromTrophies(GetTotalTrophies(vampire), 1, 10, 5) - 1,
            MaxRange = range
        };

        LaunchLunge(ent, TransformSys.GetWorldPosition(Random.Pick(victims)), settings);
    }
}
