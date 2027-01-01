// SPDX-License-Identifier: MIT
// Copyright (c) 2026 RMC-14, https://github.com/RMC-14/RMC-14

namespace Content.Server._RMC14.Tracker.SquadLeader;

[RegisterComponent]
public sealed partial class SquadLeaderTrackerComponent : Component
{
    [DataField]
    public TimeSpan UpdateEvery = TimeSpan.FromSeconds(1);

    [ViewVariables]
    public TimeSpan UpdateAt;

    [ViewVariables]
    public EntityUid? Target;
}
