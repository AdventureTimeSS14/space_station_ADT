using System.Numerics;
using Content.Client.ADT.Shuttles.UI;
using Content.Shared.ADT.Shuttles;
using Robust.Client.Graphics;

namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleNavControl
{
    private const float SafeZoneTextDistance = 500f;
    private const float SafeZoneTextMargin = 5f;

    private static readonly Color SafeZoneTextColor = Color.FromHex("#E0B055");

    private void DrawSafeZones(DrawingHandleScreen handle, EntityUid? map, Vector2 center, Matrix3x2 worldToView)
    {
        if (!EntManager.TryGetComponent<ADTSafeZonesComponent>(map, out var safe))
            return;

        ADTSafeZoneDrawing.DrawBorders(handle, safe.Zones, worldToView, center, WorldRange, MinimapScale);

        if (ADTSafeZoneDrawing.GetDistanceToBorder(safe.Zones, center) is not { } distance || distance > SafeZoneTextDistance)
            return;

        var outside = distance < 0f;
        var text = Loc.GetString(
            outside ? "adt-shuttle-safe-zone-outside" : "adt-shuttle-safe-zone-inside",
            ("distance", (int) Math.Abs(distance)));
        var size = handle.GetDimensions(Font, text, 1f);
        var position = new Vector2(SafeZoneTextMargin, PixelHeight - size.Y - SafeZoneTextMargin);

        handle.DrawString(Font, position, text, outside ? ADTSafeZoneDrawing.BorderColor : SafeZoneTextColor);
    }
}
