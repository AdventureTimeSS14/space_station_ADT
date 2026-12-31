// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Client.Overlays;
using Content.Shared.ADT.Security.SecApartment;
using Content.Shared.StatusIcon;
using Content.Shared.StatusIcon.Components;

namespace Content.Client.ADT.Security.SecApartment;

public sealed partial class SecuritySquadHudSystem : EntitySystem
{
    [Dependency] private ShowCriminalRecordIconsSystem _criminalRecords = default!;
    [Dependency] private ShowJobIconsSystem _jobIcons = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SecuritySquadHudComponent, AfterAutoHandleStateEvent>(OnHandleState);
        SubscribeLocalEvent<SecuritySquadHudComponent, GetStatusIconsEvent>(OnGetStatusIcons);
    }

    private void OnHandleState(Entity<SecuritySquadHudComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        ent.Comp.StatusIcon = null;
        if (!ProtoMan.Resolve(ent.Comp.NumberIcon, out var icon))
            return;

        ent.Comp.StatusIcon = new StatusIconData
        {
            Icon = icon.Icon,
            Priority = icon.Priority,
            LocationPreference = icon.LocationPreference,
            Layer = icon.Layer,
            Offset = icon.Offset,
            OffsetHorizontal = icon.OffsetHorizontal,
            IsShaded = icon.IsShaded,
            Color = ent.Comp.Color,
        };
    }

    private void OnGetStatusIcons(Entity<SecuritySquadHudComponent> ent, ref GetStatusIconsEvent args)
    {
        if (ent.Comp.StatusIcon is not { } icon || !_criminalRecords.IsActive || !_jobIcons.IsActive)
            return;

        if (!TryComp<JobStatusComponent>(ent.Owner, out var status) || status.JobStatusIcon != ent.Comp.JobIcon)
            return;

        args.StatusIcons.Add(icon);
    }
}
