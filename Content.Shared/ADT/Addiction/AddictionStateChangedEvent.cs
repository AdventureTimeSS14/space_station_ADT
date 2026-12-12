// SPDX-FileCopyrightText: 2026 ultradyper <ultradyper@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Addiction;

[ByRefEvent]
public readonly record struct AddictionStateChangedEvent(EntityUid Uid, ProtoId<AddictionPrototype> Kind);
