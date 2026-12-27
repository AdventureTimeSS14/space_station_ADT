using Content.Shared.ADT.Shuttles.Components;
using Content.Shared.Ghost.Components;
using Microsoft.Extensions.ObjectPool;
using Robust.Server.GameObjects;
using Robust.Shared.Player;

namespace Content.Server.ADT.Shuttles.Systems;

public sealed partial class ADTGridCloakSystem
{
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private SharedEyeSystem _eye = default!;

    private readonly List<EntityUid> _leaving = new();

    private void InitializeViewers()
    {
        SubscribeLocalEvent<PlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<ViewSubscriberAddedEvent>(OnViewSubscriberAdded);
        SubscribeLocalEvent<GetVisMaskEvent>(OnGetVisMask);

        SubscribeLocalEvent<ADTGridCloakViewerComponent, ComponentStartup>(OnViewerStartup);
        SubscribeLocalEvent<ADTGridCloakViewerComponent, ComponentRemove>(OnViewerRemove);
        SubscribeLocalEvent<ADTGridCloakViewerComponent, MetaFlagRemoveAttemptEvent>(OnViewerFlagRemoveAttempt);
        SubscribeLocalEvent<ADTGridCloakViewerComponent, GridUidChangedEvent>(OnViewerGridChanged);
    }

    public void RemoveHiddenGrids(
        ICommonSession session,
        Dictionary<NetEntity, HashSet<Vector2i>> chunks,
        ObjectPool<HashSet<Vector2i>> pool)
    {
        if (_hiddenGrids.Count == 0 || CanSeeHidden(session))
            return;

        foreach (var grid in _hiddenGrids)
        {
            if (!chunks.Remove(GetNetEntity(grid), out var indices))
                continue;

            indices.Clear();
            pool.Return(indices);
        }
    }

    private bool CanSeeHidden(ICommonSession session)
    {
        if (session.AttachedEntity is { } attached && HasCloakMask(attached))
            return true;

        foreach (var view in session.ViewSubscriptions)
        {
            if (HasCloakMask(view))
                return true;
        }

        return false;
    }

    private bool HasCloakMask(EntityUid uid)
    {
        return TryComp<EyeComponent>(uid, out var eye) && (eye.VisibilityMask & CloakMask) != 0;
    }

    private void OnPlayerAttached(PlayerAttachedEvent args)
    {
        AddViewer(args.Entity);
    }

    private void OnViewSubscriberAdded(ViewSubscriberAddedEvent args)
    {
        AddViewer(args.View);
    }

    private void OnGetVisMask(ref GetVisMaskEvent args)
    {
        if (IsGhost(args.Entity) ||
            TryComp<ADTGridCloakViewerComponent>(args.Entity, out var viewer) && viewer.CanSee)
        {
            args.VisibilityMask |= CloakMask;
        }
    }

    private bool IsGhost(EntityUid uid)
    {
        return TryComp<GhostComponent>(uid, out var ghost) && ghost.LifeStage <= ComponentLifeStage.Running;
    }

    private void OnViewerStartup(Entity<ADTGridCloakViewerComponent> ent, ref ComponentStartup args)
    {
        _meta.AddFlag(ent, MetaDataFlags.ExtraTransformEvents);
    }

    private void OnViewerRemove(Entity<ADTGridCloakViewerComponent> ent, ref ComponentRemove args)
    {
        _meta.RemoveFlag(ent, MetaDataFlags.ExtraTransformEvents);
    }

    private void OnViewerFlagRemoveAttempt(Entity<ADTGridCloakViewerComponent> ent, ref MetaFlagRemoveAttemptEvent args)
    {
        if (ent.Comp.LifeStage <= ComponentLifeStage.Running)
            args.ToRemove &= ~MetaDataFlags.ExtraTransformEvents;
    }

    private void OnViewerGridChanged(Entity<ADTGridCloakViewerComponent> ent, ref GridUidChangedEvent args)
    {
        if (ent.Comp.Aboard && ent.Comp.Grid != args.NewGrid)
            LeaveCloak(ent);

        if (TryGetEnteredCloak(args.NewGrid, out var cloak))
            EnterCloak(ent, cloak, cloak.Comp.Phase == ADTGridCloakPhase.Cloaking);
    }

    private void AddViewer(EntityUid uid)
    {
        if (TerminatingOrDeleted(uid) || !HasComp<EyeComponent>(uid) || IsGhost(uid))
            return;

        var viewer = EnsureComp<ADTGridCloakViewerComponent>(uid);

        if (TryGetEnteredCloak(Transform(uid).GridUid, out var cloak))
        {
            EnterCloak((uid, viewer), cloak, true);
            return;
        }

        ResetViewer((uid, viewer));
    }

