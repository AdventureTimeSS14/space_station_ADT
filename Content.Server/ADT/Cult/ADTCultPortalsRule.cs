using Content.Server.StationEvents.Events;
using Content.Shared.GameTicking.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.Cult;

[RegisterComponent]
public sealed partial class ADTCultPortalsRuleComponent : Component
{
    [DataField]
    public EntProtoId Portal = "ADTCultPortalEvent";

    [DataField]
    public int MinSpawns = 2;

    [DataField]
    public int MaxSpawns = 3;
}

public sealed partial class ADTCultPortalsRule : StationEventSystem<ADTCultPortalsRuleComponent>
{
    [Dependency] private ADTCultSystem _cult = default!;
    [Dependency] private IRobustRandom _random = default!;

    protected override void Started(EntityUid uid, ADTCultPortalsRuleComponent comp, GameRuleComponent rule, GameRuleStartedEvent args)
    {
        base.Started(uid, comp, rule, args);

        if (_cult.GetStationDestination() is not { } target)
            return;

        var portal = Spawn(comp.Portal, target);
        if (TryComp<ADTCultPortalComponent>(portal, out var portalComp))
            portalComp.Spawns = _random.Next(comp.MinSpawns, comp.MaxSpawns + 1);
    }
}
