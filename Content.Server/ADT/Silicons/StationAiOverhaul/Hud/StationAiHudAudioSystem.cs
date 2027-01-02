using Content.Server.Communications;
using Content.Server.Station.Systems;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.AlertLevel;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Player;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiHudAudioSystem : EntitySystem
{
    [Dependency] private SharedStationAiSystem _ai = default!;
    [Dependency] private StationSystem _stations = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CommunicationConsoleAnnouncementEvent>(OnAnnouncement);
        SubscribeLocalEvent<AlertLevelChangedEvent>(OnAlertChanged);
    }

    private void OnAnnouncement(ref CommunicationConsoleAnnouncementEvent args)
    {
        if (args.Sender is { } sender)
            Send(sender, StationAiHudSoundKind.Send);
    }

    private void OnAlertChanged(ref AlertLevelChangedEvent args)
    {
        var query = EntityQueryEnumerator<StationAiBrainComponent, StationAiHeldComponent, ActorComponent>();
        while (query.MoveNext(out var brain, out _, out _, out _))
        {
            if (_ai.TryGetCore(brain, out var core) && _stations.GetOwningStation(core.Owner) == args.Station)
                Send(brain, StationAiHudSoundKind.Alert);
        }
    }

    private void Send(EntityUid brain, StationAiHudSoundKind kind)
    {
        if (HasComp<StationAiBrainComponent>(brain) && HasComp<StationAiHeldComponent>(brain) &&
            TryComp<ActorComponent>(brain, out var actor))
            RaiseNetworkEvent(new StationAiHudSoundEvent(GetNetEntity(brain), kind), actor.PlayerSession);
    }
}
