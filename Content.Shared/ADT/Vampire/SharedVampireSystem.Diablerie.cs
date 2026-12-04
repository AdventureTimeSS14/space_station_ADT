// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using System.Linq;
using Content.Shared.Administration.Systems;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.Bible.Components;
using Content.Shared.Damage;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.IdentityManagement;
using Content.Shared.IdentityManagement.Components;
using Content.Shared.Inventory;
using Content.Shared.Humanoid;
using Content.Shared.Mindshield.Components;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem
{
    [Dependency] private RejuvenateSystem _rejuvenate = default!;

    private void InitializeDiablerie()
    {
        SubscribeLocalEvent<VampireDiablerieComponent, ExaminedEvent>(OnDiablerieExamined);
        SubscribeLocalEvent<VampireDiablerieComponent, MeleeHitEvent>(OnDiablerieMeleeHit);
        SubscribeLocalEvent<VampireComponent, VampireSacramentInitiationActionEvent>(OnSacramentInitiation);
    }

    private void OnDiablerieMeleeHit(Entity<VampireDiablerieComponent> ent, ref MeleeHitEvent args)
    {
        if (ent.Comp.DiablerieLevel >= ent.Comp.MeleeBonusLevel && args.HitEntities.Count > 0)
            args.BonusDamage += ent.Comp.MeleeBonus;
    }

    private void OnDiablerieExamined(Entity<VampireDiablerieComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var name = Identity.Name(ent, EntityManager, args.Examiner);
        var level = ent.Comp.DiablerieLevel;

        if (level >= 1 && HasComp<VampireComponent>(args.Examiner) || level >= 2)
            args.PushMarkup(Loc.GetString("vampire-diablerie-aura-visible", ("name", name)));

        if (level < 2)
            return;

        var clothes = Inventory.GetSlotEnumerator(ent.Owner, SlotFlags.WITHOUT_POCKET);
        while (clothes.NextItem(out var cloth, out _))
        {
            if (TryComp<IdentityBlockerComponent>(cloth, out var blocker) && blocker.Enabled
                && blocker.Coverage.HasFlag(IdentityBlockerCoverage.EYES))
                return;
        }

        args.PushMarkup(Loc.GetString("vampire-diablerie-eyes-glow-examined", ("name", name)));
    }

    private bool CanStartDiablerie(Entity<VampireComponent> vampire, Entity<VampireComponent> target, out string? reason)
    {
        reason = null;

        if (vampire.Comp.Class == null)
        {
            reason = Loc.GetString("vampire-diablerie-no-class");
            return false;
        }

        if (target.Comp.Class == null)
        {
            reason = Loc.GetString("vampire-diablerie-target-no-class");
            return false;
        }

        if (!MobState.IsIncapacitated(target))
        {
            reason = Loc.GetString("vampire-diablerie-target-conscious");
            return false;
        }

        return true;
    }

    private void DiablerieBite(Entity<VampireComponent> vampire, VampireBiteComponent bite, Entity<VampireComponent> target)
    {
        var drained = FixedPoint2.Min(target.Comp.Blood, bite.Blood * 2);
        SetBlood(target, target.Comp.Blood - drained);
        AddBlood(vampire, drained);

        if (target.Comp.Blood > 0)
        {
            Popup.PopupEntity(Loc.GetString("vampire-diablerie-draining", ("target", Identity.Name(target, EntityManager))), vampire, vampire);
            Popup.PopupEntity(Loc.GetString("vampire-diablerie-target-draining"), target, target);
            return;
        }

        CompleteDiablerie(vampire, target);
    }

    private void CompleteDiablerie(Entity<VampireComponent> vampire, Entity<VampireComponent> target)
    {
        var targetName = Identity.Name(target, EntityManager);
        Popup.PopupCoordinates(Loc.GetString("vampire-diablerie-dust", ("target", targetName)),
            Transform(target).Coordinates, PopupType.Large);

        AdminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(vampire):user} performed diablerie on {ToPrettyString(target):target}");

        var diablerie = EnsureComp<VampireDiablerieComponent>(vampire);
        IncreaseDiablerieLevel((vampire, diablerie), vampire.Comp);

        SpawnAtPosition(diablerie.Remains, Transform(target).Coordinates);
        foreach (var item in Inventory.GetHandOrInventoryEntities(target.Owner).ToList())
            TransformSys.DropNextTo(item, target.Owner);

        QueueDel(target);
    }

    private void IncreaseDiablerieLevel(Entity<VampireDiablerieComponent> ent, VampireComponent vampire)
    {
        if (ent.Comp.DiablerieLevel >= ent.Comp.MaxDiablerieLevel)
            return;

        ent.Comp.DiablerieLevel++;
        Dirty(ent);

        switch (ent.Comp.DiablerieLevel)
        {
            case 1:
                if (TryGetVampireAction<VampireRejuvenateActionEvent>(vampire, out var rejuvenate))
                    Charges.SetMaxCharges(rejuvenate, 2);
                Popup.PopupEntity(Loc.GetString("vampire-diablerie-level-one"), ent, ent, PopupType.Medium);
                break;
            case 2:
                if (TryGetVampireAction<VampireGlareActionEvent>(vampire, out var glare))
                    Charges.SetMaxCharges(glare, 3);
                Popup.PopupEntity(Loc.GetString("vampire-diablerie-level-two"), ent, ent, PopupType.Medium);
                break;
            case 3:
                Chat.DispatchGlobalAnnouncement(Loc.GetString("vampire-ascended-announcement", ("name", Name(ent))), colorOverride: Color.Red);
                AdminLog.Add(LogType.Action, LogImpact.Extreme, $"{ToPrettyString(ent):user} has ascended through diablerie");
                Popup.PopupEntity(Loc.GetString("vampire-diablerie-level-three"), ent, ent, PopupType.Large);
                break;
            case 4:
                Popup.PopupEntity(Loc.GetString("vampire-diablerie-level-four"), ent, ent, PopupType.Large);
                break;
        }

        if (ent.Comp.LevelActions.TryGetValue(ent.Comp.DiablerieLevel, out var levelActions))
        {
            foreach (var proto in levelActions)
            {
                if (Actions.AddAction(ent.Owner, proto) is { } action)
                    ent.Comp.ActionEntities.Add(action);
            }

            Dirty(ent);
        }

        ApplyCooldownReduction((ent.Owner, vampire), ent.Comp.DiablerieLevel);
    }

    private void OnSacramentInitiation(Entity<VampireComponent> ent, ref VampireSacramentInitiationActionEvent args)
    {
        if (args.Handled || args.Target == ent.Owner)
            return;

        var target = args.Target;
        if (!MobState.IsDead(target)
            || !HasComp<HumanoidProfileComponent>(target)
            || HasComp<VampireComponent>(target)
            || HasComp<MindShieldComponent>(target)
            || HasComp<BibleUserComponent>(target))
        {
            Popup.PopupEntity(Loc.GetString("vampire-initiation-failed"), ent, ent, PopupType.SmallCaution);
            return;
        }

        args.Handled = true;

        if (Net.IsClient)
            return;

        _rejuvenate.PerformRejuvenate(target);
        EnsureComp<VampireInferiorComponent>(target);
        OnInferiorVampireCreated((target, EnsureComp<VampireComponent>(target)));
    }

    protected virtual void OnInferiorVampireCreated(Entity<VampireComponent> target)
    {
    }
}
