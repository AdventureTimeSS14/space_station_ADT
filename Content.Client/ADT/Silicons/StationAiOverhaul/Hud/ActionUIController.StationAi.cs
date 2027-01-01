using Content.Shared.Actions.Components;

namespace Content.Client.UserInterface.Systems.Actions;

public sealed partial class ActionUIController
{
    public void TriggerStationAiHudAction(EntityUid uid)
    {
        if (_actionsSystem?.GetAction(uid) is not { } action || !action.Comp.Enabled)
            return;

        if (EntityManager.TryGetComponent<TargetActionComponent>(uid, out var target))
            ToggleTargeting((uid, action.Comp, target));
        else
            _actionsSystem.TriggerAction(action);
    }
}
