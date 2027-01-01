using System.Numerics;
using Content.Client.Parallax;
using Content.Shared.ADT.Underfloor;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;

namespace Content.Client.ADT.Underfloor;

public sealed class ADTUnderfloorOverlay : Overlay
{
    private const float CullPadding = 3f;

    private readonly IEntityManager _entManager;
    private readonly SpriteSystem _sprite;
    private readonly TransformSystem _transform;

    private readonly List<(Entity<SpriteComponent> Sprite, Vector2 Position, Angle Rotation)> _drawn = new();

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowWorld;

    public ADTUnderfloorOverlay(IEntityManager entManager)
    {
        ZIndex = ParallaxSystem.ParallaxZIndex + 1;

        _entManager = entManager;
        _sprite = entManager.System<SpriteSystem>();
        _transform = entManager.System<TransformSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        _drawn.Clear();

        var bounds = args.WorldAABB.Enlarged(CullPadding);

        var query = _entManager.EntityQueryEnumerator<ADTUnderfloorComponent, SpriteComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var underfloor, out var sprite, out var xform))
        {
            if (!underfloor.Below || xform.MapID != args.MapId)
                continue;

            var (position, rotation) = _transform.GetWorldPositionRotation(xform);

            if (!bounds.Contains(position))
                continue;

            _drawn.Add(((uid, sprite), position, rotation));
        }

        if (_drawn.Count == 0)
            return;

        _drawn.Sort(Compare);

        var handle = args.WorldHandle;
        var eyeRotation = args.Viewport.Eye?.Rotation ?? Angle.Zero;

        foreach (var (sprite, position, rotation) in _drawn)
        {
            _sprite.RenderSprite(sprite, handle, eyeRotation, rotation, position);
        }

        handle.SetTransform(Matrix3x2.Identity);
    }

    private static int Compare(
        (Entity<SpriteComponent> Sprite, Vector2 Position, Angle Rotation) left,
        (Entity<SpriteComponent> Sprite, Vector2 Position, Angle Rotation) right)
    {
        var depth = left.Sprite.Comp.DrawDepth.CompareTo(right.Sprite.Comp.DrawDepth);

        if (depth != 0)
            return depth;

        return left.Sprite.Comp.RenderOrder.CompareTo(right.Sprite.Comp.RenderOrder);
    }
}
