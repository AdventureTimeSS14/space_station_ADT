// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.ADT.Security.SecApartment;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.Security.SecApartment;

[UsedImplicitly]
public sealed class SecuritySquadBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private SecuritySquadWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<SecuritySquadWindow>();
        _window.OnMessage += SendMessage;
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is SecuritySquadState update)
            _window?.UpdateState(update);
    }
}