    private void AddCurrentViewers(Entity<ADTGridCloakComponent> grid)
    {
        var query = AllEntityQuery<ADTGridCloakViewerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var viewer, out var xform))
        {
            if (xform.GridUid == grid.Owner)
                EnterCloak((uid, viewer), grid, true);
        }
    }

    private bool TryGetEnteredCloak(EntityUid? grid, out Entity<ADTGridCloakComponent> cloak)
    {
        cloak = default;

        if (grid is not { } uid ||
            !TryComp<ADTGridCloakComponent>(uid, out var comp) ||
            comp.Phase is not (ADTGridCloakPhase.Cloaking or ADTGridCloakPhase.Cloaked))
        {
            return false;
        }

        cloak = (uid, comp);
        return true;
    }

    private void EnterCloak(Entity<ADTGridCloakViewerComponent> viewer, Entity<ADTGridCloakComponent> cloak, bool instant)
    {
        var revealed = 0f;

        if (instant)
            revealed = 1f;
        else if (viewer.Comp.Grid == cloak.Owner)
            revealed = GetViewerVisibility(viewer.Comp, cloak.Comp);

        var elapsed = revealed > 0f
            ? cloak.Comp.RevealDelay + cloak.Comp.RevealTime * revealed
            : 0f;

        viewer.Comp.Grid = cloak;
        viewer.Comp.Aboard = true;
        viewer.Comp.StateStart = Timing.CurTime - TimeSpan.FromSeconds(elapsed);
        Dirty(viewer);

        if (!instant)
        {
            StreamToBoarder(viewer, cloak);
            return;
        }

        ClearStream(viewer);
        SetCanSee(viewer, true);
    }

    private void LeaveCloak(Entity<ADTGridCloakViewerComponent> viewer)
    {
        if (!TryComp<ADTGridCloakComponent>(viewer.Comp.Grid, out var cloak))
        {
            ResetViewer(viewer);
            return;
        }

        var hidden = 1f - GetViewerVisibility(viewer.Comp, cloak);

        viewer.Comp.Aboard = false;
        viewer.Comp.StateStart = Timing.CurTime - TimeSpan.FromSeconds(cloak.ConcealTime * hidden);
        Dirty(viewer);

        if (cloak.Phase == ADTGridCloakPhase.Decloaking)
            return;

        _streaming.Remove(viewer);

        if (!_leaving.Contains(viewer))
            _leaving.Add(viewer);
    }

    private void UpdateLeaving()
    {
        for (var i = _leaving.Count - 1; i >= 0; i--)
        {
            var uid = _leaving[i];
            if (!TryComp<ADTGridCloakViewerComponent>(uid, out var viewer) ||
                viewer.Aboard ||
                !TryComp<ADTGridCloakComponent>(viewer.Grid, out var cloak) ||
                cloak.Phase == ADTGridCloakPhase.Decloaking)
            {
                _leaving.RemoveAt(i);
                continue;
            }

            if (GetElapsed(viewer.StateStart) < cloak.ConcealTime)
                continue;

            _leaving.RemoveAt(i);
            ClearStream((uid, viewer));
            SetCanSee((uid, viewer), false);
        }
    }

    private void ClearViewers(EntityUid grid)
    {
        var query = AllEntityQuery<ADTGridCloakViewerComponent>();
        while (query.MoveNext(out var uid, out var viewer))
        {
            if (viewer.Grid == grid)
                ResetViewer((uid, viewer));
            else if (viewer.StreamGrid == grid)
                ClearStream((uid, viewer));
        }
    }

    private void ResetViewer(Entity<ADTGridCloakViewerComponent> viewer)
    {
        ClearStream(viewer);
        SetCanSee(viewer, false);

        if (viewer.Comp.Grid == null && !viewer.Comp.Aboard)
            return;

        viewer.Comp.Grid = null;
        viewer.Comp.Aboard = false;
        Dirty(viewer);
    }

    private void SetCanSee(Entity<ADTGridCloakViewerComponent> viewer, bool canSee)
    {
        viewer.Comp.CanSee = canSee;

        if (!TryComp<EyeComponent>(viewer, out var eye))
            return;

        var mask = canSee
            ? eye.VisibilityMask | CloakMask
            : eye.VisibilityMask & ~CloakMask;

        _eye.SetVisibilityMask(viewer, mask, eye);
    }
}
