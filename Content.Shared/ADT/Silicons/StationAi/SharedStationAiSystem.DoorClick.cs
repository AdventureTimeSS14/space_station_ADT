using Content.Shared.ADT.Silicons;
using Content.Shared.Doors.Components;
using Content.Shared.Electrocution;
using Content.Shared.Interaction;
using Content.Shared.Silicons.Borgs.Components;

namespace Content.Shared.Silicons.StationAi;

public abstract partial class SharedStationAiSystem
{
    [Dependency] private SharedInteractionSystem _interaction = default!;

    public bool TryDoorClick(EntityUid user, EntityUid target, DoorClickAction action)
    {
        if (!HasComp<DoorComponent>(target))
            return false;

        if (HasComp<BorgChassisComponent>(user))
        {
            if (!_interaction.CanBorgInteract(user, target))
                return false;
        }
        else if (!HasComp<StationAiHeldComponent>(user) ||
                 !TryComp<StationAiWhitelistComponent>(target, out var whitelist) || !whitelist.Enabled ||
                 !_blocker.CanInteract(user, target) || !_interaction.InRangeUnobstructed(user, target))
            return false;

        switch (action)
        {
            case DoorClickAction.EmergencyAccess when TryComp<AirlockComponent>(target, out var airlock):
                RaiseLocalEvent(target, new StationAiEmergencyAccessEvent { User = user, EmergencyAccess = !airlock.EmergencyAccess });
                break;
            case DoorClickAction.Bolt when TryComp<DoorBoltComponent>(target, out var bolt):
                RaiseLocalEvent(target, new StationAiBoltEvent { User = user, Bolted = !bolt.BoltsDown });
                break;
            case DoorClickAction.Electrify when TryComp<ElectrifiedComponent>(target, out var electrified):
                RaiseLocalEvent(target, new StationAiElectrifiedEvent { User = user, Electrified = !electrified.Enabled });
                break;
            default:
                return false;
        }

        return true;
    }
}
