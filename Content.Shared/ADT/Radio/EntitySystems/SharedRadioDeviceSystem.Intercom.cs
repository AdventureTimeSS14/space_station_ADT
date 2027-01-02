using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Speech.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared.Radio.EntitySystems;

[ByRefEvent]
public record struct RadioMicrophoneRangeEvent(float Range);

public abstract partial class SharedRadioDeviceSystem
{
    public List<ProtoId<RadioChannelPrototype>> GetIntercomChannels(Entity<IntercomComponent> ent, EntityUid? user)
    {
        var channels = new List<ProtoId<RadioChannelPrototype>>(ent.Comp.SupportedChannels);
        channels.Remove(StationAiIntercomComponent.Channel);
        if (HasIntercomAccess(user))
            channels.Add(StationAiIntercomComponent.Channel);
        return channels;
    }

    private bool HasIntercomAccess(EntityUid? user) =>
        HasComp<StationAiBrainComponent>(user) &&
        TryComp<StationAiIntercomComponent>(user, out var access) &&
        access.LifeStage is ComponentLifeStage.Starting or ComponentLifeStage.Running;

    private bool CanSelectIntercomChannel(Entity<IntercomComponent> ent, EntityUid user, ProtoId<RadioChannelPrototype> channel) =>
        channel == StationAiIntercomComponent.Channel ? HasIntercomAccess(user) : ent.Comp.SupportedChannels.Contains(channel);
    private static bool SupportsIntercomChannel(Entity<IntercomComponent> ent, ProtoId<RadioChannelPrototype> channel) =>
        channel == StationAiIntercomComponent.Channel || ent.Comp.SupportedChannels.Contains(channel);

    private void RefreshIntercomDevices(Entity<IntercomComponent> ent)
    {
        if (TryComp<RadioSpeakerComponent>(ent, out var speaker) &&
            TryComp<ActiveRadioComponent>(ent, out var radio))
        {
            radio.Channels.Clear();
            radio.Channels.UnionWith(speaker.Channels);
        }

        if (TryComp<RadioMicrophoneComponent>(ent, out var microphone))
            RefreshMicrophoneRange((ent.Owner, microphone));
    }

    public void RefreshMicrophoneRange(Entity<RadioMicrophoneComponent> ent)
    {
        if (!TryComp<ActiveListenerComponent>(ent, out var listener))
            return;

        var range = GetMicrophoneListenRange(ent);
        if (listener.Range == range)
            return;

        listener.Range = range;
        Dirty(ent, listener);
    }

    private float GetMicrophoneListenRange(Entity<RadioMicrophoneComponent> ent)
    {
        var ev = new RadioMicrophoneRangeEvent(ent.Comp.ListenRange);
        RaiseLocalEvent(ent, ref ev);
        return ev.Range;
    }
}
