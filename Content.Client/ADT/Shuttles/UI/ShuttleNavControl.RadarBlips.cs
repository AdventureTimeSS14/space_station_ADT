using System.Numerics;
using Content.Client.ADT.Shuttles;
using Robust.Client.Graphics;
using Robust.Shared.Map;

namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleNavControl
{
    private const float MinBlipRadius = 1.5f;
    private const float BlipHeadScale = 1.6f;

    private void DrawRadarBlips(DrawingHandleScreen handle, MapId map, Matrix3x2 worldToView)
    {
        var bounds = new UIBox2(Vector2.Zero, PixelSize);
        var blips = EntManager.System<ADTRadarBlipSystem>();

        foreach (var blip in blips.GetBlips())
        {
            if (blip.Map != map)
                continue;

            var radius = MathF.Max(MinBlipRadius, blip.Size * MinimapScale);

            for (var i = blip.Points.Count - 1; i >= 0; i--)
            {
                var point = Vector2.Transform(blips.GetPoint(blip, i), worldToView);

                if (!bounds.Contains(point))
                    continue;

                if (i > 0)
                    handle.DrawLine(point, Vector2.Transform(blips.GetPoint(blip, i - 1), worldToView), blip.Color);

                handle.DrawCircle(point, i == 0 ? radius * BlipHeadScale : radius, blip.Color);
            }
        }
    }
}
