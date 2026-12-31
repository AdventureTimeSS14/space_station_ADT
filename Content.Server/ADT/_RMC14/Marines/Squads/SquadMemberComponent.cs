// SPDX-License-Identifier: MIT
// Copyright (c) 2026 RMC-14, https://github.com/RMC-14/RMC-14

namespace Content.Server._RMC14.Marines.Squads;

[RegisterComponent]
public sealed partial class SquadMemberComponent : Component
{
    [ViewVariables]
    public EntityUid Squad;
}
