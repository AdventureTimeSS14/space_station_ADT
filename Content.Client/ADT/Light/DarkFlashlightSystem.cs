using System.Numerics;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Physics;

namespace Content.Client.ADT.Light;

public sealed class DarkFlashlightSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;

    public override void Initialize()
    {
        base.Initialize();
        _overlays.AddOverlay(new DarkFlashlightOverlay(EntityManager));
    }

    public override void Shutdown()
    {
        _overlays.RemoveOverlay<DarkFlashlightOverlay>();
        base.Shutdown();
    }
}

/// <summary>
/// Рисует конус затемнения, не изменяя освещение мира.
/// <see cref="PointLightComponent"/> определяет, включён ли фонарик, а также направление и радиус конуса.
/// </summary>
public sealed class DarkFlashlightOverlay(IEntityManager entities) : Overlay
{
    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    private const int Segments = 60;
    private readonly DrawVertexUV2DColor[] _vertices = new DrawVertexUV2DColor[(Segments + 1) * 2];
    private readonly List<RayCastResults> _hits = new();
    private readonly SharedTransformSystem _transform = entities.System<SharedTransformSystem>();
    private readonly OccluderSystem _occluders = entities.System<OccluderSystem>();

    protected override void Draw(in OverlayDrawArgs args)
    {
        var query = entities.EntityQueryEnumerator<DarkFlashlightComponent, PointLightComponent, TransformComponent>();
        while (query.MoveNext(out _, out _, out var light, out var xform))
        {
            if (!light.Enabled || light.ContainerOccluded || xform.MapID != args.MapId || light.Radius <= 0)
                continue;

            var (origin, rotation) = _transform.GetWorldPositionRotation(xform);
            if (!args.WorldAABB.Enlarged(light.Radius).Contains(origin))
                continue;

            var facing = SharedPointLightSystem.GetMaskWorldRotation(light, rotation);
            for (var i = 0; i <= Segments; i++)
            {
                var offset = 2f * i / Segments - 1f;
                var direction = (facing + Angle.FromDegrees(30 * offset)).ToWorldVec();
                var distance = light.Radius;
                _occluders.IntersectRay(_hits, args.MapId, new Ray(origin, direction), distance);
                foreach (var hit in _hits)
                    distance = MathF.Min(distance, hit.Distance);

                var alpha = 0.96f * MathF.Min(1f, (1f - MathF.Abs(offset)) * 4f);
                var endAlpha = alpha * (1f - distance / light.Radius);
                _vertices[2 * i] = new(origin, Vector2.Zero, Color.Black.WithAlpha(alpha));
                _vertices[2 * i + 1] = new(origin + direction * distance, Vector2.Zero, Color.Black.WithAlpha(endAlpha));
            }

            args.WorldHandle.DrawPrimitives(DrawPrimitiveTopology.TriangleStrip, Texture.White, _vertices);
        }
    }
}
