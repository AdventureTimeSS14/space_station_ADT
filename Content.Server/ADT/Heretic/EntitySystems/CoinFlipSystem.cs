using Content.Server.Popups;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Heretic.Components;
using Robust.Shared.Random;

namespace Content.Server.Heretic.EntitySystems;

public sealed partial class CoinFlipSystem : SharedCoinFlipSystem
{
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly SharedDoorSystem _door = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    private readonly HashSet<Entity<DoorComponent>> _doors = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CoinFlipComponent, MapInitEvent>(OnInit);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<CoinFlipComponent>();
        while (query.MoveNext(out var uid, out var coin))
        {
            if (!coin.IsFlipping || now < coin.FlipEndTime)
                continue;

            Land((uid, coin));
        }
    }

    private void Land(Entity<CoinFlipComponent> ent)
    {
        var side = _random.Pick(ent.Comp.Sides);
        ent.Comp.IsFlipping = false;
        ent.Comp.CurrentSide = side;

        _popup.PopupEntity(Loc.GetString("coin-flip-popup-message", ("coin", ent.Owner), ("side", Loc.GetString(side.Name))), ent);
        Appearance.SetData(ent, CoinFlipVisuals.SpriteState, side.SpriteState);

        if (ent.Comp.User != null && FindNearestDoor(ent) is { } door)
            ApplySideEffect(door, side.Effect);

        ent.Comp.User = null;
        Dirty(ent);
    }

    private void ApplySideEffect(Entity<DoorComponent> door, CoinSideEffect effect)
    {
        switch (effect)
        {
            case CoinSideEffect.ToggleBolts:
                if (TryComp<DoorBoltComponent>(door, out var bolts))
                    _door.SetBoltsDown((door.Owner, bolts), !bolts.BoltsDown);
                break;
            case CoinSideEffect.OpenDoor:
                if (door.Comp.State is DoorState.Closed or DoorState.Denying)
                    _door.StartOpening(door, door.Comp);
                break;
        }
    }

    private Entity<DoorComponent>? FindNearestDoor(Entity<CoinFlipComponent> coin)
    {
        var coords = _transform.GetMapCoordinates(coin);
        _doors.Clear();
        _lookup.GetEntitiesInRange(coords, coin.Comp.DoorRange, _doors);

        Entity<DoorComponent>? nearest = null;
        var nearestDist = float.MaxValue;
        foreach (var door in _doors)
        {
            var dist = (_transform.GetWorldPosition(door) - coords.Position).LengthSquared();
            if (dist >= nearestDist)
                continue;

            nearestDist = dist;
            nearest = door;
        }

        return nearest;
    }

    private void OnInit(Entity<CoinFlipComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.Sides.Count == 0)
        {
            Log.Error($"{ToPrettyString(ent)} has 0 coin sides");
            QueueDel(ent);
            return;
        }

        ent.Comp.IsFlipping = false;
        ent.Comp.CurrentSide ??= _random.Pick(ent.Comp.Sides);
        Appearance.SetData(ent, CoinFlipVisuals.SpriteState, ent.Comp.CurrentSide.SpriteState);
        Dirty(ent);
    }
}
