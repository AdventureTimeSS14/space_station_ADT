using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Systems;
using Robust.Client.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Client.ADT.Heretic.Systems;

public sealed partial class FleshWormClientSystem : SharedFleshWormSystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    private EntityQuery<SpriteComponent> _spriteQuery;

    public override void Initialize()
    {
        base.Initialize();

        _spriteQuery = GetEntityQuery<SpriteComponent>();

        SubscribeLocalEvent<FleshWormComponent, AfterAutoHandleStateEvent>(OnHeadAfterHandleState);
        SubscribeLocalEvent<FleshWormComponent, MoveEvent>(OnHeadMove);
        SubscribeLocalEvent<FleshWormSegmentComponent, AfterAutoHandleStateEvent>(OnSegmentAfterHandleState);
    }

    private void OnHeadAfterHandleState(Entity<FleshWormComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (_spriteQuery.TryGetComponent(ent.Owner, out var sprite))
            sprite.RenderOrder = (uint) ent.Comp.TailSegments.Count + 5;
    }

    private void OnSegmentAfterHandleState(Entity<FleshWormSegmentComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (!_spriteQuery.TryGetComponent(ent.Owner, out var sprite))
            return;

        sprite.RenderOrder = (uint) (ent.Comp.SegmentCount - ent.Comp.Order + 5);

        var state = ent.Comp.Order == ent.Comp.SegmentCount - 1
            ? ent.Comp.TailSpriteState
            : ent.Comp.SegmentSpriteState;

        _sprite.LayerSetRsiState((ent.Owner, sprite), FleshWormSegmentLayer.Base, state);
    }

    private void OnHeadMove(Entity<FleshWormComponent> ent, ref MoveEvent args)
    {
        if (args.OldPosition == args.NewPosition && args.OldRotation == args.NewRotation)
            return;

        if (TerminatingOrDeleted(args.Entity) || ent.Comp.TailSegments.Count == 0)
            return;

        UpdateTailPositions((ent.Owner, ent.Comp, Transform(ent.Owner)));
    }
}
