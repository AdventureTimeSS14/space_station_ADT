using Content.Shared.ADT.Segmented.Components;
using Robust.Server.GameStates;
using Robust.Server.Player;
using Robust.Shared.Enums;
using Robust.Shared.Player;

namespace Content.Server.ADT.SpaceWhale;

public sealed partial class ADTSpaceWhaleSystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private PvsOverrideSystem _pvs = default!;

    private readonly HashSet<EntityUid> _body = new();

    private void UpdateWatchers(Entity<ADTSpaceWhaleComponent, ADTSegmentedComponent> ent, TransformComponent xform)
    {
        var (uid, whale, segmented) = ent;

        if (_timing.CurTime < whale.NextWatch)
            return;

        whale.NextWatch = _timing.CurTime + whale.WatchInterval;

        _body.Clear();
        _body.Add(uid);

        foreach (var spawned in segmented.Spawned)
        {
            if (spawned is { } segment && !TerminatingOrDeleted(segment))
                _body.Add(segment);
        }

        foreach (var session in _player.Sessions)
        {
            if (session.Status != SessionStatus.InGame || !IsWatching(session, whale, xform))
            {
                StopWatching(whale, session);
                continue;
            }

            if (!whale.Watchers.TryGetValue(session, out var sent))
            {
                sent = new HashSet<EntityUid>();
                whale.Watchers.Add(session, sent);
            }

            sent.IntersectWith(_body);

            foreach (var part in _body)
            {
                if (sent.Add(part))
                    _pvs.AddSessionOverride(part, session);
            }
        }
    }

    private bool IsWatching(ICommonSession session, ADTSpaceWhaleComponent whale, TransformComponent xform)
    {
        return session.AttachedEntity is { } viewer
               && Transform(viewer).MapUid == xform.MapUid
               && (_transform.GetWorldPosition(viewer) - xform.LocalPosition).Length() <= whale.WatchRange;
    }

    private void StopWatching(ADTSpaceWhaleComponent whale, ICommonSession session)
    {
        if (!whale.Watchers.Remove(session, out var sent))
            return;

        foreach (var part in sent)
        {
            if (!TerminatingOrDeleted(part))
                _pvs.RemoveSessionOverride(part, session);
        }
    }
}
