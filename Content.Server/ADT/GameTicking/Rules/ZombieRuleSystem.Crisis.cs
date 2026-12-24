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
        if (GameTicker.RunLevel != GameRunLevel.InRound || _emergency.EmergencyShuttleArrived)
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
            comp.Quarantine = false;
            AnnounceCrisis(comp, comp.ContainedMessage, Color.LimeGreen, comp.ContainedAlertLevel, null);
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
            _chat.DispatchStationAnnouncement(
                station,
                Loc.GetString(message),
                Loc.GetString(comp.CrisisSender),
                playDefaultSound: sound != null || alertLevel == null,
                announcementSound: sound,
                colorOverride: color);

            if (alertLevel is not { } level || !TryComp<AlertLevelComponent>(station, out var alert))
                continue;

            if (alert.IsLevelLocked && comp.CrisisStages.All(s => s.AlertLevel != alert.CurrentAlertLevel))
                continue;

            _alertLevel.SetLevel((station, alert), level, playSound: sound == null, force: true);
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
