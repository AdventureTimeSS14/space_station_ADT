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
using Content.Shared.ADT.Vampire.Prototypes;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Cuffs;
using Content.Shared.Coordinates;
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
using Content.Shared.Lock;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.SSDIndicator;
using Content.Shared.StatusEffectNew;
using Content.Shared.Storage.Components;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Containers;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Spawners;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem
{
    [Dependency] private SharedCuffableSystem _cuffable = default!;
    [Dependency] private SharedGunSystem _gun = default!;
    [Dependency] private LockSystem _lock = default!;
    [Dependency] private SleepingSystem _sleeping = default!;

    private void InitializeBestia()
    {
        SubscribeLocalEvent<BestiaComponent, DamageModifyEvent>(OnBestiaDamageModify);
        SubscribeLocalEvent<BestiaComponent, BeforeStaminaDamageEvent>(OnBestiaStaminaModify);

        SubscribeLocalEvent<VampireBloodAbsorptionComponent, MeleeHitEvent>(OnAbsorptionHit);
        SubscribeLocalEvent<VampireCoffinComponent, DestructionAttemptEvent>(OnCoffinDestruction);
        SubscribeLocalEvent<VampireCoffinComponent, EntityTerminatingEvent>(OnCoffinTerminating);
        SubscribeLocalEvent<VampireCoffinComponent, EntRemovedFromContainerMessage>(OnCoffinContentsRemoved);
        SubscribeLocalEvent<ForcedSleepingStatusEffectComponent, StatusEffectRemovedEvent>(OnCoffinSleepEnded);
        SubscribeLocalEvent<VampireMarkedPreyComponent, ComponentShutdown>(OnMarkedPreyShutdown);
        SubscribeLocalEvent<VampireLungeComponent, ComponentShutdown>(OnLungeShutdown);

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

    public int GetTotalTrophies(EntityUid uid)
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
        if (!TryComp<BestiaComponent>(uid, out var bestia))
            return cost;

        return cost * (1f - Scale(uid, bestia.BloodCostReduction) / 100f);
    }

    private float Scale(EntityUid uid, BestiaTrophyScaling scaling)
    {
        return scaling.Get(GetTrophyCount(uid, scaling.Organ));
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
        if (!TryComp<BestiaComponent>(vampire, out var bestia))
            return;

        foreach (var unlock in bestia.Unlocks)
        {
            if (GetTrophyCount(vampire, unlock.Organ) >= unlock.Required)
                EntityManager.AddComponents(vampire, unlock.Components, false);
        }

        UpdateXrayVision(vampire);
    }

    public bool HasBestiaXray(EntityUid uid)
    {
        if (!TryComp<BestiaComponent>(uid, out var bestia))
            return false;

        foreach (var unlock in bestia.Unlocks)
        {
            if (unlock.Xray && bestia.Trophies.GetValueOrDefault(unlock.Organ) >= unlock.Required)
                return true;
        }

        return false;
    }

    private void OnBestiaDamageModify(Entity<BestiaComponent> ent, ref DamageModifyEvent args)
    {
        var modifiers = new Dictionary<ProtoId<DamageTypePrototype>, float>();

        foreach (var protection in ent.Comp.Protections)
        {
            var percent = protection.Percent.Get(ent.Comp.Trophies.GetValueOrDefault(protection.Percent.Organ));
            var multiplier = 1f - Math.Clamp(percent, 0f, 100f) / 100f;
            if (multiplier >= 1f)
                continue;

            foreach (var type in protection.Types)
            {
                modifiers[type] = modifiers.TryGetValue(type, out var existing) ? existing * multiplier : multiplier;
            }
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
        var percent = ent.Comp.StaminaProtection.Get(ent.Comp.Trophies.GetValueOrDefault(ent.Comp.StaminaProtection.Organ));
        args.Value *= 1f - Math.Clamp(percent, 0f, 100f) / 100f;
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

    private void OnCoffinSleepEnded(Entity<ForcedSleepingStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        if (Net.IsClient)
            return;

        if (!Container.TryGetContainingContainer(args.Target, out var container)
            || !TryComp<VampireCoffinComponent>(container.Owner, out var coffin))
            return;

        if (MetaData(ent).EntityPrototype?.ID != coffin.SleepStatusEffect.Id)
            return;

        _lock.Unlock(container.Owner, null);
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

    private void AddPassive(List<PassiveBonusInfo> list, BestiaComponent bestia, BestiaTrophyScaling scaling)
    {
        if (scaling.Description is not { } description)
            return;

        var count = bestia.Trophies.GetValueOrDefault(scaling.Organ);
        var (color, maxed) = GetOrganProgressColor(count, GetMaxTrophies(bestia, scaling.Organ));
        list.Add(new PassiveBonusInfo
        {
            Text = Loc.GetString(description, ("value", Math.Round(scaling.Get(count), 2))),
            Color = color,
            IsMaxed = maxed,
        });
    }

    private List<PassiveBonusInfo> GetPassiveBonuses(BestiaComponent bestia)
    {
        var list = new List<PassiveBonusInfo>();
        foreach (var protection in bestia.Protections)
        {
            AddPassive(list, bestia, protection.Percent);
        }

        AddPassive(list, bestia, bestia.StaminaProtection);
        AddPassive(list, bestia, bestia.BloodCostReduction);
        AddPassive(list, bestia, bestia.BiteDelayReduction);
        AddPassive(list, bestia, bestia.BiteBloodBonus);
        AddPassive(list, bestia, bestia.HealingBonus);

        foreach (var unlock in bestia.Unlocks)
        {
            var count = bestia.Trophies.GetValueOrDefault(unlock.Organ);
            var unlocked = count >= unlock.Required;
            var (color, maxed) = GetOrganProgressColor(count, GetMaxTrophies(bestia, unlock.Organ));
            list.Add(new PassiveBonusInfo
            {
                Text = Loc.GetString(unlock.Description, ("unlocked", unlocked ? "yes" : "no"), ("required", unlock.Required)),
                Color = unlocked ? color : Color.Orange,
                IsMaxed = maxed,
            });
        }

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
        var list = new List<OrganBonusDetail>();
        if (Actions.GetEvent(action) is not IBestiaScaledAction scaled)
            return list;

        foreach (var scaling in scaled.Scalings)
        {
            if (scaling.Description is not { } description)
                continue;

            var count = bestia.Trophies.GetValueOrDefault(scaling.Organ);
            var value = Math.Round(scaling.Get(count), 2);
            AddBonus(list, Loc.GetString(description, ("value", value)), count, GetMaxTrophies(bestia, scaling.Organ));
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
            if (GetDevourableOrganType(bestia, organ) is { } type)
                result.Add(type);
        }

        return result;
    }

    private BestiaOrganType? GetDevourableOrganType(BestiaComponent bestia, EntityUid organ)
    {
        if (HasComp<VampireDevouredOrganComponent>(organ)
            || !TryComp<OrganComponent>(organ, out var organComp)
            || organComp.Category is not { } category
            || !bestia.OrganCategories.TryGetValue(category.Id, out var type))
            return null;

        return type;
    }

    private bool TryGetDevourableOrgan(BestiaComponent bestia, EntityUid target, BestiaOrganType type, out EntityUid organ)
    {
        organ = default;
        if (!TryComp<BodyComponent>(target, out var body) || body.Organs == null)
            return false;

        foreach (var contained in body.Organs.ContainedEntities)
        {
            if (GetDevourableOrganType(bestia, contained) != type)
                continue;

            organ = contained;
            return true;
        }

        return false;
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

        if (GetDevourableOrgans(bestia, args.Target).Count == 0)
        {
            Popup.PopupClient(Loc.GetString("vampire-bestia-devour-nothing-left"), ent, ent, PopupType.SmallCaution);
            return;
        }

        SkipCharge(args.Action);
        args.Handled = true;

        bestia.DevourTarget = args.Target;
        Dirty(ent, bestia);
        Ui.TryOpenUi(ent.Owner, VampireUiKey.Devour, args.Performer, true);

        if (Net.IsServer)
            Ui.SetUiState(ent.Owner, VampireUiKey.Devour, new VampireDevourBoundUserInterfaceState(GetDevourableOrgans(bestia, args.Target)));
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

        if (!TryGetDevourableOrgan(bestia, target, args.Organ, out _))
        {
            Popup.PopupEntity(Loc.GetString("vampire-bestia-dissect-extract-fail"), ent, ent, PopupType.SmallCaution);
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

        var completion = new VampireDevourDoAfterEvent(args.Organ, cost);
        var doAfter = new DoAfterArgs(EntityManager, ent, bestia.DevourTime, completion, ent, target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            MovementThreshold = 0.05f,
            DistanceThreshold = 1.5f
        };
        if (DoAfter.TryStartDoAfter(doAfter, out var id) && DoAfter.IsRunning(id)
            && bestia.DevourEffect is { } effectPrototype)
        {
            var effect = PredictedSpawnAttachedTo(effectPrototype, target.ToCoordinates());
            Comp<TimedDespawnComponent>(effect).Lifetime = (float) doAfter.Delay.TotalSeconds;
            completion.Effect = GetNetEntity(effect);
        }
    }

    private FixedPoint2 GetDevourCost(Entity<VampireComponent> ent)
    {
        return TryGetVampireAction<VampireDevourActionEvent>(ent.Comp, out var action)
            ? GetBaseCost(action)
            : FixedPoint2.Zero;
    }

    private void OnDevourDoAfter(Entity<VampireComponent> ent, ref VampireDevourDoAfterEvent args)
    {
        if (TryGetEntity(args.Effect, out var effect))
            PredictedQueueDel(effect);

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

        if (!TryGetDevourableOrgan(bestia, target, args.Organ, out var organ))
        {
            Popup.PopupEntity(Loc.GetString("vampire-bestia-dissect-extract-fail"), ent, ent, PopupType.SmallCaution);
            return;
        }

        if (bestia.Trophies.GetValueOrDefault(args.Organ) >= GetMaxTrophies(bestia, args.Organ))
            return;

        if (!TryUseBlood(ent, args.BloodCost))
            return;

        EnsureComp<VampireDevouredOrganComponent>(organ);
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
        if (args.Handled)
            return;

        var shooter = TransformSys.GetMapCoordinates(args.Performer);
        var target = TransformSys.ToMapCoordinates(args.Target);
        if (shooter.MapId != target.MapId)
            return;

        var offset = target.Position - shooter.Position;
        if (offset.LengthSquared() < 0.0001f)
            return;

        args.Handled = true;

        var direction = offset.Normalized();
        var projectile = PredictedSpawnAtPosition(args.ProjectileId, Transform(args.Performer).Coordinates);

        if (TryComp<ProjectileComponent>(projectile, out var projectileComp))
            projectileComp.Damage *= Scale(ent, args.DamageMultiplier);

        if (TryComp<ProjectileAoEComponent>(projectile, out var aoe))
            aoe.DamageRadius += Scale(ent, args.ExtraRadius);

        if (TryComp<ProjectileInfectComponent>(projectile, out var infect))
            infect.Prob = Scale(ent, args.InfectChance);

        if (TryComp<TimedDespawnComponent>(projectile, out var despawn))
            despawn.Lifetime += Scale(ent, args.Lifetime);

        _gun.ShootProjectile(projectile, direction, Vector2.Zero, null, args.Performer, SharedGunSystem.ProjectileSpeed / 2);
    }

    private void OnLunge(Entity<VampireComponent> ent, ref VampireLungeActionEvent args)
    {
        if (args.Handled)
            return;

        var lunge = new VampireLungeComponent
        {
            Body = ent,
            Radius = Scale(ent, args.Radius),
            StunSeconds = Scale(ent, args.Stun),
            BloodAmount = Scale(ent, args.BloodSteal),
            MaxRange = Scale(ent, args.Range),
            Impact = args.Impact,
            LaunchSound = args.LaunchSound,
            VictimEffect = args.VictimEffect,
            LaunchComponents = args.LaunchComponents,
        };

        Audio.PlayPredicted(args.LaunchSound, args.Performer, args.Performer);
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

        var speed = settings.Speed;
        Dash(performer, targetPos, distance, speed);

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
        lunge.Speed = settings.Speed;
        lunge.Impact = settings.Impact;
        lunge.LaunchSound = settings.LaunchSound;
        lunge.VictimEffect = settings.VictimEffect;
        lunge.LaunchComponents = settings.LaunchComponents;
        lunge.ImpactTime = Timing.CurTime + TimeSpan.FromSeconds(distance / speed);
        lunge.NextJumpTime = null;
        AddLungeComponents(performer, lunge);
    }

    private void AddLungeComponents(EntityUid uid, VampireLungeComponent lunge)
    {
        foreach (var (name, entry) in lunge.LaunchComponents)
        {
            if (lunge.Added.ContainsKey(name) || EntityManager.HasComponent(uid, entry.Component.GetType()))
                continue;

            lunge.Added.Add(name, entry);
        }

        EntityManager.AddComponents(uid, lunge.Added, false);
    }

    private void OnLungeShutdown(Entity<VampireLungeComponent> ent, ref ComponentShutdown args)
    {
        if (Net.IsClient || TerminatingOrDeleted(ent))
            return;

        EntityManager.RemoveComponents(ent, ent.Comp.Added);
    }

    private void UpdateLunges()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<VampireLungeComponent>();
        while (query.MoveNext(out var uid, out var lunge))
        {
            if (lunge.NextJumpTime is { } nextJumpTime)
            {
                if (now < nextJumpTime)
                    continue;

                StartNextLungeJump(uid, lunge, now);
                continue;
            }

            if (now < lunge.ImpactTime)
                continue;

            PlayImpact(uid, lunge.Impact, false);

            foreach (var body in Lookup.GetEntitiesInRange<BodyComponent>(Transform(uid).Coordinates, lunge.Radius))
            {
                if (body.Owner == uid || body.Owner == lunge.Body)
                    continue;

                Bloodstream.TryBleedOut(body.Owner, lunge.BloodAmount);
                Stun.TryUpdateParalyzeDuration(body.Owner, TimeSpan.FromSeconds(lunge.StunSeconds));

                if (lunge.VictimEffect is { } victimEffect)
                    SpawnAttachedTo(victimEffect, body.Owner.ToCoordinates());

                if (lunge.StealBlood && TryComp<VampireComponent>(lunge.Body, out var vampire))
                    AddBlood((lunge.Body, vampire), lunge.BloodAmount);
            }

            if (lunge.JumpsLeft <= 0)
            {
                RemCompDeferred<VampireLungeComponent>(uid);
                continue;
            }

            lunge.NextJumpTime = now + lunge.JumpInterval;
        }
    }

    private void StartNextLungeJump(EntityUid uid, VampireLungeComponent lunge, TimeSpan now)
    {
        lunge.NextJumpTime = null;

        var victims = GetLungeVictims(uid, lunge.MaxRange);
        if (victims.Count == 0)
        {
            RemCompDeferred<VampireLungeComponent>(uid);
            return;
        }

        lunge.JumpsLeft--;
        var next = Random.Pick(victims);
        var targetPos = TransformSys.GetWorldPosition(next);
        var distance = Math.Min(lunge.MaxRange, (targetPos - TransformSys.GetWorldPosition(uid)).Length());
        var speed = lunge.Speed;
        Audio.PlayPvs(lunge.LaunchSound, uid);
        Dash(uid, targetPos, distance, speed);
        lunge.ImpactTime = now + TimeSpan.FromSeconds(distance / speed);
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

        var maxRange = Scale(ent, args.Range);
        if ((TransformSys.GetWorldPosition(args.Target) - TransformSys.GetWorldPosition(ent)).Length() > maxRange)
        {
            Popup.PopupEntity(Loc.GetString("vampire-bestia-mark-too-far"), ent, ent, PopupType.SmallCaution);
            return;
        }

        var duration = TimeSpan.FromSeconds(Scale(ent, args.Duration));
        MovementMod.TryUpdateMovementSpeedModDuration(args.Target, args.SlowdownStatusEffect, duration, 0.5f);

        if (Net.IsServer)
        {
            var mark = EnsureComp<VampireMarkedPreyComponent>(args.Target);
            mark.Vampire = ent;
            mark.EndTime = Timing.CurTime + duration;
            mark.NextTick = Timing.CurTime + TimeSpan.FromSeconds(1);
            mark.Chance = Scale(ent, args.BurnChance);
            mark.Damage = new DamageSpecifier
            {
                DamageDict =
                {
                    { args.DamageType, Scale(ent, args.BurnDamage) },
                },
            };
            if (!Exists(mark.EffectUid) && args.Effect is { } effectPrototype)
                mark.EffectUid = PredictedSpawnAttachedTo(effectPrototype, args.Target.ToCoordinates());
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

    private bool TryRevertForm(EntityUid performer, EntProtoId? reappearEffect)
    {
        if (!HasComp<VampirePolymorphComponent>(performer))
            return false;

        if (Net.IsServer)
        {
            if (reappearEffect is { } effect)
                SpawnAtPosition(effect, Transform(performer).Coordinates);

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

        SetFormActionActive(args.Action, true);

        ApplyFormStats(bats,
            Scale(ent, args.Health),
            Scale(ent, args.BonusDamage),
            args.BonusDamageType,
            Scale(ent, args.SpeedMultiplier),
            Scale(ent, args.HealMultiplier),
            Scale(ent, args.BloodSteal),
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

        SetFormActionActive(args.Action, true);

        ApplyFormStats(hound,
            Scale(ent, args.Health),
            Scale(ent, args.BonusDamage),
            args.BonusDamageType,
            Scale(ent, args.SpeedMultiplier),
            Scale(ent, args.HealMultiplier),
            Scale(ent, args.BloodSteal),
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

        var inserted = Container.Insert(ent.Owner, storage.Contents, force: true);
        if (TryComp<VampireCoffinComponent>(coffin, out var coffinComp))
        {
            if (inserted && coffinComp.Effect is { } effectPrototype)
                coffinComp.EffectUid = PredictedSpawnAttachedTo(effectPrototype, coffin.ToCoordinates());

            Status.TryAddStatusEffectDuration(ent.Owner, coffinComp.SleepStatusEffect, args.Duration);
        }
    }

    private void OnSummonBats(Entity<VampireComponent> ent, ref VampireSummonBatsActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        Audio.PlayPredicted(args.Sound, args.Performer, args.Performer);

        if (Net.IsClient)
            return;

        var count = Math.Min(args.MaxBats, 1 + GetTotalTrophies(ent) / args.TrophiesPerBat);

        for (var i = 0; i < count; i++)
        {
            var offset = new Vector2(Random.NextFloat(-1.5f, 1.5f), Random.NextFloat(-1.5f, 1.5f));
            var bat = SpawnAtPosition(args.BatsProto, Transform(args.Performer).Coordinates.Offset(offset));

            ApplyFormStats(bat,
                Scale(ent, args.Health),
                Scale(ent, args.BonusDamage),
                args.BonusDamageType,
                Scale(ent, args.SpeedMultiplier),
                Scale(ent, args.HealMultiplier),
                Scale(ent, args.BloodSteal),
                ent);
        }
    }

    private void OnResonantShriek(Entity<VampirePolymorphComponent> ent, ref VampireResonantShriekActionEvent args)
    {
        if (args.Handled || !HasComp<VampireComponent>(ent.Comp.Body))
            return;

        args.Handled = true;

        var vampire = ent.Comp.Body;
        var range = Scale(vampire, args.Range);
        var stun = Scale(vampire, args.Stun);

        Audio.PlayPredicted(args.Sound, ent, ent);
        PlayImpact(ent, args.Impact);

        foreach (var target in Lookup.GetEntitiesInRange<DamageableComponent>(Transform(ent).Coordinates, range))
        {
            if (HasComp<MobStateComponent>(target))
                continue;

            if (!_tag.HasTag(target.Owner, args.WindowTag) && !IsLightSource(target))
                continue;

            Damage.TryChangeDamage(target.Owner, args.Damage, true, origin: ent);
        }

        foreach (var mob in Lookup.GetEntitiesInRange<MobStateComponent>(Transform(ent).Coordinates, range))
        {
            if (mob.Owner != ent.Owner)
                Stun.TryAddStunDuration(mob.Owner, TimeSpan.FromSeconds(stun));
        }
    }

    private void OnLungeFinale(Entity<VampirePolymorphComponent> ent, ref VampireLungeFinaleActionEvent args)
    {
        if (args.Handled || !HasComp<VampireComponent>(ent.Comp.Body))
            return;

        var vampire = ent.Comp.Body;
        var range = Scale(vampire, args.Range);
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
            Radius = Scale(vampire, args.Radius),
            StunSeconds = Scale(vampire, args.Stun),
            BloodAmount = Scale(vampire, args.BloodSteal),
            StealBlood = true,
            Impact = args.Impact,
            LaunchSound = args.LaunchSound,
            VictimEffect = args.VictimEffect,
            LaunchComponents = args.LaunchComponents,
            JumpsLeft = Math.Min(args.MaxJumps, 1 + GetTotalTrophies(vampire) / args.TrophiesPerJump) - 1,
            MaxRange = range,
        };

        Audio.PlayPvs(args.LaunchSound, ent);
        LaunchLunge(ent, TransformSys.GetWorldPosition(Random.Pick(victims)), settings);
    }

    private void OnMarkedPreyShutdown(Entity<VampireMarkedPreyComponent> ent, ref ComponentShutdown args)
    {
        PredictedQueueDel(ent.Comp.EffectUid);
    }

    private void OnCoffinContentsRemoved(Entity<VampireCoffinComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (!TryComp<EntityStorageComponent>(ent, out var storage)
            || storage.Contents.ContainedEntities.Any(uid => HasComp<VampireComponent>(uid)))
            return;

        PredictedQueueDel(ent.Comp.EffectUid);
        ent.Comp.EffectUid = null;
    }
}
