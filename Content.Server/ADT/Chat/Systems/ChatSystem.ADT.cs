using Content.Server.ADT.Chat;
using Content.Server.ADT.Silicons.StationAiOverhaul;
using Content.Shared.ADT.Language;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Chat;
using Content.Shared.Ghost;
using Content.Shared.Ghost.Components;
using Content.Shared.Radio;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.Chat.Systems;

public sealed partial class ChatSystem
{
    private (EntityUid Source, EntityUid Anchor, NetEntity? Projection, VoiceBroadcast Group)? _voiceBroadcast;

    private bool TryTransmitIntercom(EntityUid source, RadioChannelPrototype? channel, AlternativeSpeechEvent speech)
    {
        if (channel == null || channel.ID != StationAiIntercomComponent.Channel)
            return false;

        if (speech.Type == InGameICChatType.Speak && !string.IsNullOrWhiteSpace(speech.Message))
        {
            var transmission = new StationAiIntercomTransmitEvent(speech.Message);
            RaiseLocalEvent(source, ref transmission);
        }
        return true;
    }

    internal sealed class VoiceBroadcast(ChatSystem chat, string text, string name, LanguagePrototype language, bool persistent = false)
    {
        private readonly Dictionary<ICommonSession, Line> _lines = new();
        private readonly record struct Line(EntityUid Source, string Message, string Wrapped, bool Obscured, NetEntity? Projection);

        public bool RecordedInReplay;

        public void Speak(EntityUid source, EntityUid anchor)
        {
            var previous = chat._voiceBroadcast;
            chat._voiceBroadcast = (source, anchor, persistent ? chat.GetNetEntity(source) : null, this);
            try
            {
                chat.TrySendInGameICMessage(source, text, InGameICChatType.Speak, ChatTransmitRange.GhostRangeLimit,
                    hideLog: true, nameOverride: name, checkRadioPrefix: false, ignoreActionBlocker: true, language: language);
            }
            finally
            {
                chat._voiceBroadcast = previous;
            }
        }

        public void Add(ICommonSession session, EntityUid source, string message, string wrapped, bool obscured, NetEntity? projection)
        {
            var line = new Line(source, message, wrapped, obscured, projection);
            if (_lines.TryAdd(session, line))
                return;

            var previous = _lines[session];
            if (previous.Obscured && !obscured)
            {
                _lines[session] = line;
                line = previous;
            }

            Send(session, line, true);
        }

        public void Flush()
        {
            foreach (var (session, line) in _lines)
                Send(session, line, false);
        }

        private void Send(ICommonSession session, Line line, bool hideChat) =>
            chat._chatManager.ChatMessageToOne(ChatChannel.Local, line.Message, line.Wrapped, line.Source, hideChat,
                session.Channel, broadcastProjection: line.Projection);
    }

    private bool MeetsListenerConditions(ILanguageCondition[] conditions, EntityUid listener, EntityUid source)
    {
        foreach (var condition in conditions)
        {
            if (condition.RaiseOnListener && !condition.Condition(listener, source, EntityManager))
                return false;
        }

        return true;
    }

    public static bool TryGetListener(ICommonSession session, ICChatRecipientData data, out EntityUid listener)
    {
        if (data.Listener is { Valid: true } custom)
        {
            listener = custom;
            return true;
        }

        if (session.AttachedEntity is { Valid: true } attached)
        {
            listener = attached;
            return true;
        }

        listener = default;
        return false;
    }

