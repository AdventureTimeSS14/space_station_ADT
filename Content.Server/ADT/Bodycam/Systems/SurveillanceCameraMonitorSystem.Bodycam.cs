using System.Linq;
using Content.Server.ADT.Bodycam.Components;
using Content.Server.ADT.Bodycam.Systems;
using Content.Shared.ADT.Bodycam;
using Content.Shared.DeviceNetwork;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.DeviceNetwork.Events;
using Content.Shared.SurveillanceCamera;
using Content.Shared.SurveillanceCamera.Components;
using Robust.Shared.Timing;

namespace Content.Server.SurveillanceCamera;

public sealed partial class SurveillanceCameraMonitorSystem
{
    [Dependency] private BodycamSystem _bodycams = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly TimeSpan BodycamDiscoveryInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan BodycamPollInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan BodycamTimeout = TimeSpan.FromSeconds(6);
    private float _bodycamUpdateElapsed;

    private bool SupportsBodycams(EntityUid uid)
    {
        return HasComp<BodycamMonitorComponent>(uid)
            && TryComp<DeviceNetworkComponent>(uid, out var device)
            && device.NetIdEnum == DeviceNetworkComponent.DeviceNetIdDefaults.Wireless
            && device.ReceiveFrequencyId == "SurveillanceCamera";
    }

    private bool IsBodycamSubnet(EntityUid uid, SurveillanceCameraMonitorComponent monitor)
    {
        return SupportsBodycams(uid) && monitor.ActiveSubnet == BodycamNetwork.Subnet;
    }

    private void ClearBodycamTracking(SurveillanceCameraMonitorComponent monitor)
    {
        if (monitor.ActiveSubnet == BodycamNetwork.Subnet)
            monitor.NextCameraAddress = null;
        monitor.BodycamLastSeen.Clear();
        monitor.BodycamContacts = new();
        monitor.BodycamRevision++;
        monitor.BodycamDiscoveryUntil = TimeSpan.Zero;
        monitor.NextBodycamPoll = TimeSpan.Zero;
    }

    private void ResetBodycamContacts(SurveillanceCameraMonitorComponent monitor)
    {
        ClearBodycamTracking(monitor);
        monitor.KnownBodycams.Clear();
        monitor.BodycamDiscoveryPending = false;
    }

    private void RefreshBodycams(EntityUid uid, SurveillanceCameraMonitorComponent monitor)
    {
        if (!monitor.KnownSubnets.TryGetValue(BodycamNetwork.Subnet, out var router))
            return;

        ResetBodycamContacts(monitor);
        monitor.BodycamDiscoveryUntil = _timing.CurTime + BodycamDiscoveryInterval;
        monitor.NextBodycamPoll = monitor.BodycamDiscoveryUntil;

        var payload = new NetworkPayload
        {
            { DeviceNetworkConstants.Command, SurveillanceCameraSystem.CameraSubnetConnectMessage },
        };
        _deviceNetworkSystem.QueuePacket(uid, router, payload);
        UpdateUserInterface(uid, monitor);
    }

    private void ReceiveBodycamContact(SurveillanceCameraMonitorComponent monitor, DeviceNetworkPacketEvent args, string address)
    {
        if (monitor.Viewers.Count == 0
            || _timing.CurTime >= monitor.BodycamDiscoveryUntil
            || !monitor.KnownSubnets.TryGetValue(BodycamNetwork.Subnet, out var router)
            || router != args.SenderAddress)
            return;

        monitor.BodycamLastSeen[address] = _timing.CurTime;
    }

    private void ReceiveBodycamHeartbeat(EntityUid uid, SurveillanceCameraMonitorComponent monitor, DeviceNetworkPacketEvent args)
    {
        if (!SupportsBodycams(uid)
            || monitor.Viewers.Count == 0
            || !monitor.KnownSubnets.ContainsKey(BodycamNetwork.Subnet)
            || !monitor.KnownBodycams.ContainsKey(args.SenderAddress)
            || !IsBodycamDevice(args.Sender))
            return;

        monitor.BodycamLastSeen[args.SenderAddress] = _timing.CurTime;
    }

    private void PollKnownBodycams(EntityUid uid, SurveillanceCameraMonitorComponent monitor)
    {
        if (!monitor.KnownSubnets.TryGetValue(BodycamNetwork.Subnet, out var router))
            return;

        foreach (var address in monitor.KnownBodycams.Keys)
        {
            if (monitor.ActiveCamera != null && address == monitor.ActiveCameraAddress)
                continue;

            var payload = new NetworkPayload
            {
                { DeviceNetworkConstants.Command, SurveillanceCameraSystem.CameraHeartbeatMessage },
                { SurveillanceCameraSystem.CameraAddressData, address },
            };
            _deviceNetworkSystem.QueuePacket(uid, router, payload);
        }
    }

