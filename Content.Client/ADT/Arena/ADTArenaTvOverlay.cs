using System.Numerics;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Timing;

namespace Content.Client.ADT.Arena;

public sealed class ADTArenaTvOverlay : Overlay
{
    private readonly IEntityManager _entities;
    private readonly IGameTiming _timing;
    private readonly ADTArenaTvSystem _system;
    private readonly ADTArenaTanksSystem _tanks;
    private readonly SharedTransformSystem _transform;
    private readonly ADTArenaTanksWorldCanvas _canvas = new();

    public override OverlaySpace Space => OverlaySpace.WorldSpaceEntities;

    public ADTArenaTvOverlay(IEntityManager entities, IGameTiming timing, ADTArenaTvSystem system)
    {
        _entities = entities;
        _timing = timing;
        _system = system;
        _tanks = entities.System<ADTArenaTanksSystem>();
        _transform = entities.System<SharedTransformSystem>();
        ZIndex = 2;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var rotation = -(args.Viewport.Eye?.Rotation ?? Angle.Zero);

        var query = _entities.EntityQueryEnumerator<ADTArenaTvComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var tv, out var xform))
        {
            if (tv.Screen != ADTArenaTvScreen.Live || xform.MapID != args.MapId)
                continue;

            var box = tv.ScreenBox;
            var position = _transform.GetWorldPosition(xform);
            var bounds = new Box2Rotated(box.Translated(position), rotation, position).CalcBoundingBox();

            if (!args.WorldAABB.Intersects(bounds))
                continue;

            handle.SetTransform(position, rotation);

            if (_system.Views.TryGetValue(uid, out var view))
            {
                if (view.Ready)
                    handle.DrawTextureRect(view.Viewport.RenderTarget.Texture, box);

                continue;
            }

            if (tv.Console is not { } console || !_entities.TryGetComponent<ADTArenaTanksComponent>(console, out var tanks) || tanks.Width == 0)
                continue;

            handle.DrawRect(box, Color.Black);

            var cell = Math.Min(box.Width / tanks.Width, box.Height / tanks.Height);
            var size = new Vector2(tanks.Width, tanks.Height) * cell;

            _canvas.Handle = handle;
            _canvas.Cell = cell;
            _canvas.TopLeft = new Vector2(box.Center.X - size.X / 2f, box.Center.Y + size.Y / 2f);

            _tanks.Renderer.Draw(_canvas, tanks, _tanks.GetView(console), _timing.CurTime, _timing.RealTime);
        }

        handle.SetTransform(Matrix3x2.Identity);
    }
}
