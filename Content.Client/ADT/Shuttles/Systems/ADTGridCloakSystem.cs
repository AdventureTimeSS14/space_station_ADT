using System.Numerics;
using Content.Client.ADT.Shuttles.Overlays;
using Content.Shared.ADT.Shuttles.Components;
using Content.Shared.ADT.Shuttles.Systems;
using Content.Shared.ADT.ThermalVision;
using Content.Shared.Ghost.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Graphics;
using Robust.Shared.Map.Components;

namespace Content.Client.ADT.Shuttles.Systems;

public sealed partial class ADTGridCloakSystem : SharedADTGridCloakSystem
{
    public const float FullCoverRadius = -100f;

    private const float SettleTime = 1f;
    private const float ViewerRadius = 1.3f;
    private const float HiddenRadius = -0.5f;
    private const float WaveMargin = 1.2f;
    private const float WaveMinEdge = 0.3f;
    private const float WaveMaxEdge = 0.8f;
    private const float WaveStrengthScale = 6f;

    private static readonly TimeSpan ThermalCoverLinger = TimeSpan.FromSeconds(2);

    [Dependency] private IEyeManager _eyeManager = default!;
    [Dependency] private IOverlayManager _overlay = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly List<Entity<ADTGridCloakComponent>> _cloaks = new();
    private ADTGridCloakOverlay? _cloakOverlay;
    private TimeSpan _thermalCoverEnd;

    public override void Initialize()
    {
        base.Initialize();

        InitializeOcclusion();

        SubscribeLocalEvent<ADTGridCloakComponent, AfterAutoHandleStateEvent>(OnCloakState);
        SubscribeLocalEvent<ADTGridCloakComponent, ComponentShutdown>(OnCloakShutdown);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _cloaks.Clear();
        _hiddenOccluders.Clear();
        _hiddenLights.Clear();
        UpdateOverlay();
    }

    public void GetCovers(in OverlayDrawArgs args, List<ADTGridCloakCover> covers)
    {
        if (args.Viewport.Eye is not { } eye)
            return;

        foreach (var cloak in _cloaks)
        {
            var xform = Transform(cloak);
            if (xform.MapID != args.MapId || !TryComp<MapGridComponent>(cloak, out var grid))
                continue;

            var bounds = _transform.GetWorldMatrix(xform).TransformBox(grid.LocalAABB);
            if (!bounds.Enlarged(1f).Intersects(args.WorldAABB))
                continue;

            if (TryGetCover(cloak, grid, eye, out var cover))
                covers.Add(cover);
        }
    }

    public void RemoveHiddenGrids(List<Entity<MapGridComponent>> grids, IEye? eye)
    {
        if (_cloaks.Count == 0 || eye == null)
            return;

        foreach (var cloak in _cloaks)
        {
            for (var i = grids.Count - 1; i >= 0; i--)
            {
                if (grids[i].Owner != cloak.Owner)
                    continue;

                if (TryGetCover(cloak, grids[i].Comp, eye, out var cover) && cover.Radius <= FullCoverRadius)
                    grids.RemoveAt(i);

                break;
            }
        }
    }

    private void OnCloakState(Entity<ADTGridCloakComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        RemoveCloak(ent);

        if (ent.Comp.Phase != ADTGridCloakPhase.None)
            _cloaks.Add(ent);

        UpdateOverlay();
    }

    private void OnCloakShutdown(Entity<ADTGridCloakComponent> ent, ref ComponentShutdown args)
    {
        RemoveCloak(ent);
        UpdateOverlay();
    }

    private void RemoveCloak(EntityUid uid)
    {
        for (var i = _cloaks.Count - 1; i >= 0; i--)
        {
            if (_cloaks[i].Owner == uid)
                _cloaks.RemoveAt(i);
        }
    }

    private void UpdateOverlay()
    {
        if (_cloaks.Count > 0)
        {
            if (_cloakOverlay != null)
                return;

            _cloakOverlay = new ADTGridCloakOverlay();
            _overlay.AddOverlay(_cloakOverlay);
            return;
        }

        if (_cloakOverlay == null)
            return;

        _overlay.RemoveOverlay(_cloakOverlay);
        _cloakOverlay.Dispose();
        _cloakOverlay = null;
    }

