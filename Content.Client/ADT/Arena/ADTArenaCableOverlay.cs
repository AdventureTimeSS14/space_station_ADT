using System.Numerics;
using Content.Shared.ADT.Arena.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Client.ADT.Arena;

public sealed class ADTArenaCableOverlay : Overlay
{
    private readonly IEntityManager _entities;
    private readonly SpriteSystem _sprites;
    private readonly SharedTransformSystem _transform;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceEntities;

    public ADTArenaCableOverlay(IEntityManager entities)
    {
        _entities = entities;
        _sprites = entities.System<SpriteSystem>();
        _transform = entities.System<SharedTransformSystem>();
        ZIndex = (int) DrawDepth.SmallObjects;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var rotation = -(args.Viewport.Eye?.Rotation ?? Angle.Zero);

        var query = _entities.EntityQueryEnumerator<ADTArenaHdmiCableComponent>();
        while (query.MoveNext(out var uid, out var cable))
        {
            if (cable.Console is not { } console || !_entities.TryGetComponent<TransformComponent>(console, out var consoleXform))
                continue;

            var start = _transform.GetMapCoordinates(console, consoleXform);

            if (start.MapId != args.MapId)
                continue;

            var end = _transform.GetMapCoordinates(uid);

            if (cable.Tv is { } tv && _entities.TryGetComponent<ADTArenaTvComponent>(tv, out var tvComp))
                end = _transform.GetMapCoordinates(tv).Offset(rotation.RotateVec(tvComp.CableOffset));

            if (end.MapId != args.MapId)
                continue;

            var texture = _sprites.Frame0(cable.Rope);
            var width = texture.Width / (float) EyeManager.PixelsPerMeter;
            var diff = end.Position - start.Position;
            var middle = start.Position + diff / 2f;
            var box = new Box2(-width / 2f, -diff.Length() / 2f, width / 2f, diff.Length() / 2f).Translated(middle);

            handle.DrawTextureRect(texture, new Box2Rotated(box, diff.ToWorldAngle(), middle));
        }
    }
}
