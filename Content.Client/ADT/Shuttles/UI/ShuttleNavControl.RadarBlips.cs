using System.Numerics;
using Content.Client.ADT.Shuttles;
using Content.Shared.ADT.Shuttles;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Utility;

namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleNavControl
{
    private const float MinBlipRadius = 1.5f;
    private const float BlipHeadScale = 1.6f;
    private const float BlipIconScale = 0.32f;
    private const float BlipHeadSpacing = 10f;
    private const float BlipSegmentSpacing = 5f;

    private readonly List<Vector2> _blipPath = new();
    private readonly List<Vector2> _blipSpots = new();

    private void DrawRadarBlips(DrawingHandleScreen handle, MapId map, Matrix3x2 worldToView)
    {
        var bounds = new UIBox2(Vector2.Zero, PixelSize);
        var blips = EntManager.System<ADTRadarBlipSystem>();

        foreach (var blip in blips.GetBlips())
        {
            if (blip.Map != map)
                continue;

            _blipPath.Clear();

            for (var i = 0; i < blip.Points.Count; i++)
            {
                _blipPath.Add(Vector2.Transform(blips.GetPoint(blip, i), worldToView));
            }

            if (blip.Sprite is { } sprite)
                DrawBlipIcons(handle, blip, sprite, bounds);
            else
                DrawBlipCircles(handle, blip, bounds);
        }
    }

    private void DrawBlipCircles(DrawingHandleScreen handle, ADTRadarBlipData blip, UIBox2 bounds)
    {
        var radius = MathF.Max(MinBlipRadius, blip.Size * MinimapScale);

        for (var i = _blipPath.Count - 1; i >= 0; i--)
        {
            if (!bounds.Contains(_blipPath[i]))
                continue;

            if (i > 0)
                handle.DrawLine(_blipPath[i], _blipPath[i - 1], blip.Color);

            handle.DrawCircle(_blipPath[i], i == 0 ? radius * BlipHeadScale : radius, blip.Color);
        }
    }

    private void DrawBlipIcons(DrawingHandleScreen handle, ADTRadarBlipData blip, ResPath path, UIBox2 bounds)
    {
        var sprites = EntManager.System<SpriteSystem>();
        var head = sprites.Frame0(new SpriteSpecifier.Rsi(path, "head"));
        var segment = sprites.Frame0(new SpriteSpecifier.Rsi(path, "segment"));

        var scale = MathF.Max(UIScale, blip.Size * MinimapScale * BlipIconScale);
        var color = Color.White.WithAlpha(blip.Color.A);
        var transform = handle.GetTransform();

        PlaceBlipSpots(scale);

        for (var i = _blipSpots.Count - 1; i >= 0; i--)
        {
            if (!bounds.Contains(_blipSpots[i]))
                continue;

            var direction = _blipSpots[Math.Min(i + 1, _blipSpots.Count - 1)] - _blipSpots[Math.Max(i - 1, 0)];
            var texture = i == 0 ? head : segment;
            var size = new Vector2(texture.Width, texture.Height);

            handle.SetTransform(Matrix3Helpers.CreateTransform(_blipSpots[i], direction.ToAngle(), new Vector2(scale)) * transform);
            handle.DrawTextureRect(texture, UIBox2.FromDimensions(-size / 2f, size), color);
        }

        handle.SetTransform(transform);
    }

    private void PlaceBlipSpots(float scale)
    {
        _blipSpots.Clear();
        _blipSpots.Add(_blipPath[0]);

        var next = BlipHeadSpacing * scale;

        for (var i = 1; i < _blipPath.Count; i++)
        {
            var step = _blipPath[i] - _blipPath[i - 1];
            var length = step.Length();

            while (next <= length)
            {
                _blipSpots.Add(_blipPath[i - 1] + step * (next / length));
                next += BlipSegmentSpacing * scale;
            }

            next -= length;
        }
    }
}
