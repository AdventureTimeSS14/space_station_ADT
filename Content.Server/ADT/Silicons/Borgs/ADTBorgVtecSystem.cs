using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.PowerCell;

namespace Content.Server.ADT.Silicons.Borgs;

public sealed partial class ADTBorgVtecSystem : EntitySystem
{
    [Dependency] private PowerCellSystem _powerCell = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTBorgVtecComponent, ComponentStartup>(OnVtecStartup);
        SubscribeLocalEvent<ADTBorgVtecComponent, ComponentRemove>(OnVtecRemove);
        SubscribeLocalEvent<ADTBorgVtecComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<ADTBorgVtecComponent>();
        while (query.MoveNext(out var uid, out var vtec))
        {
            var powered = vtec.EnergyCost <= 0f
                          || _powerCell.TryUseCharge(uid, vtec.EnergyCost * frameTime);
            if (vtec.Powered == powered)
                continue;

            vtec.Powered = powered;
            _movementSpeed.RefreshMovementSpeedModifiers(uid);
        }
    }

    private void OnVtecStartup(Entity<ADTBorgVtecComponent> ent, ref ComponentStartup args)
    {
        _movementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void OnVtecRemove(Entity<ADTBorgVtecComponent> ent, ref ComponentRemove args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        ent.Comp.SpeedMultiplier = 1f;
        _movementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void OnRefreshSpeed(EntityUid uid, ADTBorgVtecComponent component, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(component.Powered ? component.SpeedMultiplier : 1f);
    }
}
