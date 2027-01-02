using System.Linq;
using System.Text;
using Content.Shared.Chat;
using Content.Shared.Ghost.Components;
using Content.Shared.Players;
using Content.Shared.Speech.Prototypes;
using Robust.Shared.Console;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;
using Content.Shared.ADT.Language; // ADT-Tweak
using Content.Server.ADT.Chat; // ADT-Tweak

namespace Content.Server.Chat.Systems;

public sealed partial class ChatSystem
{
    public enum MessageRangeCheckResult // ADT-Tweak
    {
        Disallowed,
        HideChat,
        Full
    }

    /// <summary>
    ///     If hideChat should be set as far as replays are concerned.
    /// </summary>
    private bool MessageRangeHideChatForReplay(ChatTransmitRange range)
    {
        return range == ChatTransmitRange.HideChat;
    }

    /// <summary>
    ///     Checks if a target as returned from GetRecipients should receive the message.
    ///     Keep in mind data.Range is -1 for out of range observers.
    /// </summary>
    public MessageRangeCheckResult MessageRangeCheck(ICommonSession session, ICChatRecipientData data, ChatTransmitRange range) // ADT-Tweak
    {
        var initialResult = MessageRangeCheckResult.Full;
        switch (range)
        {
            case ChatTransmitRange.Normal:
                initialResult = MessageRangeCheckResult.Full;
                break;
            case ChatTransmitRange.GhostRangeLimit:
                initialResult = (data.Observer && data.Range < 0 && !_adminManager.IsAdmin(session)) ? MessageRangeCheckResult.HideChat : MessageRangeCheckResult.Full;
                break;
            case ChatTransmitRange.HideChat:
                initialResult = MessageRangeCheckResult.HideChat;
                break;
            case ChatTransmitRange.NoGhosts:
                initialResult = (data.Observer && !_adminManager.IsAdmin(session)) ? MessageRangeCheckResult.Disallowed : MessageRangeCheckResult.Full;
                break;
        }
        var insistHideChat = data.HideChatOverride ?? false;
        var insistNoHideChat = !(data.HideChatOverride ?? true);
        if (insistHideChat && initialResult == MessageRangeCheckResult.Full)
            return MessageRangeCheckResult.HideChat;
        if (insistNoHideChat && initialResult == MessageRangeCheckResult.HideChat)
            return MessageRangeCheckResult.Full;
        return initialResult;
    }

    // ADT-Tweak-Start
    public bool HasLineOfSight(EntityUid listener, EntityUid? source, float range = VoiceRange, bool ignoreWalls = false)
    {
        var ev = new ChatVisibilityCheckEvent(listener, source, range, ignoreWalls);
        RaiseLocalEvent(ref ev);
        return ev.Visible;
    }
    // ADT-Tweak-End

    /// <summary>
    ///     Sends a chat message to the given players in range of the source entity.
    /// </summary>
    public void SendInVoiceRange(ChatChannel channel, string message, string wrappedMessage, string wrappedLanguageMessage, EntityUid source, ChatTransmitRange range, NetUserId? author = null, ProtoId<LanguagePrototype>? language = null, bool ignoreLanguage = false, bool checkVisibility = true, bool ignoreWalls = false, string? unknownMessage = null, string? wrappedUnknownMessage = null, string? unknownLanguageMessage = null, string? wrappedUnknownLanguageMessage = null, string? languageMessage = null) // ADT-Tweak
    {
        var lang = language != null ? ProtoMan.Index(language.Value) : _language.GetCurrentLanguage(source);  // ADT-Tweak

        // ADT-Tweak start
        var broadcast = channel == ChatChannel.Local && _voiceBroadcast?.Source == source ? _voiceBroadcast : null;
        var sender = broadcast?.Anchor ?? source;
        var conditions = lang.Conditions;
        // ADT-Tweak end

        foreach (var (session, data) in GetRecipients(source, VoiceRange))
        {
            // ADT-Tweak-Start
            if (!TryGetListener(session, data, out var listener))
                continue;

            if (!ignoreLanguage && !MeetsListenerConditions(conditions, listener, source))
                continue;
            // ADT-Tweak-End

            var entRange = MessageRangeCheck(session, data, range);
            if (entRange == MessageRangeCheckResult.Disallowed)
                continue;
            var entHideChat = entRange == MessageRangeCheckResult.HideChat;

            // ADT-Tweak start
            void Send(string plain, string wrapped, bool obscured = false)
            {
                if (!entHideChat && broadcast is { } active)
                    active.Group.Add(session, sender, plain, wrapped, obscured, active.Projection);
                else
                    _chatManager.ChatMessageToOne(channel, plain, wrapped, sender, entHideChat, session.Channel,
                        author: author, broadcastProjection: broadcast?.Projection);
            }

            if (checkVisibility && !data.Observer && !HasLineOfSight(listener, source, ignoreWalls: ignoreWalls))
            {
                if (wrappedUnknownMessage != null)
                {
                    var unknownPlain = unknownMessage ?? string.Empty;
                    var unknownWrapped = wrappedUnknownMessage;
                    if (!ignoreLanguage && !_language.CanUnderstand(listener, lang))
                    {
                        unknownPlain = unknownLanguageMessage ?? unknownPlain;
                        unknownWrapped = wrappedUnknownLanguageMessage ?? wrappedUnknownMessage;
                    }

                    if (listener != source && _deafness.TryGetDeafenedMessage(listener, unknownPlain, out var deafenedUnknown))
                    {
                        Send(deafenedUnknown, deafenedUnknown, obscured: true);
                        continue;
                    }

                    Send(unknownPlain, unknownWrapped, obscured: true);
                }
                continue;
            }

            if (listener != source && _deafness.TryGetDeafenedMessage(listener, message, out var deafened))
            {
                Send(deafened, deafened);
                continue;
            }

            if (!ignoreLanguage && !_language.CanUnderstand(listener, lang))
            {
                Send(languageMessage ?? message, wrappedLanguageMessage);
                continue;
            }

            Send(message, wrappedMessage);
            // ADT-Tweak end
        }

        // ADT-Tweak start
        var hideInReplay = MessageRangeHideChatForReplay(range) || broadcast?.Group.RecordedInReplay == true;
        _replay.RecordServerMessage(new ChatMessage(channel, message, wrappedMessage, GetNetEntity(sender), null, hideInReplay)
        {
            BroadcastProjection = broadcast?.Projection,
        });
        if (broadcast is { } sent)
            sent.Group.RecordedInReplay = true;
        // ADT-Tweak end
    }

