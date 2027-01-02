using Content.Server.ADT.Language;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.ADT.Language;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Speech;
using Robust.Shared.Random;

namespace Content.Server.Radio.EntitySystems;

public sealed partial class RadioSystem
{
    private bool IsTelecomExempt(EntityUid source, RadioChannelPrototype channel) =>
        _exemptQuery.HasComp(source) ||
        channel.ID == StationAiIntercomComponent.Channel && HasComp<StationAiBrainComponent>(source);

    private bool CanReceiveChannel(EntityUid receiver, ActiveRadioComponent radio, RadioChannelPrototype channel)
    {
        if (radio.ReceiveAllChannels)
            return true;

        if (!radio.Channels.Contains(channel.ID))
            return false;

        return !TryComp<IntercomComponent>(receiver, out var intercom) ||
            intercom.SupportedChannels.Contains(channel.ID) ||
            channel.ID == StationAiIntercomComponent.Channel && intercom.CurrentChannel == channel.ID;
    }

    private string WrapRadioMessage(RadioChannelPrototype channel, Generic gen, SpeechVerbPrototype speech,
        string name, List<string> verbStrings, string content, int? fontSize)
    {
        return Loc.GetString("chat-radio-message-wrap",
            ("color", channel.Color),
            ("fontType", gen.Font ?? speech.FontId),
            ("fontSize", fontSize ?? speech.FontSize),
            ("verb", Loc.GetString(_random.Pick(verbStrings))),
            ("defaultFont", speech.FontId),
            ("defaultSize", speech.FontSize),
            ("channel", $@"\[{channel.LocalizedName}\]"),
            ("name", name),
            ("message", content));
    }
}
