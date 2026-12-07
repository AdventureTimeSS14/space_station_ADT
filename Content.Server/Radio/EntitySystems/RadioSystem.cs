using Content.Server.Administration.Logs;
//adt-tweak-start
using Content.Server.ADT.Telecommunications;
using Content.Shared.ADT.Telecommunications;
//adt-tweak-end
using Content.Server.ADT.StationAi; // ADT-Tweak
using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Server.Ghost;
// Radio infrastructure dependencies are handled by TelecomCoreSystem. //adt-tweak
using Content.Shared.ADT.Radio.Components;
using Content.Shared.ADT.Radio.EntitySystems;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Radio.EntitySystems;
using Content.Shared.Speech;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes; // ADT-Tweak
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Replays;
using Robust.Shared.Utility;
using Content.Server.ADT.Language;  // ADT Languages
using Content.Server.ADT.TTS;
using Content.Shared.ADT.Language;  // ADT Languages
using Content.Shared.ADT.Loudspeaker.Events;
using Content.Shared.ADT.TenCodes;
using Content.Shared.ADT.TTS;

namespace Content.Server.Radio.EntitySystems;

/// <inheritdoc/>
public sealed partial class RadioSystem : SharedRadioSystem
{
    //adt-tweak-start
    [Dependency] private TelecomCoreSystem _telecomCore = default!;
    [Dependency] private HeadsetLogSystem _headsetLogs = default!;
    //adt-tweak-end
    [Dependency] private INetManager _netMan = default!;
    [Dependency] private IReplayRecordingManager _replay = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private LanguageSystem _language = default!;  // ADT Languages
    [Dependency] private SharedRadioJobIconSystem _radioJobIcon = default!; // ADT-Tweak
    [Dependency] private AiEyeTeleportSystem _aiEyeTeleport = default!; // ADT-Tweak
    [Dependency] private ADTTenCodeSystem _tenCode = default!; // ADT-Tweak
    [Dependency] private ADT.Deafness.ADTDeafnessSystem _deafness = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private GhostSystem _ghost = default!;
    [Dependency] private EntityQuery<TelecomExemptComponent> _exemptQuery = default!;

    // set used to prevent radio feedback loops.
    private readonly HashSet<string> _messages = new();

    private EntityQuery<RadioJobIconComponent> _radioJobIconQuery; // ADT-Tweak

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<IntrinsicRadioReceiverComponent, RadioReceiveEvent>(OnIntrinsicReceive);
        SubscribeLocalEvent<IntrinsicRadioTransmitterComponent, EntitySpokeEvent>(OnIntrinsicSpeak);

        _radioJobIconQuery = GetEntityQuery<RadioJobIconComponent>(); // ADT-Tweak
    }

    private void OnIntrinsicSpeak(EntityUid uid, IntrinsicRadioTransmitterComponent component, EntitySpokeEvent args)
    {
        if (args.Channel != null && component.Channels.Contains(args.Channel.ID))
        {
            SendRadioMessage(uid, args.Message, args.Channel, uid);
            args.Channel = null; // prevent duplicate messages from other listeners.
        }
    }

    private void OnIntrinsicReceive(EntityUid uid, IntrinsicRadioReceiverComponent component, ref RadioReceiveEvent args)
    {
        if (!TryComp(uid, out ActorComponent? actor))
            return;

        // ADT-Tweak start
        var chatMsg = _language.CanUnderstand(uid, args.Language)
            ? args.ChatMsg
            : args.UnknownLanguageChatMsg;

        if (_deafness.TryInterceptRadio(uid, actor.PlayerSession, args.Message, args.MessageSource))
            return;

        chatMsg = _aiEyeTeleport.TryAddRadioEyeLink(uid, chatMsg, args.MessageSource) ?? chatMsg;
        // ADT-Tweak end

        var msg = chatMsg;
        if (_ghost.CanGhostWarp(actor.PlayerSession, out _))
        {
            msg = new MsgChatMessage
            {
                Message = new ChatMessage(chatMsg.Message)
                {
                    WrappedMessage = _chatManager.PrependFollowButtonIfAppropriate(
                        chatMsg.Message.WrappedMessage,
                        args.MessageSource,
                        actor.PlayerSession.Channel),
                },
            };
        }

        _netMan.ServerSendMessage(msg, actor.PlayerSession.Channel);
    }

