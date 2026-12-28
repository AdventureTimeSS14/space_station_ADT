// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.ADT.Chaplain.Components;
using Content.Shared.ADT.HolyDamage;
using Content.Shared.ADT.Mindshield;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Eye;
using Content.Shared.IdentityManagement;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem
{
    private bool _sharingDamage;

    private void InitializeThralls()
    {
        SubscribeLocalEvent<ThrallOwnerComponent, DamageModifyEvent>(OnOwnerDamaged);
        SubscribeLocalEvent<ThrallComponent, DamageModifyEvent>(OnThrallDamaged);
        SubscribeLocalEvent<ThrallComponent, ADTMindShieldRefreshedEvent>(OnMindShieldRefreshed);
        SubscribeLocalEvent<ThrallComponent, ComponentShutdown>(OnThrallShutdown);
        SubscribeLocalEvent<ThrallOwnerComponent, MapInitEvent>(OnThrallOwnerMapInit);
        SubscribeLocalEvent<ThrallOwnerComponent, ComponentShutdown>(OnThrallOwnerShutdown);
        SubscribeLocalEvent<VampireComponent, GetVisMaskEvent>(OnVampireGetVisMask);
        SubscribeLocalEvent<ThrallComponent, GetVisMaskEvent>(OnThrallGetVisMask);
    }

    private void OnVampireGetVisMask(Entity<VampireComponent> ent, ref GetVisMaskEvent args)
    {
        if (ent.Comp.LifeStage <= ComponentLifeStage.Running)
            args.VisibilityMask |= (int) VisibilityFlags.VampireShadow;
    }

    private void OnThrallGetVisMask(Entity<ThrallComponent> ent, ref GetVisMaskEvent args)
    {
        if (ent.Comp.LifeStage <= ComponentLifeStage.Running)
            args.VisibilityMask |= (int) VisibilityFlags.VampireShadow;
    }

    private void OnThrallOwnerMapInit(Entity<ThrallOwnerComponent> ent, ref MapInitEvent args)
    {
        if (Net.IsClient)
            return;

        Language.AddSpokenLanguage(ent, ent.Comp.CollectiveMind);
    }

    private void OnThrallOwnerShutdown(Entity<ThrallOwnerComponent> ent, ref ComponentShutdown args)
    {
        if (Net.IsClient || TerminatingOrDeleted(ent))
            return;

        Language.RemoveLanguage(ent, ent.Comp.CollectiveMind);
    }

    private void OnThrallShutdown(Entity<ThrallComponent> ent, ref ComponentShutdown args)
    {
        if (Net.IsClient)
            return;

        if (ent.Comp.CollectiveMind is { } collectiveMind && !TerminatingOrDeleted(ent))
            Language.RemoveLanguage(ent, collectiveMind);

        if (ent.Comp.VampireOwner is { } vampire && TryComp<ThrallOwnerComponent>(vampire, out var owner) && TryRemoveThrall(owner, ent))
            Dirty(vampire, owner);

        if (TerminatingOrDeleted(ent))
            return;

        Eye.RefreshVisibilityMask(ent.Owner);
        OnThrallFreed(ent);
    }

    protected virtual void OnThrallFreed(Entity<ThrallComponent> thrall)
    {
    }

    private void OnOwnerDamaged(Entity<ThrallOwnerComponent> ent, ref DamageModifyEvent args)
    {
        if (Net.IsClient || !ent.Comp.DamageSharing)
            return;

        args.Damage = ShareDamage(ent, ent.Owner, args.Damage);
    }

    private void OnThrallDamaged(Entity<ThrallComponent> ent, ref DamageModifyEvent args)
    {
        if (Net.IsClient || ent.Comp.VampireOwner is not { } vampire)
            return;

        if (!TryComp<ThrallOwnerComponent>(vampire, out var owner) || !owner.DamageSharing)
            return;

        args.Damage = ShareDamage((vampire, owner), ent.Owner, args.Damage);
    }

    private DamageSpecifier ShareDamage(Entity<ThrallOwnerComponent> owner, EntityUid damaged, DamageSpecifier damage)
    {
        if (_sharingDamage || damage.GetTotal() <= 0)
            return damage;

        var participants = GetAliveThralls(owner.Comp);
        participants.Add(owner.Owner);
        if (participants.Count <= 1 || !participants.Contains(damaged))
            return damage;

        var shared = damage / participants.Count;

        _sharingDamage = true;
        try
        {
            foreach (var participant in participants)
            {
                if (participant != damaged && HasComp<DamageableComponent>(participant))
                    Damage.TryChangeDamage(participant, shared, true, false);
            }
        }
        finally
        {
            _sharingDamage = false;
        }

        return shared;
    }

    private void OnMindShieldRefreshed(Entity<ThrallComponent> ent, ref ADTMindShieldRefreshedEvent args)
    {
        if (Net.IsClient || !args.IsMindshielded || ent.Comp.VampireOwner is not { } vampire)
            return;

        if (TryComp<ThrallOwnerComponent>(vampire, out var owner) && TryRemoveThrall(owner, ent))
            Dirty(vampire, owner);

        RemComp<ThrallComponent>(ent);
        RemComp<HolyAffectedComponent>(ent);
        RemComp<HolySuppressionComponent>(ent);
        RemComp<UnholyFervorComponent>(ent);

        if (ent.Comp.Cursed)
            EnsureComp<ADTCursedComponent>(ent);

        Stun.TryUpdateParalyzeDuration(ent, TimeSpan.FromSeconds(4));
        Popup.PopupEntity(Loc.GetString("thrall-break-control", ("name", Identity.Entity(ent, EntityManager))), ent);
    }
}
