// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using System.Diagnostics.CodeAnalysis;
using Content.Server.Access.Systems;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.ADT.Security.SecApartment;
using Content.Shared.ADT.StatusIcon;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;
using Content.Shared.StatusIcon.Components;

namespace Content.Server.ADT.Security.SecApartment;

public sealed partial class SecuritySquadsSystem
{
    [Dependency] private AccessReaderSystem _accessReader = default!;
    [Dependency] private IdCardSystem _idCards = default!;

    private void InitializeHud()
    {
        SubscribeLocalEvent<JobStatusComponent, JobStatusUpdatedEvent>(OnJobStatusUpdated);
    }

    private void OnJobStatusUpdated(Entity<JobStatusComponent> ent, ref JobStatusUpdatedEvent args)
    {
        if (Count<SecuritySquadsComponent>() > 0)
            UpdateMember(ent);
    }

    private void RefreshMembers()
    {
        var query = EntityQueryEnumerator<JobStatusComponent>();
        while (query.MoveNext(out var uid, out var status))
        {
            UpdateMember((uid, status));
        }
    }

    private void UpdateMember(Entity<JobStatusComponent> ent)
    {
        if (TerminatingOrDeleted(ent.Owner))
            return;

        if (!TryGetSquad(ent, out var squad))
        {
            RemComp<SecuritySquadHudComponent>(ent.Owner);
            return;
        }

        var hud = EnsureComp<SecuritySquadHudComponent>(ent.Owner);
        if (hud.NumberIcon == squad.Icon && hud.Color == squad.Color && hud.JobIcon == ent.Comp.JobStatusIcon)
            return;

        hud.NumberIcon = squad.Icon;
        hud.Color = squad.Color;
        hud.JobIcon = ent.Comp.JobStatusIcon;
        Dirty(ent.Owner, hud);
    }

    private bool TryGetSquad(Entity<JobStatusComponent> ent, [NotNullWhen(true)] out SecuritySquadView? squad)
    {
        squad = null;
        if (!TryGetDisplayedCard(ent.Owner, out var card)
            || CompOrNull<StationRecordKeyStorageComponent>(card.Owner)?.Key is not { } key
            || !TryComp<SecuritySquadsComponent>(key.OriginStation, out var squads)
            || !squads.Assignments.TryGetValue(key.Id, out var number)
            || !_records.TryGetRecord<GeneralStationRecord>(key, out var record))
            return false;

        return ent.Comp.JobStatusIcon?.Id == record.JobIcon && squads.Squads.TryGetValue(number, out squad);
    }

    private bool TryGetDisplayedCard(EntityUid uid, out Entity<IdCardComponent> card)
    {
        card = default;
        if (!_accessReader.FindAccessItemsInventory(uid, out var items))
            return false;

        foreach (var item in items)
        {
            if (_idCards.TryGetIdCard(item, out card))
                return true;
        }

        return false;
    }
}
