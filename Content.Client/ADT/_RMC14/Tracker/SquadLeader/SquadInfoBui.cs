// SPDX-License-Identifier: MIT
// Copyright (c) 2026 RMC-14, https://github.com/RMC-14/RMC-14

using Content.Shared._RMC14.Tracker.SquadLeader;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._RMC14.Tracker.SquadLeader;

[UsedImplicitly]
public sealed class SquadInfoBui(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private SquadInfoWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<SquadInfoWindow>();
        _window.OnTargetSelected += target => SendMessage(new SquadLeaderTrackerChangeTrackedMsg(target));
        _window.OnObjectiveEntered += (type, objective) => SendMessage(new SquadLeaderTrackerSetObjectiveMsg(type, objective));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is SquadLeaderTrackerBoundUserInterfaceState update)
            _window?.UpdateState(update);
    }
}
