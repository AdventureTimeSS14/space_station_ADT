using System.Numerics;
using Content.Client.ADT.PixelSnap;
using Content.Client.ADT.Posing;
using Content.Shared.ADT.Vehicle.Components;
using Content.Shared.ADT.Vehicle.Systems;
using Content.Shared.Buckle.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using DrawDepthTag = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Client.ADT.Vehicle;

public sealed class ADTVehicleSystem : SharedADTVehicleSystem
{
    [Dependency] private IEyeManager _eyeManager = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private PosingSystem _posing = default!;

    private Dictionary<EntityUid, RiderVisualState> _riders = new();
    private Dictionary<EntityUid, RiderVisualState> _nextRiders = new();

    public override void Initialize()
    {
        base.Initialize();

        UpdatesAfter.Add(typeof(ADTScaledSpritePixelSnapSystem));

        SubscribeLocalEvent<ADTVehicleComponent, ComponentStartup>(OnVehicleStartup);
        SubscribeLocalEvent<ADTVehicleComponent, AppearanceChangeEvent>(OnVehicleAppearanceChange);
        SubscribeLocalEvent<ADTVehicleRiderComponent, ComponentShutdown>(OnRiderShutdown);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        _nextRiders.Clear();

        var eyeRotation = _eyeManager.CurrentEye.Rotation;
        var query = EntityQueryEnumerator<ADTVehicleRiderComponent, SpriteComponent>();
        while (query.MoveNext(out var rider, out var riderComp, out var riderSprite))
        {
            if (riderComp.Vehicle is not { } vehicle
                || !TryComp<ADTVehicleComponent>(vehicle, out var vehicleComp)
                || !TryComp<StrapComponent>(vehicle, out var strap))
            {
                continue;
            }

            var dir = (_transform.GetWorldRotation(vehicle) + eyeRotation).GetCardinalDir();
            var hadState = _riders.Remove(rider, out var state);
            var untouched = hadState && riderSprite.Offset == state.Applied;

            if (untouched && state.Vehicle == vehicle && state.Dir == dir)
            {
                _nextRiders[rider] = state;
                continue;
            }

            var baseOffset = untouched ? state.Base : riderSprite.Offset;
            var poseOffset = _posing.GetPoseOffset(rider);
            var applied = SnapToPixels(baseOffset + GetRiderOffset((vehicle, vehicleComp), strap, dir) + poseOffset) - poseOffset;

            _sprite.SetOffset((rider, riderSprite), applied);
            SetVehicleDrawDepth((vehicle, vehicleComp), dir);

            _nextRiders[rider] = new RiderVisualState(vehicle, dir, baseOffset, applied);
        }

        RestoreAll();
        (_riders, _nextRiders) = (_nextRiders, _riders);
    }

    private void OnVehicleStartup(Entity<ADTVehicleComponent> ent, ref ComponentStartup args)
    {
        var dir = (_transform.GetWorldRotation(ent) + _eyeManager.CurrentEye.Rotation).GetCardinalDir();
        SetVehicleDrawDepth(ent, dir);
    }

    private void OnRiderShutdown(Entity<ADTVehicleRiderComponent> ent, ref ComponentShutdown args)
    {
        if (!_riders.Remove(ent, out var state))
            return;

        RestoreOffset(ent, state);
    }

    private void RestoreAll()
    {
        foreach (var (rider, state) in _riders)
        {
            RestoreOffset(rider, state);
        }

        _riders.Clear();
    }

    private void RestoreOffset(EntityUid rider, RiderVisualState state)
    {
        if (TryComp<SpriteComponent>(rider, out var sprite) && _posing.GetBaseOffset(rider, sprite) == state.Applied)
            _posing.SetBaseOffset(rider, sprite, state.Base);
    }

    private static Vector2 SnapToPixels(Vector2 offset)
    {
        return (offset * EyeManager.PixelsPerMeter).Rounded() / EyeManager.PixelsPerMeter;
    }

    private static Vector2 GetRiderOffset(Entity<ADTVehicleComponent> ent, StrapComponent strap, Direction dir)
    {
        var baseOffset = strap.BuckleOffset;
        var offset = dir switch
        {
            Direction.North => new Vector2(0, ent.Comp.NorthOverride),
            Direction.East => baseOffset,
            Direction.West => new Vector2(-baseOffset.X, baseOffset.Y),
            _ => new Vector2(0, ent.Comp.SouthOverride),
        };

        return dir.ToAngle().RotateVec(offset);
    }

    private void SetVehicleDrawDepth(Entity<ADTVehicleComponent> ent, Direction dir)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var over = dir switch
        {
            Direction.North => ent.Comp.NorthOver,
            Direction.East => ent.Comp.EastOver,
            Direction.West => ent.Comp.WestOver,
            _ => ent.Comp.SouthOver,
        };

        var drawDepth = over ? DrawDepthTag.Doors : DrawDepthTag.WallMountedItems;
        _sprite.SetDrawDepth((ent, sprite), (int) drawDepth);
    }

    private void OnVehicleAppearanceChange(Entity<ADTVehicleComponent> ent, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null || !ent.Comp.AutoAnimate)
            return;

        if (Appearance.TryGetData<bool>(ent, ADTVehicleVisuals.AutoAnimate, out var autoAnimate, args.Component))
            _sprite.LayerSetAutoAnimated((ent, args.Sprite), VehicleVisualLayers.AutoAnimate, autoAnimate);
    }

    private readonly record struct RiderVisualState(EntityUid Vehicle, Direction Dir, Vector2 Base, Vector2 Applied);
}

public enum VehicleVisualLayers : byte
{
    AutoAnimate,
}
