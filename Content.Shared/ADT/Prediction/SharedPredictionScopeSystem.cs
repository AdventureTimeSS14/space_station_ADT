using Content.Shared.Movement.Components;

namespace Content.Shared.ADT.Prediction;

public abstract partial class SharedPredictionScopeSystem : EntitySystem
{
    private const int MaxOwnershipDepth = 32;

    private EntityQuery<TransformComponent> _xformQuery;
    private EntityQuery<RelayInputMoverComponent> _relayQuery;

    public override void Initialize()
    {
        base.Initialize();

        _xformQuery = GetEntityQuery<TransformComponent>();
        _relayQuery = GetEntityQuery<RelayInputMoverComponent>();
    }

    protected virtual List<EntityUid>? ScopeMembers() => null;

    public virtual bool SkipStale(ref TimeSpan next, TimeSpan interval) => false;

    public PredictedQueryEnumerator<T> Query<T>() where T : IComponent
        => new(ScopeMembers(), EntityManager);

    public PredictedQueryEnumerator<T1, T2> Query<T1, T2>() where T1 : IComponent where T2 : IComponent
        => new(ScopeMembers(), EntityManager);

    public PredictedQueryEnumerator<T1, T2, T3> Query<T1, T2, T3>()
        where T1 : IComponent where T2 : IComponent where T3 : IComponent
        => new(ScopeMembers(), EntityManager);

    public void CollectScope(EntityUid root, List<EntityUid> into, HashSet<EntityUid> seen)
    {
        AddRecursive(root, into, seen);

        if (!_relayQuery.TryComp(root, out var relay))
            return;

        var target = relay.RelayEntity;
        if (target.IsValid())
            AddRecursive(target, into, seen);
    }

    public bool IsOwnedBy(EntityUid uid, EntityUid owner)
    {
        var relay = _relayQuery.TryComp(owner, out var relayComp) ? relayComp.RelayEntity : EntityUid.Invalid;
        var current = uid;

        for (var depth = 0; depth < MaxOwnershipDepth && current.IsValid(); depth++)
        {
            if (current == owner || current == relay)
                return true;

            if (!_xformQuery.TryComp(current, out var xform))
                return false;

            current = xform.ParentUid;
        }

        return false;
    }

    private void AddRecursive(EntityUid uid, List<EntityUid> into, HashSet<EntityUid> seen)
    {
        if (!_xformQuery.TryComp(uid, out var xform) || !seen.Add(uid))
            return;

        into.Add(uid);

        var children = xform.ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            AddRecursive(child, into, seen);
        }
    }
}
