// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Projectiles;

[RegisterComponent]
public sealed partial class ProjectileAoEComponent : Component
{
    [DataField] public float DamageRadius = 3f;
    [DataField] public float DamageMultiplier = 0.5f;

    [DataField]
    public bool ExplodeOnDespawn;

    [DataField]
    public EntProtoId? DespawnEffect;
}
