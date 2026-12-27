using System.Linq;
using Content.Shared.ADT.Cargo.Prototypes;
using Content.Server.Cargo.Systems;
using Content.Server.Chat.Systems;
using Content.Server.StationEvents.Components;
using Content.Server.StationEvents.Events;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Database;
using Content.Shared.GameTicking.Components;
using JetBrains.Annotations;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.Economy;

[UsedImplicitly]
public sealed partial class CargoCorporationSurgeRuleSystem : StationEventSystem<CargoCorporationSurgeRuleComponent>
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private CargoSystem _cargo = default!;
    [Dependency] private IPrototypeManager _protoMan = default!;
    [Dependency] private IRobustRandom _random = default!;

    protected override void Started(EntityUid uid, CargoCorporationSurgeRuleComponent component, GameRuleComponent gameRule, GameRuleStartedEvent args)
    {
        if (!TryGetRandomStation(out var station))
            return;

        var corporations = CollectCorporations();
        if (corporations.Count == 0)
            return;

        var corporation = _random.Pick(corporations);
        if (!_protoMan.Resolve(corporation, out var corporationPrototype))
            return;

        var expensive = _random.Prob(Math.Clamp(component.ExpensiveProbability, 0f, 1f));
        var percent = expensive
            ? _random.Next(component.ExpensiveMinPercent, component.ExpensiveMaxPercent + 1)
            : _random.Next(component.CheapMinPercent, component.CheapMaxPercent + 1);
        var multiplier = expensive ? 1 + percent / 100f : 1 - percent / 100f;

        base.Started(uid, component, gameRule, args);

        TimeSpan duration = TimeSpan.Zero;
        if (TryComp<StationEventComponent>(uid, out var stationEvent) &&
            stationEvent.EndTime is { } endTime &&
            endTime > Timing.CurTime)
            duration = endTime - Timing.CurTime;

        var surge = EnsureComp<StationCorporationSurgeComponent>(station.Value);
        surge.Multipliers.Clear();
        surge.Multipliers[corporation] = multiplier;

        component.Station = station;
        component.Corporation = corporation;
        component.Percent = percent;
        component.Expensive = expensive;

        _chat.DispatchGlobalAnnouncement(
            Loc.GetString(expensive ? "cargo-surge-announced-expensive" : "cargo-surge-announced-cheap",
                ("corporation", Loc.GetString(corporationPrototype.Name)),
                ("percent", percent),
                ("minutes", (int) duration.TotalMinutes)),
            sender: Loc.GetString("cargo-surge-sender"),
            colorOverride: Color.FromHex(expensive ? "#c8323c" : "#57c84d"));

        AdtRefreshConsoles(station.Value);
    }

    protected override void Ended(EntityUid uid, CargoCorporationSurgeRuleComponent component, GameRuleComponent gameRule, GameRuleEndedEvent args)
    {
        base.Ended(uid, component, gameRule, args);

        if (component.Station == null || component.Corporation is not { } corporation ||
            !_protoMan.Resolve(corporation, out var corporationPrototype))
            return;

        if (TryComp<StationCorporationSurgeComponent>(component.Station, out _))
            RemComp<StationCorporationSurgeComponent>(component.Station.Value);

        _chat.DispatchGlobalAnnouncement(
            Loc.GetString("cargo-surge-ended", ("corporation", Loc.GetString(corporationPrototype.Name))),
            sender: Loc.GetString("cargo-surge-sender"),
            colorOverride: Color.FromHex("#18abf5"));

        AdtRefreshConsoles(component.Station.Value);
    }

    private void AdtRefreshConsoles(EntityUid station)
    {
        _cargo.AdtRefreshOrderConsoles(station);
    }

    private List<ProtoId<CargoCorporationPrototype>> CollectCorporations()
    {
        var set = new HashSet<ProtoId<CargoCorporationPrototype>>();

        foreach (var proto in _protoMan.EnumeratePrototypes<CargoProductPrototype>())
        {
            if (proto.Corporation is { } corporation && _protoMan.Resolve(corporation, out _))
                set.Add(corporation);
        }

        return set.ToList();
    }
}
