using Content.Server.Power.EntitySystems;
using Content.Server.SurveillanceCamera;
using Content.Shared.Emp;
using Content.Shared.Projectiles;
using Content.Shared.ADT.EMP;
using Content.Shared.ADT.EnergyShield; // ADT-Tweak
using Content.Shared.Inventory; // ADT-Tweak
using Content.Shared.Radio;

namespace Content.Server.Emp;

public sealed partial class EmpSystem : SharedEmpSystem
{
    [Dependency] private readonly InventorySystem _inventory = default!; // ADT-Tweak

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EmpDisabledComponent, RadioSendAttemptEvent>(OnRadioSendAttempt);
        SubscribeLocalEvent<EmpDisabledComponent, RadioReceiveAttemptEvent>(OnRadioReceiveAttempt);
        SubscribeLocalEvent<EmpDisabledComponent, ApcToggleMainBreakerAttemptEvent>(OnApcToggleMainBreaker);
        SubscribeLocalEvent<EmpDisabledComponent, SurveillanceCameraSetActiveAttemptEvent>(OnCameraSetActive);

        SubscribeLocalEvent<EmpOnCollideComponent, ProjectileHitEvent>(OnProjectileHit); // ADT-Tweak
    }
    private void OnRadioSendAttempt(EntityUid uid, EmpDisabledComponent component, ref RadioSendAttemptEvent args)
    {
        args.Cancelled = true;
    }

    private void OnRadioReceiveAttempt(EntityUid uid, EmpDisabledComponent component, ref RadioReceiveAttemptEvent args)
    {
        args.Cancelled = true;
    }

    private void OnApcToggleMainBreaker(EntityUid uid, EmpDisabledComponent component, ref ApcToggleMainBreakerAttemptEvent args)
    {
        args.Cancelled = true;
    }

    private void OnCameraSetActive(EntityUid uid, EmpDisabledComponent component, ref SurveillanceCameraSetActiveAttemptEvent args)
    {
        args.Cancelled = true;
    }

    // ADT-Tweak-Start
    private void OnProjectileHit(EntityUid uid, EmpOnCollideComponent component, ref ProjectileHitEvent args)
    {
        var duration = TimeSpan.FromSeconds(component.DisableDuration);
        TryEmpEffects(args.Target, component.EnergyConsumption, duration);

        if (!_inventory.TryGetContainerSlotEnumerator(args.Target, out var enumerator, SlotFlags.WITHOUT_POCKET))
            return;

        while (enumerator.NextItem(out var item))
        {
            if (HasComp<EnergyShieldComponent>(item))
                TryEmpEffects(item, component.EnergyConsumption, duration, args.Shooter);
        }
    }
    // ADT-Tweak-End
}
