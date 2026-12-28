// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.ADT.Genetics.Components;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.Atmos.Rotting;
using Content.Shared.Bible.Components;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Nutrition.Components;
using Content.Shared.Popups;
using Content.Shared.SSDIndicator;
using Robust.Shared.Player;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem
{
    [Dependency] private SharedRottingSystem _rotting = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private StomachSystem _stomach = default!;

    private void InitializeBite()
    {
        SubscribeLocalEvent<VampireComponent, VampireDrinkingBloodActionEvent>(OnBiteAction);
        SubscribeLocalEvent<VampireComponent, VampireBiteDoAfterEvent>(OnBiteDoAfter);
        SubscribeLocalEvent<VampireBiteMarkComponent, ExaminedEvent>(OnBiteMarkExamined);
    }

    private void OnBiteAction(Entity<VampireComponent> ent, ref VampireDrinkingBloodActionEvent args)
    {
        if (args.Handled || args.Performer != ent.Owner || !TryComp<VampireBiteComponent>(ent, out var bite))
            return;

        if (!CanBite(ent, bite, args.Target, out var reason))
        {
            if (reason != null)
                Popup.PopupEntity(reason, ent, ent, PopupType.SmallCaution);
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager, ent, GetBiteDelay(ent, bite), new VampireBiteDoAfterEvent(), ent, args.Target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            MovementThreshold = 0.05f,
            DistanceThreshold = 1.5f,
            NeedHand = false,
        };

        if (!DoAfter.TryStartDoAfter(doAfter))
            return;

        Audio.PlayPredicted(bite.BiteSound, ent, ent);
        Popup.PopupEntity(Loc.GetString("vampire-blooddrink-countion", ("vampire", Identity.Name(ent, EntityManager, args.Target))),
            args.Target, args.Target, PopupType.MediumCaution);
        args.Handled = true;
    }

    private TimeSpan GetBiteDelay(Entity<VampireComponent> ent, VampireBiteComponent bite)
    {
        var reduction = TryComp<BestiaComponent>(ent, out var bestia) ? Scale(ent, bestia.BiteDelayReduction) : 0f;
        var seconds = Math.Max(0.5, bite.Delay.TotalSeconds - reduction);
        return TimeSpan.FromSeconds(seconds);
    }

    private bool CanBite(Entity<VampireComponent> ent, VampireBiteComponent bite, EntityUid target, out string? reason, bool popup = true)
    {
        reason = null;

        if (target == ent.Owner)
        {
            reason = Loc.GetString("vampire-blooddrink-self");
            return false;
        }

        if (!Interaction.InRangeUnobstructed(ent.Owner, target, popup: popup))
            return false;

        foreach (var slot in bite.MouthSlots)
        {
            if (!Inventory.TryGetSlotEntity(ent, slot, out var item)
                || !TryComp<IngestionBlockerComponent>(item, out var blocker)
                || !blocker.Enabled)
                continue;

            reason = Loc.GetString("vampire-blooddrink-mouth-covered");
            return false;
        }

        if (!HasComp<BloodstreamComponent>(target))
        {
            reason = Loc.GetString("vampire-blooddrink-no-blood");
            return false;
        }

        if (_rotting.IsRotten(target))
        {
            reason = Loc.GetString("vampire-blooddrink-rotted", ("target", Identity.Name(target, EntityManager)));
            return false;
        }

        if (HasComp<ThrallComponent>(target))
        {
            reason = Loc.GetString("vampire-blooddrink-not-thrall");
            return false;
        }

        if (TryComp<VampireComponent>(target, out var targetVampire))
            return CanStartDiablerie(ent, (target, targetVampire), out reason);

        if (TryComp<SSDIndicatorComponent>(target, out var ssd) && ssd.IsSSD && !MobState.IsDead(target))
        {
            reason = Loc.GetString("vampire-blooddrink-ssd");
            return false;
        }

        return true;
    }

    private void OnBiteDoAfter(Entity<VampireComponent> ent, ref VampireBiteDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target || !TryComp<VampireBiteComponent>(ent, out var bite))
            return;

        args.Handled = true;

        Audio.PlayPredicted(bite.DrainSound, ent, ent);

        if (Net.IsClient)
        {
            args.Repeat = CanContinueBite(ent, bite, target);
            return;
        }

        if (!CanBite(ent, bite, target, out var reason))
        {
            if (reason != null)
                Popup.PopupEntity(reason, ent, ent, PopupType.SmallCaution);
            return;
        }

        if (TryComp<VampireComponent>(target, out var targetVampire))
        {
            DiablerieBite(ent, bite, (target, targetVampire));
            return;
        }

        if (!TryComp<BloodstreamComponent>(target, out var bloodstream)
            || Bloodstream.GetBloodLevel((target, bloodstream)) <= 0)
        {
            Popup.PopupEntity(Loc.GetString("vampire-blooddrink-empty"), ent, ent, PopupType.SmallCaution);
            return;
        }

        if (HasComp<BibleUserComponent>(target) && !HasTruePower(ent))
        {
            if (TryComp<VampireWeaknessComponent>(ent, out var weakness))
                Damage.TryChangeDamage(ent.Owner, weakness.HolyDamage, true);

            Popup.PopupEntity(Loc.GetString("vampire-ingest-holyblood"), ent, ent, PopupType.LargeCaution);
            AdminLog.Add(LogType.Damaged, LogImpact.Low, $"{ToPrettyString(ent):user} tried to bite holy {ToPrettyString(target):target}");
            return;
        }

        var diablerieBonus = TryComp<VampireDiablerieComponent>(ent, out var diablerie)
            ? diablerie.DiablerieLevel * diablerie.SuckingBonusPerLevel
            : 0f;

        var toStomach = bite.Volume * bite.StomachRatio;
        if (bloodstream.BloodSolution is { } bloodSolution)
        {
            var split = _solution.SplitSolution(bloodSolution, toStomach);
            if (!TryIngestBlood(ent, split))
                _solution.AddSolution(bloodSolution, split);
        }

        Bloodstream.TryModifyBloodLevel((target, bloodstream), -(bite.Volume - toStomach));

        var vitae = CalculateBiteVitae(bite, target, out var mind);
        var trophyBlood = TryComp<BestiaComponent>(ent, out var bestia) ? Scale(ent, bestia.BiteBloodBonus) : 0f;
        var blood = bite.Blood + diablerieBonus + trophyBlood;
        if (GetClass(ent.Comp) is { } vampireClass)
            blood += vampireClass.BiteBloodBonus;

        if (vitae <= 0)
            blood *= bite.DrainedVictimBloodMultiplier;

        AddBlood(ent, blood);

        if (vitae > 0 && mind is { } mindId)
        {
            var previous = GetVitaeFromMind(bite, mindId);
            if (previous <= 0)
                ent.Comp.UniqueVictims++;

            bite.VitaeByMind[mindId] = previous + vitae;
            AddVitae(ent, vitae);
        }

        Damage.TryChangeDamage(ent.Owner, bite.Heal, true, false);
        ApplyToxicBlood(ent, bite, bloodstream);
        ApplyBiteClassEffects(ent, target);
        ApplyBiteMark(bite, target);

        AdminLog.Add(LogType.Damaged, LogImpact.Low,
            $"{ToPrettyString(ent):user} bit {ToPrettyString(target):target} for {bite.Volume}u of blood, gained {vitae} vitae and {blood} blood");

        args.Repeat = CanContinueBite(ent, bite, target);
        if (!args.Repeat && Bloodstream.GetBloodLevel((target, bloodstream)) <= 0)
            Popup.PopupEntity(Loc.GetString("vampire-blooddrink-empty"), ent, ent, PopupType.SmallCaution);
    }

    private bool CanContinueBite(Entity<VampireComponent> ent, VampireBiteComponent bite, EntityUid target)
    {
        if (TerminatingOrDeleted(target) || HasComp<VampireComponent>(target))
            return false;

        if (HasComp<BibleUserComponent>(target) && !HasTruePower(ent))
            return false;

        if (!CanBite(ent, bite, target, out _, false))
            return false;

        return Bloodstream.GetBloodLevel(target) > 0;
    }

    private void ApplyToxicBlood(Entity<VampireComponent> ent, VampireBiteComponent bite, BloodstreamComponent bloodstream)
    {
        var bloodReference = bloodstream.BloodReferenceSolution;
        foreach (var (reagent, damage) in bite.ToxicBlood)
        {
            if (!bloodReference.ContainsPrototype(reagent))
                continue;

            Damage.TryChangeDamage(ent.Owner, damage, true, false);
            Popup.PopupEntity(Loc.GetString(bite.ToxicBloodPopup), ent, ent, PopupType.MediumCaution);
            return;
        }
    }

    private bool TryIngestBlood(EntityUid vampire, Solution solution)
    {
        if (solution.Volume <= 0 || !TryComp<BodyComponent>(vampire, out var body) || body.Organs == null)
            return false;

        foreach (var organ in body.Organs.ContainedEntities)
        {
            if (HasComp<StomachComponent>(organ) && _stomach.CanTransferSolution(organ, solution))
                return _stomach.TryTransferSolution(organ, solution);
        }

        return false;
    }

    private FixedPoint2 CalculateBiteVitae(VampireBiteComponent bite, EntityUid target, out EntityUid? mind)
    {
        mind = null;

        if (!HasComp<HumanoidProfileComponent>(target) || HasComp<DnaModifiedComponent>(target))
            return FixedPoint2.Zero;

        if (!Mind.TryGetMind(target, out var mindId, out _) || !HasComp<ActorComponent>(target))
            return FixedPoint2.Zero;

        mind = mindId;

        if (MobState.IsDead(target))
            return FixedPoint2.Zero;

        var perBite = MobState.IsCritical(target) ? bite.VitaeCritical : bite.Vitae;
        var remaining = bite.VitaePerVictim - GetVitaeFromMind(bite, mindId);
        if (remaining <= 0)
            return FixedPoint2.Zero;

        return FixedPoint2.Min(perBite, remaining);
    }

    private void ApplyBiteClassEffects(Entity<VampireComponent> ent, EntityUid target)
    {
        if (GetClass(ent.Comp) is not { } vampireClass)
            return;

        if (vampireClass.BiteHeal is { } heal)
            Damage.TryChangeDamage(ent.Owner, heal, true, false);

        if (vampireClass.BiteLightDamage is { } lightDamage)
            DamageLightsInRange(ent, vampireClass.BiteLightRadius, lightDamage);

        if (vampireClass.BiteThrallHeal is { } thrallHeal && TryComp<ThrallOwnerComponent>(ent, out var owner))
        {
            foreach (var thrall in owner.ThrallOwned)
            {
                if (!Exists(thrall) || MobState.IsDead(thrall))
                    continue;

                Damage.TryChangeDamage(thrall, thrallHeal, true, false);
            }
        }
    }

    private void ApplyBiteMark(VampireBiteComponent bite, EntityUid target)
    {
        var mark = EnsureComp<VampireBiteMarkComponent>(target);
        mark.EndTime = Timing.CurTime + bite.MarkDuration;
        mark.Bites++;
        Dirty(target, mark);
    }

    private void OnBiteMarkExamined(Entity<VampireBiteMarkComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || Timing.CurTime > ent.Comp.EndTime)
            return;

        var key = ent.Comp.Bites > 2 ? "vampire-bite-mark-examine-many" : "vampire-bite-mark-examine";
        args.PushMarkup(Loc.GetString(key, ("target", Identity.Entity(ent, EntityManager))));
    }
}