    private bool TryGetCover(
        Entity<ADTGridCloakComponent> cloak,
        MapGridComponent grid,
        IEye eye,
        out ADTGridCloakCover cover)
    {
        cover = new ADTGridCloakCover(cloak, Vector2.Zero, FullCoverRadius, 0f, 0f, false);

        if (eye != _eyeManager.CurrentEye)
        {
            if (_map.TryFindGridAt(eye.Position, out var viewedGrid, out _) && viewedGrid == cloak.Owner)
                return false;

            return true;
        }

        if (_player.LocalEntity is { } player)
        {
            if (TryComp<ADTGridCloakViewerComponent>(player, out var viewer) &&
                viewer.Grid == cloak.Owner &&
                (viewer.Aboard || cloak.Comp.Phase != ADTGridCloakPhase.Decloaking))
            {
                return TryGetViewerCover(cloak, grid, player, viewer, ref cover);
            }

            if (CanSeeCloaked(player))
                return false;
        }

        return TryGetPhaseCover(cloak, grid, ref cover);
    }

    private bool TryGetViewerCover(
        Entity<ADTGridCloakComponent> cloak,
        MapGridComponent grid,
        EntityUid player,
        ADTGridCloakViewerComponent viewer,
        ref ADTGridCloakCover cover)
    {
        var visibility = GetViewerVisibility(viewer, cloak.Comp);

        if (viewer.Aboard && visibility >= 1f)
            return false;

        if (!viewer.Aboard && visibility <= 0f)
        {
            var settled = GetElapsed(viewer.StateStart) >= cloak.Comp.ConcealTime + SettleTime;
            cover = cover with { AboveEntities = !settled || HasThermalVision() };
            return true;
        }

        var position = _transform.GetWorldPosition(player);
        var center = Vector2.Transform(position, _transform.GetInvWorldMatrix(cloak.Owner));
        var minimum = viewer.Aboard ? ViewerRadius : HiddenRadius;
        cover = GetWaveCover(cloak, grid, center, minimum, visibility);
        return true;
    }

    private bool TryGetPhaseCover(
        Entity<ADTGridCloakComponent> cloak,
        MapGridComponent grid,
        ref ADTGridCloakCover cover)
    {
        if (cloak.Comp.Phase == ADTGridCloakPhase.Cloaked)
        {
            var settled = GetElapsed(cloak.Comp.PhaseStart) >= SettleTime;
            cover = cover with { AboveEntities = !settled || HasThermalVision() };
            return true;
        }

        var visibility = GetPhaseVisibility(cloak.Comp);
        if (visibility >= 1f)
            return false;

        if (visibility <= 0f)
        {
            cover = cover with { AboveEntities = true };
            return true;
        }

        cover = GetWaveCover(cloak, grid, grid.LocalAABB.Center, HiddenRadius, visibility);
        return true;
    }

    private static ADTGridCloakCover GetWaveCover(
        EntityUid uid,
        MapGridComponent grid,
        Vector2 center,
        float minimum,
        float visibility)
    {
        var box = grid.LocalAABB;
        var farthest = new Vector2(
            MathF.Max(MathF.Abs(center.X - box.Left), MathF.Abs(center.X - box.Right)),
            MathF.Max(MathF.Abs(center.Y - box.Bottom), MathF.Abs(center.Y - box.Top)));
        var radius = MathHelper.Lerp(minimum, farthest.Length() + WaveMargin, visibility);
        var strength = Math.Clamp(visibility * WaveStrengthScale, 0f, 1f);
        var edge = MathHelper.Lerp(WaveMinEdge, WaveMaxEdge, strength);

        return new ADTGridCloakCover(uid, center, radius, edge, strength, true);
    }

    private bool HasThermalVision()
    {
        if (TryComp<ThermalVisionComponent>(_player.LocalEntity, out var thermal) &&
            thermal.State == ThermalVisionState.Full)
        {
            _thermalCoverEnd = Timing.RealTime + ThermalCoverLinger;
        }

        return Timing.RealTime < _thermalCoverEnd;
    }

    private bool CanSeeCloaked(EntityUid player)
    {
        if (IsClientSide(player) || HasComp<GhostComponent>(player))
            return true;

        return TryComp<EyeComponent>(player, out var eye) && (eye.VisibilityMask & CloakMask) != 0;
    }
}

public readonly record struct ADTGridCloakCover(
    EntityUid Grid,
    Vector2 Center,
    float Radius,
    float Edge,
    float Strength,
    bool AboveEntities);
