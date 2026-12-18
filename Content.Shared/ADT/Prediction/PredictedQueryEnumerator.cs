using System.Diagnostics.CodeAnalysis;

namespace Content.Shared.ADT.Prediction;

public struct PredictedQueryEnumerator<T> : IDisposable where T : IComponent
{
    private EntityQueryEnumerator<T> _all;
    private readonly List<EntityUid>? _members;
    private readonly EntityQuery<T> _query;
    private readonly EntityQuery<MetaDataComponent> _metaQuery;
    private int _index;

    public PredictedQueryEnumerator(List<EntityUid>? members, IEntityManager entMan)
    {
        _members = members;
        _index = 0;

        if (members == null)
        {
            _all = entMan.EntityQueryEnumerator<T>();
            _query = default;
            _metaQuery = default;
        }
        else
        {
            _all = default;
            _query = entMan.GetEntityQuery<T>();
            _metaQuery = entMan.GetEntityQuery<MetaDataComponent>();
        }
    }

    public bool MoveNext(out EntityUid uid, [NotNullWhen(true)] out T? comp)
    {
        if (_members == null)
            return _all.MoveNext(out uid, out comp);

        while (_index < _members.Count)
        {
            uid = _members[_index++];

            if (!_metaQuery.TryComp(uid, out var meta) || meta.EntityPaused)
                continue;

            if (_query.TryComp(uid, out comp))
                return true;
        }

        uid = default;
        comp = default;
        return false;
    }

    public void Dispose()
    {
        if (_members == null)
            _all.Dispose();
    }
}

public struct PredictedQueryEnumerator<T1, T2> : IDisposable where T1 : IComponent where T2 : IComponent
{
    private EntityQueryEnumerator<T1, T2> _all;
    private readonly List<EntityUid>? _members;
    private readonly EntityQuery<T1> _query1;
    private readonly EntityQuery<T2> _query2;
    private readonly EntityQuery<MetaDataComponent> _metaQuery;
    private int _index;

    public PredictedQueryEnumerator(List<EntityUid>? members, IEntityManager entMan)
    {
        _members = members;
        _index = 0;

        if (members == null)
        {
            _all = entMan.EntityQueryEnumerator<T1, T2>();
            _query1 = default;
            _query2 = default;
            _metaQuery = default;
        }
        else
        {
            _all = default;
            _query1 = entMan.GetEntityQuery<T1>();
            _query2 = entMan.GetEntityQuery<T2>();
            _metaQuery = entMan.GetEntityQuery<MetaDataComponent>();
        }
    }

    public bool MoveNext(out EntityUid uid, [NotNullWhen(true)] out T1? comp1, [NotNullWhen(true)] out T2? comp2)
    {
        if (_members == null)
            return _all.MoveNext(out uid, out comp1, out comp2);

        while (_index < _members.Count)
        {
            uid = _members[_index++];

            if (!_metaQuery.TryComp(uid, out var meta) || meta.EntityPaused)
                continue;

            if (_query1.TryComp(uid, out comp1) && _query2.TryComp(uid, out comp2))
                return true;
        }

        uid = default;
        comp1 = default;
        comp2 = default;
        return false;
    }

    public void Dispose()
    {
        if (_members == null)
            _all.Dispose();
    }
}

public struct PredictedQueryEnumerator<T1, T2, T3> : IDisposable
    where T1 : IComponent where T2 : IComponent where T3 : IComponent
{
    private EntityQueryEnumerator<T1, T2, T3> _all;
    private readonly List<EntityUid>? _members;
    private readonly EntityQuery<T1> _query1;
    private readonly EntityQuery<T2> _query2;
    private readonly EntityQuery<T3> _query3;
    private readonly EntityQuery<MetaDataComponent> _metaQuery;
    private int _index;

    public PredictedQueryEnumerator(List<EntityUid>? members, IEntityManager entMan)
    {
        _members = members;
        _index = 0;

        if (members == null)
        {
            _all = entMan.EntityQueryEnumerator<T1, T2, T3>();
            _query1 = default;
            _query2 = default;
            _query3 = default;
            _metaQuery = default;
        }
        else
        {
            _all = default;
            _query1 = entMan.GetEntityQuery<T1>();
            _query2 = entMan.GetEntityQuery<T2>();
            _query3 = entMan.GetEntityQuery<T3>();
            _metaQuery = entMan.GetEntityQuery<MetaDataComponent>();
        }
    }

    public bool MoveNext(
        out EntityUid uid,
        [NotNullWhen(true)] out T1? comp1,
        [NotNullWhen(true)] out T2? comp2,
        [NotNullWhen(true)] out T3? comp3)
    {
        if (_members == null)
            return _all.MoveNext(out uid, out comp1, out comp2, out comp3);

        while (_index < _members.Count)
        {
            uid = _members[_index++];

            if (!_metaQuery.TryComp(uid, out var meta) || meta.EntityPaused)
                continue;

            if (_query1.TryComp(uid, out comp1) && _query2.TryComp(uid, out comp2) && _query3.TryComp(uid, out comp3))
                return true;
        }

        uid = default;
        comp1 = default;
        comp2 = default;
        comp3 = default;
        return false;
    }

    public void Dispose()
    {
        if (_members == null)
            _all.Dispose();
    }
}
