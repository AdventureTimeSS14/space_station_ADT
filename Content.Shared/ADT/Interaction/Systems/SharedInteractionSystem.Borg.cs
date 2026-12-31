using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Examine;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Timing;
using Content.Shared.Wires;
using Robust.Shared.Utility;

namespace Content.Shared.Interaction;

public abstract partial class SharedInteractionSystem
{
    [Dependency] private SharedDoorSystem _doors = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private SharedStationAiSystem _ai = default!;

    public bool CanBorgInteract(EntityUid user, EntityUid target) =>
        CanBorgReach(user, target, interactionChecked: false) && IsAccessible(user, target);

    private bool CanBorgReach(EntityUid user, EntityUid target, bool interactionChecked)
    {
        if (!TryComp<BorgChassisComponent>(user, out var borg) || !borg.Active ||
            !TryComp<StationAiWhitelistComponent>(target, out var whitelist) || !whitelist.Enabled ||
            !interactionChecked && !_actionBlockerSystem.CanInteract(user, target) ||
            !_actionBlockerSystem.CanComplexInteract(user) || !_power.IsPowered(target))
            return false;

        var userXform = Transform(user);
        var targetXform = Transform(target);
        if (userXform.GridUid != targetXform.GridUid)
            return false;

        var from = _transform.GetMapCoordinates(user, userXform);
        var to = _transform.GetMapCoordinates(target, targetXform);
        var range = _examine.GetExaminerRange(user);
        if (from.MapId != to.MapId || (from.Position - to.Position).LengthSquared() > range * range)
            return false;

        lock (_examine)
        {
            if (_examine.InRangeUnOccluded(from, to, range, (user, target),
                    static (uid, pair) => uid == pair.user || uid == pair.target))
                return true;
        }

        return TryComp<StationAiBorgProgramsComponent>(user, out var programs) &&
               programs.Modifier(AiModifier.BorgVision) > 0 && _ai.IsOnCamera(user, target);
    }

    private bool IsBorgUi(EntityUid target, Enum key) =>
        key is not WiresUiKey.Key && (key is AiUi.Key || _uiQuery.TryComp(target, out var ui) && key.Equals(ui.Key));

    private bool CheckUiMessageAccess(in BoundUserInterfaceMessageAttempt ev, float range)
    {
        if (ev.Actor == ev.Target || !HasComp<BorgChassisComponent>(ev.Actor))
        {
            DebugTools.Assert(range <= 0 || UiRangeCheck(ev.Actor, ev.Target, range));
            return range > 0 || IsAccessible(ev.Actor, ev.Target);
        }

        if (!IsAccessible(ev.Actor, ev.Target))
            return false;

        return InRangeUnobstructed(ev.Actor, ev.Target, range > 0 ? range : InteractionRange) ||
               IsBorgUi(ev.Target, ev.UiKey) && CanBorgReach(ev.Actor, ev.Target, interactionChecked: true);
    }

    private bool TryBorgActivate(EntityUid user, EntityUid target, bool interactionChecked,
        UseDelayComponent? delay = null, bool fromHand = false)
    {
        if (!CanBorgReach(user, target, interactionChecked) || !fromHand && !IsAccessible(user, target))
            return false;

        if (TryComp<DoorComponent>(target, out var door))
            return _doors.TryToggleDoor(target, door, user, predicted: true);

        if (!_uiQuery.TryComp(target, out var ui) || ui.Key is WiresUiKey.Key)
            return false;

        if (fromHand && _delayQuery.TryComp(target, out delay) && _useDelay.IsDelayed((target, delay)))
            return false;

        return ActivateInWorld(user, target, true, delay);
    }
}
