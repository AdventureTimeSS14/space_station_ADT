using System.Linq;
using Content.Server.ADT.Virology;
using Content.Server.Communications;
using Content.Server.GameTicking.Rules.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared.ADT.Virology.Components;
using Content.Shared.ADT.Virology.Prototypes;
using Content.Shared.AlertLevel;
using Content.Shared.Humanoid;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server.GameTicking.Rules;

public sealed partial class ZombieRuleSystem
{
    [Dependency] private ADTDiseaseSystem _disease = default!;
    [Dependency] private ADTPandemicSystem _pandemic = default!;
    [Dependency] private AlertLevelSystem _alertLevel = default!;
    [Dependency] private EmergencyShuttleSystem _emergency = default!;

    private void InitializeCrisis()
    {
        SubscribeLocalEvent<CommunicationConsoleCallShuttleAttemptEvent>(OnShuttleCallAttempt);
        SubscribeLocalEvent<ADTSerumDispersedEvent>(OnSerumDispersed);
    }

    private void OnSerumDispersed(ref ADTSerumDispersedEvent ev)
    {
        var query = QueryActiveRules();
        while (query.MoveNext(out _, out _, out var zombies, out _))
        {
            if (zombies.SerumReleased || zombies.CrisisStage == 0)
                continue;

            if (!ProtoMan.Index(zombies.Disease).Serums.Contains(ev.Serum))
                continue;

            zombies.SerumReleased = true;
            EndCrisis(zombies, zombies.SerumReleasedMessage);
        }
    }

    private void EndCrisis(ZombieRuleComponent comp, LocId message)
    {
        comp.Quarantine = false;
        AnnounceCrisis(comp, message, Color.LimeGreen, null, null);

        foreach (var station in _station.GetStations())
        {
            if (!TryComp<AlertLevelComponent>(station, out var alert) || !alert.IsLevelLocked)
                continue;

            if (comp.CrisisStages.Any(s => s.AlertLevel == alert.CurrentAlertLevel))
                _alertLevel.SetLevel((station, alert), comp.UnlockedAlertLevel, playSound: false, force: true);
        }
    }

    private void AppendSerumText(ZombieRuleComponent comp, ref RoundEndTextAppendEvent args)
    {
        if (comp.SerumReleased)
            args.AddLine(Loc.GetString("adt-zombie-round-end-serum"));
    }

    private void OnShuttleCallAttempt(ref CommunicationConsoleCallShuttleAttemptEvent ev)
    {
        var query = QueryActiveRules();
        while (query.MoveNext(out _, out _, out var zombies, out _))
        {
            if (!zombies.Quarantine)
                continue;

            ev.Cancelled = true;
            ev.Reason = Loc.GetString(zombies.QuarantineReason);
            return;
        }
    }

    private bool IsOnStation(EntityUid uid)
    {
        var grid = Transform(uid).GridUid;
        return grid != null && _station.GetStationsSet().Any(s => _station.GetLargestGrid(s) == grid);
    }

    private void UpdateCrisis(ZombieRuleComponent comp)
    {
        if (GameTicker.RunLevel != GameRunLevel.InRound || _emergency.EmergencyShuttleArrived || comp.SerumReleased)
            return;

        var fraction = GetInfectedFraction(false);

        if (fraction > comp.ZombieShuttleCallPercentage)
        {
            comp.Quarantine = false;
            return;
        }

        if (comp.CrisisStage < comp.CrisisStages.Count && fraction > comp.CrisisStages[comp.CrisisStage].Fraction)
        {
            StartCrisisStage(comp, comp.CrisisStages[comp.CrisisStage]);
            comp.CrisisStage++;
        }
        else if (comp.CrisisStage > 0 && fraction <= 0 && !HasInfectedCrew(comp.Disease))
        {
            comp.CrisisStage = 0;
            EndCrisis(comp, comp.ContainedMessage);
        }

        if (comp.Quarantine && (fraction < comp.QuarantineLiftFraction || _timing.CurTime >= comp.QuarantineEnd))
        {
            comp.Quarantine = false;
            AnnounceCrisis(comp, comp.QuarantineLiftedMessage, Color.LimeGreen, null, null);
        }

        if (!comp.Quarantine || !_roundEnd.IsRoundEndRequested() || _roundEnd.CantRecall)
            return;

        _roundEnd.CancelRoundEndCountdown(forceRecall: true);
        AnnounceCrisis(comp, comp.QuarantineReason, Color.Crimson, null, null);
    }

    private void StartCrisisStage(ZombieRuleComponent comp, ADTZombieCrisisStage stage)
    {
        if (stage.Quarantine)
        {
            comp.Quarantine = true;
            comp.QuarantineEnd = _timing.CurTime + comp.QuarantineDuration;
        }

        AnnounceCrisis(comp, stage.Message, Color.Crimson, stage.AlertLevel, stage.Sound);

        if (stage.RevealComponents > 0)
            _pandemic.AddSamples(comp.Disease, stage.RevealComponents);
    }

    private void AnnounceCrisis(
        ZombieRuleComponent comp,
        LocId message,
        Color color,
        ProtoId<AlertLevelPrototype>? alertLevel,
        SoundSpecifier? sound)
    {
        foreach (var station in _station.GetStations())
        {
            var changed = alertLevel != null
                && TryComp<AlertLevelComponent>(station, out var alert)
                && alert.CurrentAlertLevel != alertLevel
                && (!alert.IsLevelLocked || comp.CrisisStages.Any(s => s.AlertLevel == alert.CurrentAlertLevel));

            _chat.DispatchStationAnnouncement(
                station,
                Loc.GetString(message),
                Loc.GetString(comp.CrisisSender),
                playDefaultSound: sound != null || !changed,
                announcementSound: sound,
                colorOverride: color);

            if (changed && alertLevel is { } level)
                _alertLevel.SetLevel(station, level, playSound: sound == null, force: true);
        }
    }

    private bool HasInfectedCrew(ProtoId<ADTDiseasePrototype> disease)
    {
        var query = EntityQueryEnumerator<ADTDiseaseCarrierComponent, HumanoidProfileComponent>();
        while (query.MoveNext(out var uid, out _, out _))
        {
            if (!_zombieQuery.HasComponent(uid) && _disease.HasDisease(uid, disease))
                return true;
        }

        return false;
    }
}
