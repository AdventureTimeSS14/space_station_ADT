using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Radio.EntitySystems;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Speech.Components;
using Content.Shared.Station;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiEffectsSystem
{
    [Dependency] private SharedRadioDeviceSystem _radioDevices = default!;
    [Dependency] private SharedStationSystem _stations = default!;
    [Dependency] private SharedPowerReceiverSystem _intercomPower = default!;

    private readonly Dictionary<EntityUid, float> _intercomRanges = new();

    private void InitializeIntercom()
    {
        SubscribeLocalEvent<IntercomComponent, RadioMicrophoneRangeEvent>(OnIntercomRange);
        SubscribeLocalEvent<RadioSendAttemptEvent>(OnIntercomSendAttempt);
        SubscribeLocalEvent<RadioReceiveAttemptEvent>(OnIntercomReceiveAttempt);
    }

    internal void RefreshIntercoms()
    {
        _intercomRanges.Clear();
        var brains = EntityQueryEnumerator<StationAiBrainComponent, StationAiProjectsComponent>();
        while (brains.MoveNext(out var brain, out _, out var data))
        {
            if (!CanUseIntercom(brain, data))
            {
                RemComp<StationAiIntercomComponent>(brain);
                if (TryComp<ActiveRadioComponent>(brain, out var radio))
                    radio.Channels.Remove(StationAiIntercomComponent.Channel);
                if (TryComp<IntrinsicRadioTransmitterComponent>(brain, out var transmitter))
                    transmitter.Channels.Remove(StationAiIntercomComponent.Channel);
                continue;
            }

            EnsureComp<StationAiIntercomComponent>(brain);
            EnsureComp<ActiveRadioComponent>(brain).Channels.Add(StationAiIntercomComponent.Channel);
            EnsureComp<IntrinsicRadioTransmitterComponent>(brain).Channels.Add(StationAiIntercomComponent.Channel);
            if (data.Network.Owner is { } network)
            {
                _intercomRanges[network] = Math.Max(_intercomRanges.GetValueOrDefault(network),
                    data.Modifier(AiModifier.IntercomRange));
            }
        }

        var intercoms = EntityQueryEnumerator<IntercomComponent, RadioMicrophoneComponent, ActiveListenerComponent>();
        while (intercoms.MoveNext(out var uid, out var intercom, out var microphone, out _))
        {
            if (intercom.CurrentChannel == StationAiIntercomComponent.Channel)
                _radioDevices.RefreshMicrophoneRange((uid, microphone));
        }
    }

    private bool CanUseIntercom(EntityUid brain, StationAiProjectsComponent data) =>
        data.ExtensionCpuFactor > 0 && _projects.Modifier(brain, AiModifier.Intercom) > 0;

    private EntityUid? IntercomNetwork(EntityUid intercom) =>
        _stations.GetOwningStation(intercom) ?? Transform(intercom).GridUid;

    private void OnIntercomRange(Entity<IntercomComponent> ent, ref RadioMicrophoneRangeEvent args)
    {
        if (ent.Comp.CurrentChannel == StationAiIntercomComponent.Channel &&
            IntercomNetwork(ent) is { } network && _intercomRanges.TryGetValue(network, out var range))
            args.Range += range;
    }

    private void OnIntercomSendAttempt(ref RadioSendAttemptEvent args)
    {
        if (args.Channel.ID != StationAiIntercomComponent.Channel)
            return;

        if (HasComp<StationAiBrainComponent>(args.RadioSource) &&
            TryComp<StationAiProjectsComponent>(args.RadioSource, out var data) && CanUseIntercom(args.RadioSource, data))
            return;

        if (!TryComp<IntercomComponent>(args.RadioSource, out var intercom) ||
            intercom.CurrentChannel != StationAiIntercomComponent.Channel ||
            IntercomNetwork(args.RadioSource) is not { } network || !_intercomRanges.ContainsKey(network))
            args.Cancelled = true;
    }

    private void OnIntercomReceiveAttempt(ref RadioReceiveAttemptEvent args)
    {
        if (args.Channel.ID != StationAiIntercomComponent.Channel)
            return;

        var network = IntercomNetwork(args.RadioSource);
        if (HasComp<StationAiBrainComponent>(args.RadioReceiver) &&
            TryComp<StationAiProjectsComponent>(args.RadioReceiver, out var data) &&
            CanUseIntercom(args.RadioReceiver, data) && data.Network.Owner == network)
            return;

        if (HasComp<StationAiBrainComponent>(args.RadioSource) &&
            TryComp<IntercomComponent>(args.RadioReceiver, out var intercom) &&
            intercom.CurrentChannel == StationAiIntercomComponent.Channel && intercom.SpeakerEnabled &&
            (!intercom.RequiresPower || _intercomPower.IsPowered(args.RadioReceiver)) &&
            IntercomNetwork(args.RadioReceiver) == network)
            return;

        args.Cancelled = true;
    }
}
