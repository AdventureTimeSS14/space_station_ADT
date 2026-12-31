// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

namespace Content.Server.ADT.Security.SecApartment;

[RegisterComponent]
public sealed partial class SecuritySquadTabletComponent : Component
{
    [ViewVariables]
    public EntityUid? Station;
}
