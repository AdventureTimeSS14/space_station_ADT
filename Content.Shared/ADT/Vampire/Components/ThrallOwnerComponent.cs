// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.ADT.Language;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire.Components;

[Access(typeof(SharedVampireSystem))]
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ThrallOwnerComponent : Component
{
    [DataField, ViewVariables(VVAccess.ReadOnly), AutoNetworkedField]
    public int MaxThrallCount = 1;

    [DataField]
    public ProtoId<LanguagePrototype> CollectiveMind = "ADTVampireCollectiveMind";

    [DataField]
    public EntProtoId ThrallMindRole = "MindRoleVampireThrall";

    [DataField]
    public EntProtoId ThrallObjective = "VampireThrallServeObjective";

    [ViewVariables(VVAccess.ReadOnly), AutoNetworkedField]
    public List<EntityUid> ThrallOwned = new();

    [ViewVariables(VVAccess.ReadOnly)]
    public bool DamageSharing = false;

    [ViewVariables(VVAccess.ReadOnly)]
    public HashSet<int> UnlockedThresholds = new();

    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public Dictionary<int, int> ThrallCountThresholds { get; set; } = new()
    {
        { 300, 1 },
        { 400, 1 },
        { 800, 1 }
    };
}