    private bool CanConnectBodycam(SurveillanceCameraMonitorComponent monitor, string address, EntityUid? camera = null)
    {
        return monitor.BodycamContacts.Any(c => c.Address == address
            && (camera == null || c.Camera == GetNetEntity(camera.Value)));
    }

    private void UpdateBodycamMonitors(float frameTime)
    {
        _bodycamUpdateElapsed += frameTime;
        if (_bodycamUpdateElapsed < 0.25f)
            return;

        _bodycamUpdateElapsed = 0;
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<BodycamMonitorComponent, SurveillanceCameraMonitorComponent>();
        while (query.MoveNext(out var uid, out _, out var monitor))
        {
            if (monitor.Viewers.Count == 0 || !SupportsBodycams(uid))
                continue;

            if (monitor.BodycamDiscoveryPending)
                RefreshBodycams(uid, monitor);

            var viewingBodycamSubnet = monitor.ActiveSubnet == BodycamNetwork.Subnet;
            if (!viewingBodycamSubnet && monitor.KnownBodycams.Count == 0 && monitor.BodycamDiscoveryUntil == TimeSpan.Zero)
                continue;

            var discovering = monitor.BodycamDiscoveryUntil != TimeSpan.Zero;
            if (!discovering && now >= monitor.NextBodycamPoll)
            {
                monitor.NextBodycamPoll = now + BodycamPollInterval;
                PollKnownBodycams(uid, monitor);

                foreach (var (address, lastSeen) in monitor.BodycamLastSeen)
                {
                    if (now - lastSeen > BodycamTimeout)
                        monitor.BodycamLastSeen.Remove(address);
                }
            }

            if (viewingBodycamSubnet && monitor.NextCameraAddress != null && now >= monitor.BodycamConnectExpires)
                monitor.NextCameraAddress = null;

            var knownCount = monitor.KnownBodycams.Count;
            var contacts = monitor.KnownSubnets.ContainsKey(BodycamNetwork.Subnet)
                ? _bodycams.GetContacts(uid, monitor.BodycamLastSeen, monitor.KnownBodycams, discovering, now, BodycamTimeout)
                : new List<BodycamContact>();

            var changed = !monitor.BodycamContacts.SequenceEqual(contacts);
            if (changed)
            {
                monitor.BodycamContacts = contacts;
                monitor.BodycamRevision++;
            }

            if (knownCount != monitor.KnownBodycams.Count)
                UpdateUserInterface(uid, monitor);
            else if (changed)
                _userInterface.ServerSendUiMessage(uid, SurveillanceCameraMonitorUiKey.Key,
                    new BodycamContactsMessage(monitor.BodycamRevision, contacts));

            if (discovering && now >= monitor.BodycamDiscoveryUntil)
            {
                DisconnectFromSubnet(uid, BodycamNetwork.Subnet, monitor);
                monitor.BodycamDiscoveryUntil = TimeSpan.Zero;

                foreach (var address in monitor.BodycamLastSeen.Keys)
                {
                    if (!monitor.KnownBodycams.ContainsKey(address))
                        monitor.BodycamLastSeen.Remove(address);
                }
            }

            if (viewingBodycamSubnet && monitor.ActiveCamera != null
                && monitor.BodycamDiscoveryUntil == TimeSpan.Zero
                && !CanConnectBodycam(monitor, monitor.ActiveCameraAddress, monitor.ActiveCamera))
                DisconnectCamera(uid, true, monitor);
        }
    }

    private bool IsBodycamDevice(EntityUid uid)
    {
        return HasComp<BodycamComponent>(uid)
            && TryComp<DeviceNetworkComponent>(uid, out var network)
            && network.NetIdEnum == DeviceNetworkComponent.DeviceNetIdDefaults.Wireless
            && network.ReceiveFrequencyId == BodycamNetwork.Subnet;
    }

    private bool ValidateBodycamConnection(SurveillanceCameraMonitorComponent monitor, DeviceNetworkPacketEvent args)
    {
        return monitor.Viewers.Count > 0
            && CanConnectBodycam(monitor, args.SenderAddress, args.Sender)
            && IsBodycamDevice(args.Sender)
            && _bodycams.CanTransmit(args.Sender, out _)
            && TryComp<SurveillanceCameraComponent>(args.Sender, out var camera)
            && camera.Active;
    }
}
