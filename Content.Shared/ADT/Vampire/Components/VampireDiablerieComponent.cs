// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.Damage;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire.Components;

[Access(typeof(SharedVampireSystem))]
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class VampireDiablerieComponent : Component
{
    [DataField]
    public Dictionary<int, List<EntProtoId>> LevelActions = new()
    {
        { 3, new() { "ActionVampireSacramentInitiation" } }
    };

    [DataField, AutoNetworkedField]
    public List<EntityUid> ActionEntities = new();

    [ViewVariables(VVAccess.ReadOnly), AutoNetworkedField]
    public int DiablerieLevel = 0;

    [DataField]
    public int MaxDiablerieLevel = 4;

    [DataField]
    public EntProtoId Remains = "Ash";

    [DataField]
    public float SuckingBonusPerLevel = 10f;

    [DataField]
    public float CooldownReductionPerLevel = 0.05f;

    [DataField]
    public float RejuvenateDelayMultiplier = 0.5f;

    [DataField]
    public float GlareDelayMultiplier = 0.34f;

    [DataField]
    public int MeleeBonusLevel = 4;

    [DataField]
    public DamageSpecifier MeleeBonus = new()
    {
        DamageDict =
        {
            { "Blunt", 5 },
        },
    };
}