        public Dictionary<ICommonSession, ICChatRecipientData> GetWhisperRecipients(EntityUid source, float clearRange, float muffledRange)
    {
        var recipients = new Dictionary<ICommonSession, ICChatRecipientData>();
        var ghostHearing = GetEntityQuery<GhostHearingComponent>();
        var xforms = GetEntityQuery<TransformComponent>();

        var transformSource = xforms.GetComponent(source);
        var sourceMapId = transformSource.MapID;
        var sourceCoords = transformSource.Coordinates;

        foreach (var player in _playerManager.Sessions)
        {
            if (player.AttachedEntity is not { Valid: true } playerEntity)
                continue;

            var transformEntity = xforms.GetComponent(playerEntity);

            if (transformEntity.MapID != sourceMapId)
                continue;

            if (ghostHearing.HasComponent(playerEntity))
            {
                recipients.Add(player, new ICChatRecipientData(-1, true));
                continue;
            }

            var entClearRange = clearRange;
            var entMuffledRange = muffledRange;

            if (TryComp<ChatModifierComponent>(playerEntity, out var modifier))
            {
                if (modifier.Modifiers.ContainsKey(ChatModifierType.WhisperClear))
                    entClearRange = modifier.Modifiers[ChatModifierType.WhisperClear];

                if (modifier.Modifiers.ContainsKey(ChatModifierType.WhisperMuffled))
                    entMuffledRange = modifier.Modifiers[ChatModifierType.WhisperMuffled];
            }


            // even if they are a ghost hearer, in some situations we still need the range
            if (sourceCoords.TryDistance(EntityManager, transformEntity.Coordinates, out var distance))
            {
                if (distance < entClearRange)
                {
                    recipients.Add(player, new ICChatRecipientData(distance, false, Muffled: false));
                    continue;
                }
                if (distance < entMuffledRange)
                {
                    recipients.Add(player, new ICChatRecipientData(distance, false, Muffled: true));
                    continue;
                }
            }
        }

        RaiseLocalEvent(new ExpandICChatRecipientsEvent(source, muffledRange, recipients));
        return recipients;
    }

    public void SendWhisper(
                            EntityUid source, ProtoId<LanguagePrototype> language, ChatTransmitRange range,
                            string message, string obfuscatedMessage,
                            string languageMessage, string obfuscatedLanguageMessage,
                            string wrappedMessage, string wrappedobfuscatedMessage, string wrappedUnknownMessage,
                            string wrappedLanguageMessage, string wrappedobfuscatedLanguageMessage, string wrappedUnknownLanguageMessage)
    {
        var lang = ProtoMan.Index(language);
        var conditions = lang.Conditions;

        foreach (var (session, data) in GetWhisperRecipients(source, WhisperClearRange, WhisperMuffledRange))
        {
            if (!TryGetListener(session, data, out var listener))
                continue;

            if (!data.Observer && !HasLineOfSight(listener, source, WhisperMuffledRange))
                continue;

            if (!MeetsListenerConditions(conditions, listener, source))
                continue;

            if (MessageRangeCheck(session, data, range) != MessageRangeCheckResult.Full)
                continue; // Won't get logged to chat, and ghosts are too far away to see the pop-up, so we just won't send it to them.

            var (plainMessage, plainObfuscatedMessage, langMessage, wrappedLangMessage, wrappedUnknownLangMessage) =
                    _language.CanUnderstand(listener, language) ?
                    (message, obfuscatedMessage, wrappedMessage, wrappedobfuscatedMessage, wrappedUnknownMessage) :
                    (languageMessage, obfuscatedLanguageMessage, wrappedLanguageMessage, wrappedobfuscatedLanguageMessage, wrappedUnknownLanguageMessage);

            if (!data.Muffled)
                _chatManager.ChatMessageToOne(ChatChannel.Whisper, plainMessage, langMessage, source, false, session.Channel);

            //If listener is too far, they only hear fragments of the message
            else if (_examineSystem.InRangeUnOccluded(source, listener, WhisperMuffledRange))
                _chatManager.ChatMessageToOne(ChatChannel.Whisper, plainObfuscatedMessage, wrappedLangMessage, source, false, session.Channel);

            //If listener is too far and has no line of sight, they can't identify the whisperer's identity
            else
                _chatManager.ChatMessageToOne(ChatChannel.Whisper, plainObfuscatedMessage, wrappedUnknownLangMessage, source, false, session.Channel);
        }
    }
}
