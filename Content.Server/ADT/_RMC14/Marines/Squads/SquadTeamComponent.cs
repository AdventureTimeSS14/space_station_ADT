// SPDX-License-Identifier: MIT
// Copyright (c) 2026 RMC-14, https://github.com/RMC-14/RMC-14

using Content.Shared._RMC14.Marines.Squads;
using Content.Shared.Alert;
using Robust.Shared.Prototypes;

namespace Content.Server._RMC14.Marines.Squads;

[RegisterComponent]
public sealed partial class SquadTeamComponent : Component
{
    [DataField(required: true)]
    public ProtoId<AlertPrototype> Alert;

    [DataField]
    public bool HideMindless;

    [DataField]
    public int MaxObjectiveLength = 100;

    [ViewVariables]
    public EntityUid? Leader;

    [ViewVariables]
    public readonly HashSet<EntityUid> Members = new();

    [ViewVariables]
    public readonly Dictionary<SquadObjectiveType, string> Objectives = new();
}
