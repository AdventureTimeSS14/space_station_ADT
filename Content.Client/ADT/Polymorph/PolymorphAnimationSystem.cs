using Content.Shared.ADT.Polymorph;
using Robust.Client.GameObjects;
using Robust.Shared.Timing;

namespace Content.Client.ADT.Polymorph;

public sealed partial class PolymorphAnimationSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<PolymorphAnimationComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var comp, out var sprite))
        {
            if (comp.PlayedStartTime != comp.StartTime)
            {
                comp.PlayedStartTime = comp.StartTime;

                if (comp.StartTime is not { } start || curTime > start + comp.MaxStartDelay)
                    continue;

                comp.EndTime = curTime + comp.Duration;
                SetPlaying((uid, comp, sprite), true);
                continue;
            }

            if (comp.EndTime is not { } end || curTime < end)
                continue;

            comp.EndTime = null;
            SetPlaying((uid, comp, sprite), false);
        }
    }

    private void SetPlaying(Entity<PolymorphAnimationComponent, SpriteComponent> ent, bool playing)
    {
        Entity<SpriteComponent?> sprite = (ent.Owner, ent.Comp2);

        if (!_sprite.LayerMapTryGet(sprite, ent.Comp1.AnimationLayer, out var animation, true) ||
            !_sprite.LayerMapTryGet(sprite, ent.Comp1.BaseLayer, out var body, true))
            return;

        _sprite.LayerSetVisible(sprite, animation, playing);
        _sprite.LayerSetVisible(sprite, body, !playing);

        if (!playing)
            return;

        _sprite.LayerSetAutoAnimated(sprite, animation, true);
        _sprite.LayerSetAnimationTime(sprite, animation, 0f);
    }
}
