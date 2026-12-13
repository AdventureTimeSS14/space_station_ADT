// SPDX-License-Identifier: MIT
// Copyright (c) 2026 RMC-14, https://github.com/RMC-14/RMC-14
// Copyright (c) 2026 AdventureTimeSS14

using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Emoting;

[RegisterComponent, NetworkedComponent]
public sealed partial class HandEmotesComponent : Component
{
    [DataField]
    public TimeSpan LeftHangingDelay = TimeSpan.FromSeconds(10);
}
