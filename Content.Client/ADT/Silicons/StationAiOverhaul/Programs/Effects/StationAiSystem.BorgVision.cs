using System.Numerics;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Silicons.StationAi;
using Robust.Client.Player;
using Robust.Shared.GameStates;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;

namespace Content.Client.Silicons.StationAi;

public sealed partial class StationAiSystem
{
    internal bool BorgTelemetry { get; private set; }

    internal bool IsBorgVisible(EntityUid observer, TransformComponent target, Vector2 position)
    {
        if (target.GridUid is not { } grid || Transform(observer).GridUid != grid)
            return false;

        if (_overlay?.CameraTiles(grid, position) is { } tiles && GetVisionNetwork(observer) == null &&
            TryComp<MapGridComponent>(grid, out var map))
            return CanUseCameras(observer) && tiles.Contains(Maps.LocalToTile(grid, map, target.Coordinates));

        return IsOnCamera(observer, target.Coordinates);
    }

    private void InitializeAdtBorgVision()
    {
        SubscribeLocalEvent<StationAiBorgProgramsComponent, LocalPlayerAttachedEvent>(OnBorgVisionChanged);
        SubscribeLocalEvent<StationAiBorgProgramsComponent, LocalPlayerDetachedEvent>(OnBorgVisionDetached);
        SubscribeLocalEvent<StationAiBorgProgramsComponent, ComponentStartup>(OnBorgVisionChanged);
        SubscribeLocalEvent<StationAiBorgProgramsComponent, ComponentShutdown>(OnBorgVisionShutdown);
        SubscribeLocalEvent<StationAiBorgProgramsComponent, AfterAutoHandleStateEvent>(OnBorgVisionChanged);
    }

    private void OnBorgVisionChanged<T>(Entity<StationAiBorgProgramsComponent> ent, ref T args) =>
        UpdateBorgVision(ent, ent.Comp);

    private void OnBorgVisionDetached(Entity<StationAiBorgProgramsComponent> ent, ref LocalPlayerDetachedEvent args)
    {
        BorgTelemetry = false;
        RemoveOverlay();
    }

    private void OnBorgVisionShutdown(Entity<StationAiBorgProgramsComponent> ent, ref ComponentShutdown args) =>
        UpdateBorgVision(ent, null);

    private void UpdateBorgVision(EntityUid uid, StationAiBorgProgramsComponent? programs)
    {
        if (_player.LocalEntity != uid)
            return;

        BorgTelemetry = programs?.Modifier(AiModifier.BorgTelemetry) > 0;
        if (HasComp<StationAiOverlayComponent>(uid))
            AddOverlay();
        else
            SetBorgOverlay(programs);
    }

    private void RestoreBorgVision(EntityUid uid) => SetBorgOverlay(CompOrNull<StationAiBorgProgramsComponent>(uid));

    private void SetBorgOverlay(StationAiBorgProgramsComponent? programs)
    {
        if (programs?.Modifier(AiModifier.BorgVision) > 0)
            SetAdtOverlay(borgMode: true);
        else
            RemoveOverlay();
    }

    private void SetAdtOverlay(bool borgMode)
    {
        if (_overlay?.BorgMode == borgMode)
            return;

        RemoveOverlay();
        var overlay = new StationAiOverlay(borgMode);
        if (_overlayMgr.AddOverlay(overlay))
            _overlay = overlay;
        else
            overlay.Dispose();
    }
}
