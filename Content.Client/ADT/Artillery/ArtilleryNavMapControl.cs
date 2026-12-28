// SPDX-License-Identifier: MIT
// Copyright (c) 2026 AdventureTimeSS14

using System.Numerics;
using Content.Client.Pinpointer.UI;
using Content.Shared.Pinpointer;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Client.ADT.Artillery;

public sealed partial class ArtilleryNavMapControl : NavMapControl
{
    private readonly SharedTransformSystem _transform;
    private readonly Texture _targetTexture;

    private bool _selecting;
    private bool _dragged;
    private Vector2 _pressPosition;

    protected override Vector2 MidPointVector => PixelSize / 2f;
    protected override int MidPoint => Math.Max(1, (int) (Math.Min(PixelWidth, PixelHeight) / 2f));
    protected override int ScaledMinimapRadius => Math.Max(1, MidPoint - (int) (MinimapMargin * UIScale));

    public event Action<MapCoordinates>? TargetSelected;

    public MapCoordinates? Target { get; set; }

    public ArtilleryNavMapControl()
    {
        _transform = EntManager.System<SharedTransformSystem>();
        _targetTexture = IoCManager.Resolve<IResourceCache>()
            .GetResource<TextureResource>("/Textures/ADT/Interface/BSA/target.png").Texture;

        WorldMinRange = 8f;
        WorldMaxRange = 1024f;
        WorldRange = 128f;
        ActualRadarRange = WorldRange;

        SetSize = new Vector2(float.NaN, float.NaN);
        MinSize = Vector2.Zero;

        var topContainer = Children[0];
        topContainer.VerticalExpand = true;
        LayoutContainer.SetAnchorPreset(topContainer, LayoutContainer.LayoutPreset.Wide);
        NavMapTopPanel.SetWidth = float.NaN;
        NavMapTopPanel.MinWidth = 0f;
    }

    public void SetGrid(EntityUid? grid)
    {
        if (MapUid == grid)
            return;

        MapUid = grid;
        _selecting = false;
        Recentering = false;
        Offset = Vector2.Zero;
        TargetOffset = Vector2.Zero;
        ForceNavMapUpdate();
    }

    public void CenterOnTarget()
    {
        if (Target is not { } target ||
            !TryGetGrid(out var gridUid, out var xform) ||
            target.MapId != xform.MapID)
        {
            return;
        }

        var gridPosition = _transform.ToCoordinates(gridUid, target).Position;
        Offset += gridPosition - GetOffset();
        Recentering = false;
        RecenterButton.Disabled = Offset == TargetOffset;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        var isMapPosition = IsMapPosition(args.PointerLocation.Position) &&
                            UserInterfaceManager.MouseGetControl(args.PointerLocation) == this;

        if (args.Function == EngineKeyFunctions.UIClick)
        {
            _selecting = isMapPosition && TryGetGrid(out _, out _);
            _dragged = false;
            _pressPosition = args.PointerLocation.Position;
        }

        if ((args.Function == EngineKeyFunctions.UIClick || args.Function == EngineKeyFunctions.Use) &&
            !isMapPosition)
        {
            return;
        }

        base.KeyBindDown(args);
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        if (_selecting && IsDrag(args.GlobalPixelPosition.Position))
            _dragged = true;

        base.MouseMove(args);
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);

        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        var selecting = _selecting;
        _selecting = false;

        if (!selecting || _dragged || IsDrag(args.PointerLocation.Position) ||
            !IsMapPosition(args.PointerLocation.Position) ||
            UserInterfaceManager.MouseGetControl(args.PointerLocation) != this ||
            !TryGetGrid(out var gridUid, out _) || MinimapScale <= 0f)
        {
            return;
        }

        var localPosition = args.PointerLocation.Position - GlobalPixelPosition;
        var unscaledPosition = (localPosition - MidPointVector) / MinimapScale;
        var gridPosition = new Vector2(unscaledPosition.X, -unscaledPosition.Y) + GetOffset();
        var target = _transform.ToMapCoordinates(new EntityCoordinates(gridUid, gridPosition));
        Target = target;
        TargetSelected?.Invoke(target);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (Target is not { } target ||
            !TryGetGrid(out var gridUid, out var xform) ||
            target.MapId != xform.MapID || MinimapScale <= 0f)
        {
            return;
        }

        var localPosition = _transform.ToCoordinates(gridUid, target).Position - GetOffset();
        var position = ScalePosition(new Vector2(localPosition.X, -localPosition.Y));
        var halfSize = new Vector2(16f * UIScale);
        handle.DrawTextureRect(_targetTexture, new UIBox2(position - halfSize, position + halfSize));
    }

    private bool IsDrag(Vector2 position)
    {
        var threshold = MinDragDistance * UIScale;
        return Vector2.DistanceSquared(_pressPosition, position) > threshold * threshold;
    }

    private bool IsMapPosition(Vector2 position)
    {
        var uiPosition = position / UIScale;
        return GlobalRect.Contains(uiPosition) &&
               (!NavMapTopPanel.VisibleInTree || !NavMapTopPanel.GlobalRect.Contains(uiPosition));
    }

    private bool TryGetGrid(out EntityUid gridUid, out TransformComponent xform)
    {
        gridUid = default;
        xform = default!;

        if (MapUid is not { } uid || EntManager.Deleted(uid) ||
            !EntManager.HasComponent<MapGridComponent>(uid) ||
            !EntManager.TryGetComponent<NavMapComponent>(uid, out var navMap) ||
            navMap.Chunks.Count == 0 ||
            !EntManager.TryGetComponent<TransformComponent>(uid, out var transform) ||
            transform.MapID == MapId.Nullspace)
        {
            return false;
        }

        gridUid = uid;
        xform = transform;
        return true;
    }
}
