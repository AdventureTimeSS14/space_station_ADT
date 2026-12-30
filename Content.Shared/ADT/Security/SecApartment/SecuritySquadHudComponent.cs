// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.StatusIcon;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Security.SecApartment;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class SecuritySquadHudComponent : Component
{
    [AutoNetworkedField]
    public ProtoId<SecurityIconPrototype>? NumberIcon;

    [AutoNetworkedField]
    public Color Color = Color.White;

    [AutoNetworkedField]
    public ProtoId<JobIconPrototype>? JobIcon;

    [ViewVariables]
    public StatusIconData? StatusIcon;
}
