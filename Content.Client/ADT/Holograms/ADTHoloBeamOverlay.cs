using System.Numerics;
using Content.Shared.ADT.Holograms;
using Robust.Client.Graphics;
using Robust.Shared.Containers;
using Robust.Shared.Enums;

namespace Content.Client.ADT.Holograms;

public sealed class ADTHoloBeamOverlay : Overlay
{
    private const float Opacity = 0.14f;
    private const float Padding = 0.1f;
    private const float MinLength = 0.05f;

    private readonly IEntityManager _entities;
    private readonly SharedContainerSystem _container;
    private readonly SharedTransformSystem _transform;

    private readonly Vector2[] _corners = new Vector2[4];
    private readonly DrawVertexUV2D[] _vertices = new DrawVertexUV2D[6];

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowEntities;

    public ADTHoloBeamOverlay(IEntityManager entities)
    {
        _entities = entities;
        _container = entities.System<SharedContainerSystem>();
        _transform = entities.System<SharedTransformSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var screen = -(args.Viewport.Eye?.Rotation ?? Angle.Zero);

        var query = _entities.EntityQueryEnumerator<ADTHoloBeamComponent, ADTHoloBeamVisualsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var beam, out var visuals, out var xform))
        {
            if (visuals.Shader is not { } shader || xform.MapID != args.MapId || _container.IsEntityInContainer(uid))
                continue;

            if (beam.Source is not { } source || !_entities.TryGetComponent<TransformComponent>(source, out var sourceXform) || sourceXform.MapID != args.MapId)
                continue;

            var from = _transform.GetWorldPosition(sourceXform);
            var center = _transform.GetWorldPosition(xform) + screen.RotateVec(beam.Offset);
            if (!Box2.CenteredAround((from + center) / 2f, Vector2.One * ((center - from).Length() + 1f)).Intersects(args.WorldAABB))
                continue;

            DrawBeam(handle, shader, beam, from, center, screen);
        }

        handle.UseShader(null);
    }

    private void DrawBeam(DrawingHandleWorld handle, ShaderInstance shader, ADTHoloBeamComponent beam, Vector2 from, Vector2 center, Angle screen)
    {
        var direction = center - from;
        if (direction.LengthSquared() < MinLength * MinLength)
            return;

        var axis = Vector2.Normalize(direction);
        var normal = new Vector2(-axis.Y, axis.X);
        var half = beam.Size / 2f;

        _corners[0] = new Vector2(-half.X, -half.Y);
        _corners[1] = new Vector2(half.X, -half.Y);
        _corners[2] = new Vector2(half.X, half.Y);
        _corners[3] = new Vector2(-half.X, half.Y);

        var upper = Vector2.Zero;
        var lower = Vector2.Zero;
        var highest = float.MinValue;
        var lowest = float.MaxValue;

        foreach (var corner in _corners)
        {
            var offset = center + screen.RotateVec(corner) - from;
            var point = new Vector2(Vector2.Dot(offset, axis), Vector2.Dot(offset, normal));
            if (point.X < MinLength)
                return;

            var slope = point.Y / point.X;
            if (slope > highest)
            {
                highest = slope;
                upper = point;
            }

            if (slope < lowest)
            {
                lowest = slope;
                lower = point;
            }
        }

        shader.SetParameter("beamColor", beam.Color);
        shader.SetParameter("upper", upper);
        shader.SetParameter("lower", lower);
        shader.SetParameter("reach", 1f);
        shader.SetParameter("opacity", Opacity);
        shader.SetParameter("strain", 0f);
        shader.SetParameter("glitch", 0f);

        var length = MathF.Max(upper.X, lower.X) + Padding;
        var top = MathF.Max(upper.Y, 0f) + Padding;
        var bottom = MathF.Min(lower.Y, 0f) - Padding;

        _vertices[0] = ToVertex(new Vector2(0f, bottom), from, axis, normal);
        _vertices[1] = ToVertex(new Vector2(length, bottom), from, axis, normal);
        _vertices[2] = ToVertex(new Vector2(length, top), from, axis, normal);
        _vertices[3] = _vertices[0];
        _vertices[4] = _vertices[2];
        _vertices[5] = ToVertex(new Vector2(0f, top), from, axis, normal);

        handle.UseShader(shader);
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, Texture.White, _vertices);
    }

    private static DrawVertexUV2D ToVertex(Vector2 point, Vector2 from, Vector2 axis, Vector2 normal)
    {
        return new DrawVertexUV2D(from + axis * point.X + normal * point.Y, point);
    }
}
