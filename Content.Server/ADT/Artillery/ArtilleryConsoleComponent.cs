// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Adventure Space
// Copyright (c) 2026 AdventureTimeSS14

using Robust.Shared.Map;

namespace Content.Server.ADT.Artillery;

[RegisterComponent]
public sealed partial class ArtilleryConsoleComponent : Component
{
    [DataField("uiUpdateInterval")]
    public float UiUpdateInterval = 1f;

    [ViewVariables]
    public float UiUpdateAccumulator;

    [ViewVariables]
    public MapId SelectedMap = MapId.Nullspace;

    [ViewVariables]
    public MapCoordinates? Target;

    [ViewVariables]
    public EntityUid? LinkedCannon;

    [ViewVariables]
    public MapId CannonMap = MapId.Nullspace;
}
