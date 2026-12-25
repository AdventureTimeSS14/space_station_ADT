using Content.Server.ADT.Salvage.Systems;
using Content.Shared.ADT.Drake;
using Content.Shared.ADT.Drake.Loot;
using Content.Shared.ADT.Salvage;
using Content.Shared.ADT.Salvage.Components;
using Content.Shared.CombatMode;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Map;

namespace Content.Server.ADT.Drake.Loot;

public sealed class ADTLesserDrakeSystem : EntitySystem
{
    [Dependency] private ADTDrakeAttacksSystem _attacks = default!;
    [Dependency] private ADTDrakeSwoopSystem _swoop = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private MegafaunaSystem _megafauna = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedCombatModeSystem _combatMode = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTDrakeComponent, ADTShapeshiftRevertAttemptEvent>(OnShapeshiftRevertAttempt);
        SubscribeLocalEvent<ADTDrakeComponent, ADTLesserDrakeFireConeActionEvent>(OnFireCone);
        SubscribeLocalEvent<ADTDrakeComponent, ADTLesserDrakeSwoopActionEvent>(OnSwoop);
    }

    private void OnShapeshiftRevertAttempt(Entity<ADTDrakeComponent> ent, ref ADTShapeshiftRevertAttemptEvent args)
    {
        if (_swoop.IsSwooping(ent))
            args.Cancelled = true;
    }

    private void OnFireCone(Entity<ADTDrakeComponent> ent, ref ADTLesserDrakeFireConeActionEvent args)
    {
        if (args.Handled || _mobState.IsDead(ent) || _swoop.IsSwooping(ent))
            return;

        if (!_combatMode.IsInCombatMode(ent))
            return;

        if (!TryComp<ADTMegafaunaAIComponent>(ent, out var ai) || !_megafauna.IsRangedReady((ent.Owner, ai)))
            return;

        args.Handled = true;

        _megafauna.SetRangedCooldown((ent.Owner, ai), ent.Comp.RangedCooldown);
        _attacks.FireConeAt(ent, _transform.ToMapCoordinates(args.Target));
    }

    private void OnSwoop(Entity<ADTDrakeComponent> ent, ref ADTLesserDrakeSwoopActionEvent args)
    {
        if (args.Handled || _mobState.IsDead(ent) || _swoop.IsSwooping(ent))
            return;

        if (!_combatMode.IsInCombatMode(ent))
            return;

        var target = FindMob(ent, args.Target) ?? Spawn(args.TargetMarker, args.Target);
        if (TryComp<ADTMegafaunaAIComponent>(ent, out var ai))
            ai.ManualTarget = target;

        if (!_swoop.TrySwoop(ent, target, false, args.Recovery, ADTDrakeSwoopFollowUp.LavaPools))
            return;

        args.Handled = true;
    }

    private EntityUid? FindMob(EntityUid drake, EntityCoordinates coords)
    {
        _mobs.Clear();
        _lookup.GetEntitiesInRange(_transform.ToMapCoordinates(coords), 0.5f, _mobs);

        foreach (var mob in _mobs)
        {
            if (mob.Owner != drake)
                return mob.Owner;
        }

        return null;
    }
}
