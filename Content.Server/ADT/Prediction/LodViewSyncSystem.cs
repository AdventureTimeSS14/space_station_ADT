using System.Numerics;
using Content.Shared.Movement.Components;
using Robust.Server.GameStates;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Prediction;

public sealed partial class LodViewSyncSystem : EntitySystem
{
    [Dependency] private PvsOverrideSystem _pvsOverride = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly TimeSpan ShrinkDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RealignDelay = TimeSpan.FromSeconds(1);

    private sealed class ViewerState
    {
        public float Scale = 1f;
        public bool Aligned = true;
        public TimeSpan ShrinkAt;
        public TimeSpan AlignAt;
        public bool Seen;
    }

    private readonly Dictionary<EntityUid, ViewerState> _viewers = new();
    private readonly List<EntityUid> _stale = new();

    public override void Shutdown()
    {
        base.Shutdown();

        foreach (var uid in _viewers.Keys)
        {
            _pvsOverride.ClearLodViewer(uid);
        }

        _viewers.Clear();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        foreach (var state in _viewers.Values)
        {
            state.Seen = false;
        }

        var query = EntityQueryEnumerator<ActorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            var zoom = TryComp<ContentEyeComponent>(uid, out var eye) ? eye.TargetZoom : Vector2.One;
            var wantedScale = MathF.Max(1f, MathF.Max(zoom.X, zoom.Y));
            var aligned = IsAligned(uid, xform);

            if (!_viewers.TryGetValue(uid, out var state))
            {
                state = new ViewerState { Scale = wantedScale, Aligned = aligned };
                _viewers[uid] = state;
                _pvsOverride.SetLodViewer(uid, state.Scale, state.Aligned);
            }

            state.Seen = true;
            var changed = false;

            if (wantedScale > state.Scale)
            {
                state.Scale = wantedScale;
                state.ShrinkAt = now + ShrinkDelay;
                changed = true;
            }
            else if (wantedScale < state.Scale)
            {
                if (state.ShrinkAt == TimeSpan.Zero)
                    state.ShrinkAt = now + ShrinkDelay;

                if (now >= state.ShrinkAt)
                {
                    state.Scale = wantedScale;
                    state.ShrinkAt = TimeSpan.Zero;
                    changed = true;
                }
            }
            else
            {
                state.ShrinkAt = TimeSpan.Zero;
            }

            if (!aligned)
            {
                state.AlignAt = now + RealignDelay;
                if (state.Aligned)
                {
                    state.Aligned = false;
                    changed = true;
                }
            }
            else if (!state.Aligned && now >= state.AlignAt)
            {
                state.Aligned = true;
                changed = true;
            }

            if (changed)
                _pvsOverride.SetLodViewer(uid, state.Scale, state.Aligned);
        }

        _stale.Clear();
        foreach (var (uid, state) in _viewers)
        {
            if (!state.Seen)
                _stale.Add(uid);
        }

        foreach (var uid in _stale)
        {
            _viewers.Remove(uid);
            _pvsOverride.ClearLodViewer(uid);
        }
    }

    private bool IsAligned(EntityUid uid, TransformComponent xform)
    {
        if (!TryComp<InputMoverComponent>(uid, out var mover))
            return true;

        var relative = mover.RelativeEntity;
        var current = mover.RelativeRotation;
        var target = mover.TargetRelativeRotation;
        return relative == xform.GridUid && current.EqualsApprox(target);
    }
}
