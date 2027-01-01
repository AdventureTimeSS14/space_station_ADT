// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using System.Linq;
using Content.Server.ADT.DeviceLinking;
using Content.Server.DeviceLinking.Components;
using Content.Shared.ADT.Security.SecApartment;
using Content.Shared.MachineLinking;

namespace Content.Server.ADT.Security.SecApartment;

public sealed partial class SecuritySquadsSystem
{
    private void InitializeTimers()
    {
        SubscribeLocalEvent<SecuritySquadTimerComponent, SignalTimerStartedEvent>(OnTimerStarted);
        SubscribeLocalEvent<SecuritySquadTimerComponent, SignalTimerTextChangedMessage>(OnTimerTextChanged);
        SubscribeLocalEvent<ActiveSignalTimerComponent, ComponentShutdown>(OnTimerStopped);
    }

    private void OnTimerStarted(Entity<SecuritySquadTimerComponent> ent, ref SignalTimerStartedEvent args)
    {
        if (TryComp<SignalTimerComponent>(ent.Owner, out var timer))
            ent.Comp.Duration = TimeSpan.FromSeconds(timer.Delay);

        ent.Comp.StoppedAt = null;
        MarkTimerDirty(ent.Owner);
    }

    private void OnTimerTextChanged(Entity<SecuritySquadTimerComponent> ent, ref SignalTimerTextChangedMessage args)
    {
        MarkTimerDirty(ent.Owner);
    }

    private void OnTimerStopped(Entity<ActiveSignalTimerComponent> ent, ref ComponentShutdown args)
    {
        if (!TryComp<SecuritySquadTimerComponent>(ent.Owner, out var timer))
            return;

        timer.StoppedAt = _timing.CurTime;
        MarkTimerDirty(ent.Owner);
    }

    private void MarkTimerDirty(EntityUid uid)
    {
        if (GetStation(uid) is { } station)
            MarkDirty(station);
    }

    private List<SecuritySquadTimer> GetTimers(EntityUid station)
    {
        var timers = new List<SecuritySquadTimer>();
        var query = EntityQueryEnumerator<SecuritySquadTimerComponent, SignalTimerComponent>();
        while (query.MoveNext(out var uid, out var squadTimer, out var timer))
        {
            if (GetStation(uid) != station)
                continue;

            var label = string.IsNullOrWhiteSpace(timer.Label) ? Name(uid) : timer.Label;
            if (TryComp<ActiveSignalTimerComponent>(uid, out var active))
                timers.Add(new SecuritySquadTimer(label, true, active.TriggerTime, squadTimer.Duration));
            else if (squadTimer.StoppedAt is { } stopped && _timing.CurTime - stopped < SecuritySquadRules.TimerHistory)
                timers.Add(new SecuritySquadTimer(label, false, stopped, squadTimer.Duration));
        }

        return timers.OrderBy(t => t.Active ? t.Time : -t.Time).ToList();
    }
}
