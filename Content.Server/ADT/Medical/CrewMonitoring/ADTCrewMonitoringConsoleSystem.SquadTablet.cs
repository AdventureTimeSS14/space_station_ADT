using System.Numerics;
using Content.Shared.ADT.Medical.SuitSensors;

namespace Content.Server.ADT.Medical.CrewMonitoring;

public sealed partial class ADTCrewMonitoringConsoleSystem
{
    public IEnumerable<ADTSuitSensorStatus> GetSquadTabletSensors(EntityUid tablet, EntityUid station, out bool online, out bool connected)
    {
        online = false;
        connected = false;
        if (!TryComp<ADTCrewMonitoringConsoleComponent>(tablet, out var console))
            return Array.Empty<ADTSuitSensorStatus>();

        if (console.SelectedServerUid is not { } current
            || !TryComp<ADTCrewMonitoringServerComponent>(current, out var currentServer)
            || !currentServer.SubscriberConsoles.Contains(tablet)
            || !IsServerInRange(tablet, current)
            || !IsServerResponding(current)
            || _station.GetOwningStation(current) != station)
        {
            DisconnectSquadTablet(tablet);
            EntityUid? nearest = null;
            var minDistance = float.PositiveInfinity;
            var query = EntityQueryEnumerator<ADTCrewMonitoringServerComponent>();
            var position = _transform.GetWorldPosition(tablet);
            while (query.MoveNext(out var uid, out _))
            {
                if (_station.GetOwningStation(uid) != station
                    || !IsServerInRange(tablet, uid)
                    || !IsServerResponding(uid))
                    continue;

                var distance = Vector2.DistanceSquared(position, _transform.GetWorldPosition(uid));
                if (distance >= minDistance)
                    continue;

                minDistance = distance;
                nearest = uid;
            }

            if (nearest is not { } server || !TryComp<ADTCrewMonitoringServerComponent>(server, out var serverComp))
                return Array.Empty<ADTSuitSensorStatus>();

            console.SelectedServerUid = server;
            _crewServers.AddSubscriber(serverComp, tablet);
            console.ConnectedSensors = ADTCrewMonitoringServerSystem.CopyLastSnapshot(serverComp);
            console.LastServerUid = server;
            console.LastPacketTime = _gameTiming.CurTime;
            console.LastReferenceFrame = serverComp.ReferenceFrame;
            console.OfflineStateSent = false;
            connected = true;
        }

        online = IsSelectedServerOnline(console, _gameTiming.CurTime);
        if (!online)
            return Array.Empty<ADTSuitSensorStatus>();

        return console.ConnectedSensors.Values;
    }

    public void DisconnectSquadTablet(EntityUid tablet)
    {
        if (!TryComp<ADTCrewMonitoringConsoleComponent>(tablet, out var console))
            return;

        if (console.SelectedServerUid is { } server
            && TryComp<ADTCrewMonitoringServerComponent>(server, out var serverComp))
            _crewServers.RemoveSubscriber(serverComp, tablet);

        console.SelectedServerUid = null;
        console.LastServerUid = null;
        if (console.ConnectedSensors.Count != 0)
            console.ConnectedSensors = new();
        console.LastReferenceFrame = null;
        console.LastPacketTime = TimeSpan.Zero;
    }
}
