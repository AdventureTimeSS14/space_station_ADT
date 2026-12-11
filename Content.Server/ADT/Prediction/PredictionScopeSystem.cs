using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Prediction;
using Content.Shared.Chemistry.Components;
using Content.Shared.Fluids.Components;
using Content.Shared.Metabolism;
using Content.Shared.Movement.Events;
using Robust.Server.GameObjects;
using Robust.Server.GameStates;
using Robust.Shared.Configuration;
using Robust.Shared.GameStates;
using Robust.Shared.Player;

namespace Content.Server.ADT.Prediction;

public sealed partial class PredictionScopeSystem : SharedPredictionScopeSystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private PvsOverrideSystem _pvsOverride = default!;

    private readonly List<EntityUid> _scope = new();
    private readonly HashSet<EntityUid> _seen = new();
    private bool _gate;
    private bool _gateCvar;
    private bool _scopeCvar;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, ADTCCVars.PredictionScopeNetGate, OnGateCvarChanged, true);
        Subs.CVar(_cfg, ADTCCVars.PredictionScope, OnScopeCvarChanged, true);

        SubscribeLocalEvent<MetabolizerComponent, ComponentGetStateAttemptEvent>(OnGetStateAttempt);
        SubscribeLocalEvent<SolutionRegenerationComponent, ComponentGetStateAttemptEvent>(OnGetStateAttempt);
        SubscribeLocalEvent<SolutionPurgeComponent, ComponentGetStateAttemptEvent>(OnGetStateAttempt);
        SubscribeLocalEvent<DrainComponent, ComponentGetStateAttemptEvent>(OnGetStateAttempt);

        SubscribeLocalEvent<MetabolizerComponent, EntParentChangedMessage>(OnParentChanged);
        SubscribeLocalEvent<SolutionRegenerationComponent, EntParentChangedMessage>(OnParentChanged);
        SubscribeLocalEvent<SolutionPurgeComponent, EntParentChangedMessage>(OnParentChanged);
        SubscribeLocalEvent<DrainComponent, EntParentChangedMessage>(OnParentChanged);
        SubscribeLocalEvent<PlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<ActorComponent, EffectiveMoverChangedEvent>(OnEffectiveMoverChanged);

        _pvsOverride.KeepHiddenComponentPresence<MetabolizerComponent>();
        _pvsOverride.KeepHiddenComponentPresence<SolutionRegenerationComponent>();
        _pvsOverride.KeepHiddenComponentPresence<SolutionPurgeComponent>();
        _pvsOverride.KeepHiddenComponentPresence<DrainComponent>();
    }

    private void OnGateCvarChanged(bool value)
    {
        _gateCvar = value;
        UpdateGate();
    }

    private void OnScopeCvarChanged(bool value)
    {
        _scopeCvar = value;
        UpdateGate();
    }

    private void UpdateGate()
    {
        var wasGated = _gate;
        _gate = _gateCvar && _scopeCvar;

        if (wasGated && !_gate)
        {
            DirtyAll<MetabolizerComponent>();
            DirtyAll<SolutionRegenerationComponent>();
            DirtyAll<SolutionPurgeComponent>();
            DirtyAll<DrainComponent>();
        }
    }

    private void DirtyAll<T>() where T : IComponent
    {
        var query = AllEntityQuery<T>();
        while (query.MoveNext(out var uid, out var comp))
        {
            Dirty(uid, comp);
        }
    }

    private void OnParentChanged<T>(Entity<T> ent, ref EntParentChangedMessage args) where T : IComponent
    {
        if (_gate && !TerminatingOrDeleted(ent))
            Dirty(ent);
    }

    private void OnPlayerAttached(PlayerAttachedEvent args)
    {
        DirtyScope(args.Entity);
    }

    private void OnEffectiveMoverChanged(Entity<ActorComponent> ent, ref EffectiveMoverChangedEvent args)
    {
        DirtyScope(ent);
    }

    private void DirtyScope(EntityUid root)
    {
        if (!_gate)
            return;

        _scope.Clear();
        _seen.Clear();
        CollectScope(root, _scope, _seen);

        foreach (var uid in _scope)
        {
            if (TryComp<MetabolizerComponent>(uid, out var metabolizer))
                Dirty(uid, metabolizer);

            if (TryComp<SolutionRegenerationComponent>(uid, out var regeneration))
                Dirty(uid, regeneration);

            if (TryComp<SolutionPurgeComponent>(uid, out var purge))
                Dirty(uid, purge);

            if (TryComp<DrainComponent>(uid, out var drain))
                Dirty(uid, drain);
        }
    }

    private void OnGetStateAttempt<T>(Entity<T> ent, ref ComponentGetStateAttemptEvent args) where T : IComponent
    {
        if (!_gate || args.Cancelled || args.Player == null)
            return;

        if (args.Player.AttachedEntity is not { } attached || !IsOwnedBy(ent, attached))
            args.Cancelled = true;
    }
}
