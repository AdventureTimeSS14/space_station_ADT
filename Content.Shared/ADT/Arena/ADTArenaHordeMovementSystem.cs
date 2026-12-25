using Content.Shared.ADT.Arena.Components;
using Content.Shared.Movement.Systems;

namespace Content.Shared.ADT.Arena;

public sealed class ADTArenaHordeMovementSystem : EntitySystem
{
    [Dependency] private MovementSpeedModifierSystem _speed = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTArenaHordeSurvivorComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<ADTArenaHordeSurvivorComponent, AfterAutoHandleStateEvent>(OnHandleState);
    }

    private void OnRefreshSpeed(Entity<ADTArenaHordeSurvivorComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(ent.Comp.SpeedModifier, ent.Comp.SpeedModifier);
    }

    private void OnHandleState(Entity<ADTArenaHordeSurvivorComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        _speed.RefreshMovementSpeedModifiers(ent.Owner);
    }
}
