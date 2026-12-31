using Content.Server.ADT.Language;
using Content.Shared.ADT.Language;
using Content.Shared.ADT.TTS;
using Content.Shared.Chat;
using Content.Shared.Radio;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Speech;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.Radio.EntitySystems;

public sealed partial class RadioSystem
{
    internal RadioReceiveEvent CreateDirectedMessage(EntityUid source, RadioChannelPrototype channel,
        LanguagePrototype language, Generic gen, string name, string message, EntityUid? speaker = null)
    {
        var speech = _chat.GetSpeechVerb(speaker ?? source, message);
        var content = FormattedMessage.EscapeText(ADTSpeechStress.Strip(message));
        if (gen.Color is { } color)
            content = $"[color={color.ToHex()}]{content}[/color]";

        var verbs = gen.GetSpeechVerbs(message, speech);
        var escapedName = FormattedMessage.EscapeText(name);
        var wrapped = WrapRadioMessage(channel, gen, speech, escapedName, verbs, content, gen.FontSize);
        var chat = new MsgChatMessage { Message = new ChatMessage(ChatChannel.Radio, message, wrapped, GetNetEntity(source), null) };
        return new RadioReceiveEvent(message, source, channel, source, chat, chat, language)
        {
            Speaker = HasComp<StationAiHeldComponent>(source) ? (name, escapedName) : null,
        };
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
