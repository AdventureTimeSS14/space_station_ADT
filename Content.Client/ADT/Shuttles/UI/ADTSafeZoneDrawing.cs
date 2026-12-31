using System.Numerics;
using Content.Shared.ADT.Shuttles;
using Robust.Client.Graphics;

namespace Content.Client.ADT.Shuttles.UI;

public static class ADTSafeZoneDrawing
{
    public static readonly Color BorderColor = Color.FromHex("#E05555");

    private const float ViewFactor = 1.42f;
    private const float DashesPerRange = 16f;
    private const float LineOffset = 1.5f;

    public static void DrawBorders(
        DrawingHandleScreen handle,
        List<ADTSafeZone> zones,
        Matrix3x2 worldToView,
        Vector2 center,
        float range,
        float scale)
    {
        var view = range * ViewFactor;

        foreach (var zone in zones)
        {
            var offset = center - zone.Position;

            if (zone.Radius <= 0f || Math.Abs(offset.Length() - zone.Radius) > view)
                continue;

            var step = range / DashesPerRange / zone.Radius;
            var half = Math.Min(2f * MathF.Asin(Math.Min(1f, view / zone.Radius)), MathF.PI);
            var middle = MathF.Atan2(offset.Y, offset.X);
            var first = (int) MathF.Floor((middle - half) / step / 2f);
            var last = (int) MathF.Ceiling((middle + half) / step / 2f);

            for (var i = first; i < last; i++)
            {
                var start = GetDirection(i * 2 * step);
                var end = GetDirection((i * 2 + 1) * step);

                if (IsCovered(zones, zone, zone.Position + start * zone.Radius))
                    continue;

                DrawDash(handle, worldToView, zone.Position, start, end, zone.Radius);
                DrawDash(handle, worldToView, zone.Position, start, end, zone.Radius + LineOffset / scale);
            }
        }
    }

    public static float? GetDistanceToBorder(List<ADTSafeZone> zones, Vector2 position)
    {
        float? best = null;

        foreach (var zone in zones)
        {
            var distance = zone.Radius - (position - zone.Position).Length();
            best = Math.Max(best ?? distance, distance);
        }

        return best;
    }

    private static void DrawDash(DrawingHandleScreen handle, Matrix3x2 worldToView, Vector2 origin, Vector2 start, Vector2 end, float radius)
    {
        handle.DrawLine(
            Vector2.Transform(origin + start * radius, worldToView),
            Vector2.Transform(origin + end * radius, worldToView),
            BorderColor);
    }

    private static Vector2 GetDirection(float angle)
    {
        return new Vector2(MathF.Cos(angle), MathF.Sin(angle));
    }

    private static bool IsCovered(List<ADTSafeZone> zones, ADTSafeZone current, Vector2 point)
    {
        foreach (var zone in zones)
        {
            if (zone != current && (point - zone.Position).Length() < zone.Radius)
                return true;
        }

        return false;
    }
}
