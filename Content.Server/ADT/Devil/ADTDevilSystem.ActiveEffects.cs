using Content.Server.Polymorph.Components;
using Content.Shared.ADT.Devil;
using Content.Shared.Flash;
using Content.Shared.Mobs.Components;
using Content.Shared.Polymorph;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem
{
    [Dependency] private SharedFlashSystem _contractFlash = default!;

    private static readonly EntProtoId ContractMute = "ADTDevilContractMute";
    private static readonly EntProtoId ContractHaste = "ADTDevilContractHaste";
    private static readonly EntProtoId ContractSlow = "ADTDevilContractSlow";
    private static readonly EntProtoId ContractMouse = "MobMouse";
    private static readonly EntProtoId ContractLizard = "MobLizard";
    private static readonly EntProtoId ContractTimeVisual = "EffectDesynchronizer";

    private bool CanPolymorphContractTarget(EntityUid target) =>
        HasComp<MobStateComponent>(target) && _mobState.IsAlive(target) &&
        !HasComp<PolymorphedEntityComponent>(target) && !HasComp<ADTDevilStatusComponent>(target);

    private bool? TryApplyActiveContractEffect(DevilContractEffect effect, EntityUid target)
    {
        switch (effect)
        {
            case DevilContractEffect.WhiteFlash:
                _contractFlash.Flash(target, null, null, TimeSpan.FromSeconds(2), 1f, displayPopup: false);
                return _contractBodyStatuses.TryGetStatusEffect(target, SharedFlashSystem.FlashedKey, out _);
            case DevilContractEffect.MouseForm:
            case DevilContractEffect.LizardForm:
                var form = _polymorph.PolymorphEntity(target, new PolymorphConfiguration
                {
                    Entity = effect == DevilContractEffect.MouseForm ? ContractMouse : ContractLizard,
                    Duration = 8,
                    Inventory = PolymorphInventoryChange.None,
                    TransferDamage = false,
                    TransferName = true,
                    Forced = true,
                    RevertOnCrit = true,
                    RevertOnDeath = true,
                });
                if (form is not { } child)
                    return false;

                EnsureComp<ADTDevilContractPolymorphComponent>(target).Form = child;
                return true;
            case DevilContractEffect.Silence:
                return _contractBodyStatuses.TryAddStatusEffectDuration(target, ContractMute, TimeSpan.FromSeconds(8));
            case DevilContractEffect.BloodHaste:
                return _contractSpeed.TryUpdateMovementSpeedModDuration(target, ContractHaste, TimeSpan.FromSeconds(8), 1.25f);
            case DevilContractEffect.ChronoSlow:
                if (!_contractSpeed.TryUpdateMovementSpeedModDuration(target, ContractSlow, TimeSpan.FromSeconds(5), 0.7f))
                    return false;

                RecordContractGrant(target, Spawn(ContractTimeVisual, _transform.GetMoverCoordinates(target)));
                return true;
            default:
                return null;
        }
    }
}

// Keep later terms aimed at the same character while a contract polymorph is active.
[RegisterComponent]
public sealed partial class ADTDevilContractPolymorphComponent : Component
{
    public EntityUid Form;
}
