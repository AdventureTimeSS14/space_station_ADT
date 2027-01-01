using System.Numerics;
using Content.Client.ADT.Shuttles.UI;
using Content.Shared.ADT.Shuttles;
using Robust.Client.Graphics;

namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleMapControl
{
    private void DrawSafeZones(DrawingHandleScreen handle, Matrix3x2 worldToMap)
    {
        if (!Maps.TryGetMap(ViewingMap, out var map) || !EntManager.TryGetComponent<ADTSafeZonesComponent>(map, out var safe))
            return;

        var mapToView = Matrix3x2.CreateScale(new Vector2(MinimapScale, -MinimapScale)) * Matrix3x2.CreateTranslation(MidPointVector);
        ADTSafeZoneDrawing.DrawBorders(handle, safe.Zones, worldToMap * mapToView, Offset, WorldRange, MinimapScale);
    }
}
