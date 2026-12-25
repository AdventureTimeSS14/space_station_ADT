using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Heretic.Components.PathSpecific.Ash;
using Content.Shared.Movement.Systems;

namespace Content.Shared.ADT.Heretic.Systems.PathSpecific.Ash;

public sealed partial class FireStackSpeedSystem : EntitySystem
{
    [Dependency] private readonly MovementSpeedModifierSystem _modifier = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FireStackSpeedComponent, RefreshMovementSpeedModifiersEvent>(OnRefresh);
        SubscribeLocalEvent<FireStackSpeedComponent, GetFireProtectionEvent>(OnFireTick);
        SubscribeLocalEvent<FireStackSpeedComponent, ExtinguishedEvent>(OnExtinguished);
    }

    private void OnFireTick(Entity<FireStackSpeedComponent> ent, ref GetFireProtectionEvent args)
    {
        _modifier.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void OnExtinguished(Entity<FireStackSpeedComponent> ent, ref ExtinguishedEvent args)
    {
        _modifier.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void OnRefresh(Entity<FireStackSpeedComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (!TryComp(ent, out FlammableComponent? flam) || !flam.OnFire || flam.FireStacks <= 0f)
            return;

        args.ModifySpeed(1f + flam.FireStacks * ent.Comp.FireStackSpeedMultiplier);
    }
}