/// <inheritdoc/>
    public override void SendRadioMessage(EntityUid messageSource, string message, RadioChannelPrototype channel, EntityUid radioSource, bool escapeMarkup = true)
    {
        //adt-tweak-start
        // TODO if radios ever garble / modify messages, feedback-prevention needs to be handled better than this.
        if (!_messages.Add(message))
            return;

        try
        {
            // var name = TryComp(messageSource, out VoiceMaskComponent? mask) && mask.Enabled
            //     ? mask.VoiceName
            //     : MetaData(messageSource).EntityName;                                        // ADT Закоментировал чтобы не было ошибок
            var originalName = MetaData(messageSource).EntityName;
            var evt = new TransformSpeakerNameEvent(messageSource, originalName);
            RaiseLocalEvent(messageSource, evt);

            var sourceMapId = Transform(radioSource).MapID;
            var sourceServerExempt = _exemptQuery.HasComp(radioSource);
            var needsTelecom = !channel.LongRange && !sourceServerExempt;
            TelecomSettings? telecomSettings = null;
            var reachableMaps = needsTelecom
                ? _telecomCore.GetRoute(sourceMapId, channel.ID, evt.VoiceName, out telecomSettings, originalName)
                : null;
            var language = _language.GetCurrentLanguage(messageSource);
            var convertedByCore = false;
            if (telecomSettings?.Language is { } converted &&
                _prototype.TryIndex<LanguagePrototype>(converted, out var convertedLanguage) &&
                TelecomCoreSystem.IsSupportedConversionLanguage(convertedLanguage))
            {
                language = convertedLanguage;
                convertedByCore = true;
            }
            var languageStyle = language.LanguageType;
            // Natural non-radio speech keeps its old path. A core transcodes only into languages allowed by the server policy.
            if (languageStyle is not Generic && !convertedByCore)
                return;

            var name = evt.VoiceName;
            name = FormattedMessage.EscapeText(name);

            SpeechVerbPrototype speech;
            if (evt.SpeechVerb != null && ProtoMan.Resolve(evt.SpeechVerb, out var evntProto))
                speech = evntProto;
            else
                speech = _chat.GetSpeechVerb(messageSource, message);

            // ADT-tweak-start
            int? loudSpeakFont = null;

            var getLoudspeakerEv = new GetLoudspeakerEvent();
            RaiseLocalEvent(messageSource, ref getLoudspeakerEv);

            if (getLoudspeakerEv.Loudspeakers != null)
            {
                foreach (var loudspeaker in getLoudspeakerEv.Loudspeakers)
                {
                    var loudSpeakerEv = new GetLoudspeakerDataEvent();
                    RaiseLocalEvent(loudspeaker, ref loudSpeakerEv);

                    if (loudSpeakerEv.IsActive && loudSpeakerEv.AffectRadio)
                    {
                        loudSpeakFont = loudSpeakerEv.FontSize;
                        break;
                    }
                }
            }
    // ADT-Tweak-end

            var content = escapeMarkup
                ? FormattedMessage.EscapeText(message)
                : message;

            content = ADTSpeechStress.Strip(content); // ADT-Tweak

            // ADT Languages start
            // Do not invoke Speak() on collective/emote languages: this is still a radio packet,
            // not a second broadcast through their native channels. Preserve the selected language ID.
            var fallback = (Generic) _prototype.Index<LanguagePrototype>("Universal").LanguageType;
            var replacements = languageStyle switch
            {
                Generic generic => generic.Replacement,
                Emotes emotes => emotes.Replacement,
                _ => fallback.Replacement
            };
            var syllables = languageStyle is Generic g && g.ObfuscateSyllables;
            var replaceEntire = languageStyle is not Generic || ((Generic) languageStyle).ReplaceEntireMessage;
            var languageEncodedContent = _language.ObfuscateMessage(messageSource, content, replacements, syllables, replaceEntire);

            if (languageStyle.Color != null)
            {
                content = $"[color={languageStyle.Color.Value.ToHex()}]{FormattedMessage.EscapeText(content)}[/color]";
                languageEncodedContent = $"[color={languageStyle.Color.Value.ToHex()}]{FormattedMessage.EscapeText(languageEncodedContent)}[/color]";
            }

            List<string> verbStrings = speech.SpeechVerbStrings;
            bool verbsReplaced = false;
            foreach (var str in ILanguageType.SpeechSuffixes)
            {
                if (message.EndsWith(Loc.GetString(str)) && languageStyle.SuffixSpeechVerbs.TryGetValue(str, out var strings) && strings.Count > 0)
                {
                    verbStrings = strings;
                    verbsReplaced = true;
                }
            }

            if (!verbsReplaced && languageStyle.SuffixSpeechVerbs.TryGetValue("Default", out var defaultStrings) && defaultStrings.Count > 0)
                verbStrings = defaultStrings;
            // ADT Languages end

            content = _tenCode.Highlight(messageSource, content); // ADT-Tweak
            languageEncodedContent = _tenCode.Highlight(messageSource, languageEncodedContent); // ADT-Tweak

            var presentedName = name;
            var commandSizeIncrement = 0;
            if (telecomSettings != null)
            {
                var style = telecomSettings.NameColor || telecomSettings.CommandBold
                    ? _telecomCore.GetJobStyle(messageSource)
                    : (Color: (Color?) null, Command: false);
                presentedName = TelecomCoreSystem.FormatSpeaker(evt.VoiceName, style.Color, telecomSettings);
                if (telecomSettings.CommandBold && style.Command)
                {
                    // Keep the existing bold face; the client adds a 0.5 px same-colour stroke.
                    commandSizeIncrement = 1;
                    content = $"[bold][telecomcommand]{content}[/telecomcommand][/bold]";
                    languageEncodedContent = $"[bold][telecomcommand]{languageEncodedContent}[/telecomcommand][/bold]";
                }
            }
            var nameWithIcon = telecomSettings?.ShowJobIcons == false
                ? presentedName
                : GetWrappedNameWithJobIcon(messageSource, presentedName, telecomSettings?.JobIconAtEnd == true); // ADT-Tweak

            var wrappedMessage = Loc.GetString("chat-radio-message-wrap",   // ADT Languages tweak - remove bold
                ("color", channel.Color),
                ("fontType", languageStyle.Font ?? speech.FontId),    // ADT Languages tweak speech.FontId -> languageStyle.Font ?? speech.FontId
                ("fontSize", (loudSpeakFont ?? speech.FontSize) + commandSizeIncrement), // ADT-Tweak: loudspeaker font size override
                ("verb", Loc.GetString(_random.Pick(verbStrings))), // ADT Languages speech.SpeechVerbStrings -> verbStrings
                ("defaultFont", speech.FontId), // ADT Languages
                ("defaultSize", speech.FontSize + commandSizeIncrement),   // ADT Languages
                ("channel", $"\\[{channel.LocalizedName}\\]"),
                ("name", nameWithIcon), // ADT-Tweak
                ("message", content));

            // ADT Languages start
            var wrappedEncodedMessage = Loc.GetString("chat-radio-message-wrap",
                ("color", channel.Color),
                ("fontType", languageStyle.Font ?? speech.FontId),
                ("fontSize", (languageStyle.FontSize ?? speech.FontSize) + commandSizeIncrement),
                ("verb", Loc.GetString(_random.Pick(verbStrings))),
                ("defaultFont", speech.FontId),
                ("defaultSize", speech.FontSize + commandSizeIncrement),
                ("channel", $"\\[{channel.LocalizedName}\\]"),
                ("name", nameWithIcon), // ADT-Tweak
                ("message", languageEncodedContent));
            // ADT Languages end

            // most radios are relayed to chat, so lets parse the chat message beforehand
            var chat = new ChatMessage(
                ChatChannel.Radio,
                message,
                wrappedMessage,
                GetNetEntity(messageSource), // ADT-Tweak: NetEntity.Invalid -> отправитель, чтобы клиент отличал свои сообщения
                null);

            // ADT Languages start
            var encodedChat = new ChatMessage(
                ChatChannel.Radio,
                message,
                wrappedEncodedMessage,
                GetNetEntity(messageSource), // ADT-Tweak: NetEntity.Invalid -> отправитель
                null);
            // ADT Languages end

            var chatMsg = new MsgChatMessage { Message = chat };
            var encodedChatMsg = new MsgChatMessage { Message = encodedChat };  // ADT Languages

            var ev = new RadioReceiveEvent(message, messageSource, channel, radioSource, chatMsg, encodedChatMsg, language);    // ADT Languages

            var sendAttemptEv = new RadioSendAttemptEvent(channel, radioSource);
            RaiseLocalEvent(ref sendAttemptEv);
            RaiseLocalEvent(radioSource, ref sendAttemptEv);
            var canSend = !sendAttemptEv.Cancelled;
            if (canSend && reachableMaps is { Count: > 0 } && HasComp<HeadsetComponent>(radioSource))
                _headsetLogs.Record(reachableMaps, channel, evt.VoiceName, message);

            var ttsReceivers = new List<EntityUid>(); // ADT-Tweak
            var radioQuery = EntityQueryEnumerator<ActiveRadioComponent, TransformComponent>();
            while (canSend && radioQuery.MoveNext(out var receiver, out var radio, out var transform))
            {
                if (!radio.ReceiveAllChannels)
                {
                    if (!radio.Channels.Contains(channel.ID) || (TryComp<IntercomComponent>(receiver, out var intercom) &&
                                                                 !intercom.SupportedChannels.Contains(channel.ID)))
                        continue;
                }

                if (!channel.LongRange && !radio.GlobalReceive &&
                    (needsTelecom ? !reachableMaps!.Contains(transform.MapID) : transform.MapID != sourceMapId))
                    continue;

                // don't need telecom server for long range channels or handheld radios and intercoms
                if (needsTelecom && reachableMaps!.Count == 0)
                    continue;

                // check if message can be sent to specific receiver
                var attemptEv = new RadioReceiveAttemptEvent(channel, radioSource, receiver);
                RaiseLocalEvent(ref attemptEv);
                RaiseLocalEvent(receiver, ref attemptEv);
                if (attemptEv.Cancelled)
                    continue;

                // send the message
                RaiseLocalEvent(receiver, ref ev);
                ttsReceivers.Add(receiver); // ADT-Tweak
            }

            // ADT-Tweak-Start
            var ttsEv = new RadioSpokeEvent(messageSource, message, channel, ttsReceivers, language);
            RaiseLocalEvent(ref ttsEv);
            // ADT-Tweak-End

            if (name != Name(messageSource))
                _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Radio message from {ToPrettyString(messageSource):user} as {name} on {channel.LocalizedName}: {message}");
            else
                _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Radio message from {ToPrettyString(messageSource):user} on {channel.LocalizedName}: {message}");

            _replay.RecordServerMessage(chat);
        }
        finally
        {
            _messages.Remove(message);
        }
        //adt-tweak-end
    }

    // ADT-Tweak start
    /// <summary>
    ///     Gets the wrapped name with job icon markup using cached <see cref="RadioJobIconComponent"/>.
    ///     This is much faster than the previous implementation which did inventory scans on every radio message.
    /// </summary>
    private string GetWrappedNameWithJobIcon(EntityUid messageSource, string name, bool atEnd) //adt-tweak
    {
        string iconId;
        string jobName;

        if (_radioJobIconQuery.TryComp(messageSource, out var radioJobIcon))
        {
            iconId = radioJobIcon.JobIconId;
            jobName = radioJobIcon.JobName;
        }
        else
        {
            (iconId, jobName) = GetJobIconFallback(messageSource);
        }

        jobName = FormattedMessage.EscapeText(jobName);
        return Loc.GetString(atEnd ? "chat-radio-name-with-job-icon-after" : "chat-radio-name-with-job-icon", //adt-tweak
            ("iconId", iconId),
            ("jobName", jobName),
            ("name", name));
    }

    /// <summary>
    ///     Fallback job icon lookup for when RadioJobIconComponent doesn't exist yet.
    ///     This is only used as a safety net - normally the component should always exist.
    /// </summary>
    private (string iconId, string jobName) GetJobIconFallback(EntityUid entity)
    {
        return _radioJobIcon.GetJobIconPublic(entity);
    }
    // ADT-Tweak end

    // Keyed server lookup is handled by TelecomCoreSystem. //adt-tweak
}