    /// <summary>
    ///     Returns true if the given player is 'allowed' to send the given message, false otherwise.
    /// </summary>
    private bool CanSendInGame(string message, IConsoleShell? shell = null, ICommonSession? player = null)
    {
        // Non-players don't have to worry about these restrictions.
        if (player == null)
            return true;

        var mindContainerComponent = player.ContentData()?.Mind;

        if (mindContainerComponent == null)
        {
            shell?.WriteError("You don't have a mind!");
            return false;
        }

        if (player.AttachedEntity is not { Valid: true } _)
        {
            shell?.WriteError("You don't have an entity!");
            return false;
        }

        return !_chatManager.MessageCharacterLimit(player, message);
    }

    // ADT-Tweak-Start
    private static readonly HashSet<string> AlertSkipWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "спс",
        "пж",
        "мб",
        "хз"
    };

    private static bool MessageContainsSkipWord(string message)
    {
        var words = message.Split(
            new[] { ' ', ',', '.', '!', '?', ';', ':', '"', '\'', '(', ')', '[', ']', '{', '}' },
            StringSplitOptions.RemoveEmptyEntries);
        return words.Any(w => AlertSkipWords.Contains(w));
    }
    // ADT-Tweak-End

    // ReSharper disable once InconsistentNaming
    public string SanitizeInGameICMessage(EntityUid source, string message, out string? emoteStr, bool capitalize = true, bool punctuate = false, bool capitalizeTheWordI = true) // ADT-Tweak
    {
        var newMessage = SanitizeMessageReplaceWords(message.Trim());

        // ADT-Tweak-Start
        if (message != newMessage &&
            HasComp<ActorComponent>(source) &&
            !MessageContainsSkipWord(message))
        {
            _chatManager.SendAdminAlert(
                $"Сущность {ToPrettyString(source)} применила слово из списка для замены: {message}");
        }
        // ADT-Tweak-End

        GetRadioKeycodePrefix(source, newMessage, out newMessage, out var prefix);

        // Sanitize it first as it might change the word order
        _sanitizer.TrySanitizeEmoteShorthands(newMessage, source, out newMessage, out emoteStr);

        if (capitalize)
            newMessage = SanitizeMessageCapital(newMessage);
        if (capitalizeTheWordI)
            newMessage = SanitizeMessageCapitalizeTheWordI(newMessage, "i");
        if (punctuate)
            newMessage = SanitizeMessagePeriod(newMessage);

        return prefix + newMessage;
    }

    // ADT-Tweak-Start
    public string SanitizeInGameICMessageLanguages(EntityUid source, string message, out string? emoteStr, bool capitalize = true, bool punctuate = false, bool capitalizeTheWordI = true)
    {
        var newMessage = message;
        GetRadioKeycodePrefix(source, newMessage, out newMessage, out var prefix);
        // Sanitize it first as it might change the word order
        _sanitizer.TrySanitizeEmoteShorthands(newMessage, source, out newMessage, out emoteStr);
        if (capitalize)
            newMessage = SanitizeMessageCapital(newMessage);
        if (capitalizeTheWordI)
            newMessage = SanitizeMessageCapitalizeTheWordI(newMessage, "i");
        if (punctuate)
            newMessage = SanitizeMessagePeriod(newMessage);
        return prefix + newMessage;
    }
    // ADT-Tweak-End

    private string SanitizeInGameOOCMessage(string message)
    {
        var newMessage = message.Trim();
        newMessage = FormattedMessage.EscapeText(newMessage);

        return newMessage;
    }

    public string TransformSpeech(EntityUid sender, string message)
    {
        var ev = new TransformSpeechEvent(sender, message);
        RaiseLocalEvent(sender, ev, true);

        return ev.Message;
    }

    public bool CheckIgnoreSpeechBlocker(EntityUid sender, bool ignoreBlocker)
    {
        if (ignoreBlocker)
            return ignoreBlocker;

        var ev = new CheckIgnoreSpeechBlockerEvent(sender, ignoreBlocker);
        RaiseLocalEvent(sender, ev, true);

        return ev.IgnoreBlocker;
    }

    private IEnumerable<INetChannel> GetDeadChatClients()
    {
        return Filter.Empty()
            .AddWhereAttachedEntity(HasComp<GhostComponent>)
            .Recipients
            .Union(_adminManager.ActiveAdmins)
            .Select(p => p.Channel);
    }

    private string SanitizeMessagePeriod(string message)
    {
        if (string.IsNullOrEmpty(message))
            return message;
        // Adds a period if the last character is a letter.
        if (char.IsLetter(message[^1]))
            message += ".";
        return message;
    }

    public static readonly ProtoId<ReplacementAccentPrototype>[] ChatSanitize_Accent = ["adt_chatsanitize", "chatsanitize"]; // ADT-Tweak

    public string SanitizeMessageReplaceWords(string message)
    {
        if (string.IsNullOrEmpty(message)) return message;

        var msg = message;

        // ADT-Tweak-Start
        foreach (var accent in ChatSanitize_Accent)
        {
            msg = _wordreplacement.ApplyReplacements(msg, accent);
        }
        // ADT-Tweak-End

        return msg;
    }

    /// <summary>
    ///     Returns list of players and ranges for all players withing some range. Also returns observers with a range of -1.
    /// </summary>
    public Dictionary<ICommonSession, ICChatRecipientData> GetRecipients(EntityUid source, float voiceGetRange) // ADT-Tweak
    {
        // TODO proper speech occlusion

        var recipients = new Dictionary<ICommonSession, ICChatRecipientData>();

        var transformSource = Transform(source);
        var sourceMapId = transformSource.MapID;
        var sourceCoords = transformSource.Coordinates;

        foreach (var player in _playerManager.Sessions)
        {
            if (player.AttachedEntity is not { Valid: true } playerEntity)
                continue;

            var transformEntity = Transform(playerEntity);

            if (transformEntity.MapID != sourceMapId)
                continue;

            var observer = _ghostHearingQuery.HasComponent(playerEntity);

            // ADT-Tweak-Start
            var range = voiceGetRange;
            if (TryComp<ChatModifierComponent>(playerEntity, out var modifier) && modifier.Modifiers.ContainsKey(ChatModifierType.Say))
                range = modifier.Modifiers[ChatModifierType.Say];

            var ev = new CanReceiveChatMessageEvent(source, false);
            RaiseLocalEvent(playerEntity, ref ev);
            if (ev.Cancelled)
                continue;
            // ADT-Tweak-End

            // even if they are a ghost hearer, in some situations we still need the range
            if (sourceCoords.TryDistance(EntityManager, transformEntity.Coordinates, out var distance) && distance < range) // ADT-Tweak
            {
                recipients.Add(player, new ICChatRecipientData(distance, observer));
                continue;
            }

            if (observer)
                recipients.Add(player, new ICChatRecipientData(-1, true));
        }

        RaiseLocalEvent(new ExpandICChatRecipientsEvent(source, voiceGetRange, recipients));
        return recipients;
    }

    public readonly record struct ICChatRecipientData(float Range, bool Observer, bool? HideChatOverride = null, bool Muffled = false, EntityUid? Listener = null) // ADT-Tweak
    {
    }

    public string ObfuscateMessageReadability(string message, float chance) // ADT-Tweak
    {
        var modifiedMessage = new StringBuilder(message);

        for (var i = 0; i < message.Length; i++)
        {
            if (char.IsWhiteSpace((modifiedMessage[i])))
            {
                continue;
            }

            if (_random.Prob(1 - chance))
            {
                modifiedMessage[i] = '~';
            }
        }

        return modifiedMessage.ToString();
    }

    public string BuildGibberishString(IReadOnlyList<char> charOptions, int length)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < length; i++)
        {
            sb.Append(_random.Pick(charOptions));
        }
        return sb.ToString();
    }
}
