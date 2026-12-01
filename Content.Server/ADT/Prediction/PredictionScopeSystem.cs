using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Prediction;
using Content.Shared.Chemistry.Components;
using Content.Shared.Fluids.Components;
using Content.Shared.Metabolism;
using Robust.Server.GameStates;
using Robust.Shared.Configuration;
using Robust.Shared.GameStates;

namespace Content.Server.ADT.Prediction;

public sealed partial class PredictionScopeSystem : SharedPredictionScopeSystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private PvsOverrideSystem _pvsOverride = default!;

    private bool _gate;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, ADTCCVars.PredictionScopeNetGate, value => _gate = value, true);

        SubscribeLocalEvent<MetabolizerComponent, ComponentGetStateAttemptEvent>(OnGetStateAttempt);
        SubscribeLocalEvent<SolutionRegenerationComponent, ComponentGetStateAttemptEvent>(OnGetStateAttempt);
        SubscribeLocalEvent<SolutionPurgeComponent, ComponentGetStateAttemptEvent>(OnGetStateAttempt);
        SubscribeLocalEvent<DrainComponent, ComponentGetStateAttemptEvent>(OnGetStateAttempt);

        _pvsOverride.KeepHiddenComponentPresence<MetabolizerComponent>();
        _pvsOverride.KeepHiddenComponentPresence<SolutionRegenerationComponent>();
        _pvsOverride.KeepHiddenComponentPresence<SolutionPurgeComponent>();
        _pvsOverride.KeepHiddenComponentPresence<DrainComponent>();
    }

    private void OnGetStateAttempt<T>(Entity<T> ent, ref ComponentGetStateAttemptEvent args) where T : IComponent
    {
        if (!_gate || args.Cancelled || args.Player == null)
            return;

        if (args.Player.AttachedEntity is not { } attached || !IsOwnedBy(ent, attached))
            args.Cancelled = true;
    }
}
