using Content.Server.ADT.Chat;
using Content.Server.ADT.Language;
using Content.Server.ADT.TTS;
using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Server.Destructible;
using Content.Server.Power.Components;
using Content.Server.Radio.EntitySystems;
using Content.Server.Silicons.StationAi;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Mobs.Components;
using Content.Shared.Power;
using Content.Shared.Radio.Components;
using Content.Shared.Radio;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Speech;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

[ByRefEvent]
public readonly record struct StationAiIntercomTransmitEvent(string Message);

public sealed partial class StationAiEffectsSystem
{
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private RadioSystem _radio = default!;

    private (EntityUid Device, ICommonSession Sender)? _intercomReply;

    private void InitializeTelemetry()
    {
        SubscribeLocalEvent<StationAiBrainComponent, StationAiIntercomEvent>(OnIntercom);
        SubscribeLocalEvent<StationAiBrainComponent, StationAiPowerScanEvent>(OnPowerScan);
        SubscribeLocalEvent<StationAiBrainComponent, StationAiIntercomTransmitEvent>(OnIntercomTransmit);
        SubscribeLocalEvent<IntercomComponent, PowerChangedEvent>(OnIntercomPower);
        SubscribeLocalEvent<EntitySpokeEvent>(OnLocalSpeech);
        SubscribeLocalEvent<RadioSendAttemptEvent>(OnRadioSendAttempt);
        SubscribeLocalEvent<ExpandICChatRecipientsEvent>(ExcludeIntercomSender, after: [typeof(StationAiSystem)]);
    }

    private void OnRadioSendAttempt(ref RadioSendAttemptEvent args)
    {
        if (args.Channel.ID == StationAiIntercomComponent.Channel)
            args.Cancelled = true;
    }

    private void OnIntercomPower(Entity<IntercomComponent> ent, ref PowerChangedEvent args)
    {
        if (!args.Powered && Count<StationAiIntercomComponent>() > 0)
            UpdateIntercomLinks(ent.Owner);
    }

    internal void UpdateIntercomLinks(EntityUid? device = null)
    {
        var intercoms = EntityQueryEnumerator<StationAiIntercomComponent>();
        while (intercoms.MoveNext(out var brain, out var link))
        {
            if (!link.Running || device != null && device != link.Device || CanListen(brain, link.Device))
                continue;

            RemCompDeferred<StationAiIntercomComponent>(brain);
            SendTelemetry(brain, Loc.GetString("adt-ai-intercom-lost"));
        }
    }

    internal void SendTelemetry(EntityUid brain, string text)
    {
        if (TryComp<ActorComponent>(brain, out var actor))
            _chatManager.DispatchServerMessage(actor.PlayerSession, text, suppressLog: true);
    }

    private bool CanListen(EntityUid brain, EntityUid device) =>
        _projects.IsRunning(brain, AiProjectId.Intercom) &&
        TryComp<IntercomComponent>(device, out var intercom) && TryComp<RadioMicrophoneComponent>(device, out var mic) &&
        (!(intercom.RequiresPower || mic.PowerRequired) ||
            TryComp<ApcPowerReceiverComponent>(device, out var receiver) && receiver.Powered && !receiver.PowerDisabled) &&
        (!TryComp<DestructibleComponent>(device, out var structure) || !structure.IsBroken) && Visible(brain, device);

    private void OnIntercom(Entity<StationAiBrainComponent> ent, ref StationAiIntercomEvent args)
    {
        if (args.Handled)
            return;

        if (TryComp<StationAiIntercomComponent>(ent, out var current) && current.Device == args.Target)
        {
            RemComp<StationAiIntercomComponent>(ent);
            _popup.PopupEntity(Loc.GetString("adt-ai-intercom-stopped"), ent, ent);
        }
        else if (CanListen(ent, args.Target))
        {
            EnsureComp<StationAiIntercomComponent>(ent).Device = args.Target;
            _popup.PopupEntity(Loc.GetString("adt-ai-intercom-started"), ent, ent);
        }
        else
        {
            _popup.PopupEntity(Loc.GetString("adt-ai-intercom-failed"), ent, ent);
            return;
        }
        args.Handled = true;
    }

    private void OnIntercomTransmit(Entity<StationAiBrainComponent> brain, ref StationAiIntercomTransmitEvent args)
    {
        if (!TryComp<ActorComponent>(brain, out var actor) ||
            !TryComp<StationAiIntercomComponent>(brain, out var link) || !link.Running ||
            !CanListen(brain, link.Device) || !HasComp<RadioSpeakerComponent>(link.Device) ||
            !_blocker.CanSpeak(brain) || BroadcastLanguage(brain) is not { LanguageType: Generic gen } language)
        {
            _popup.PopupEntity(Loc.GetString("adt-ai-intercom-failed"), brain, brain);
            return;
        }

        foreach (var condition in language.Conditions)
        {
            if (!condition.RaiseOnListener && !condition.Condition(brain, null, EntityManager))
                return;
        }

        var text = _chat.TransformSpeech(brain, FormattedMessage.RemoveMarkupPermissive(args.Message));
        if (string.IsNullOrWhiteSpace(text))
            return;

        var radio = _radio.CreateDirectedMessage(brain, ProtoMan.Index(StationAiIntercomComponent.Channel),
            language, gen, Name(brain), text);
        _intercomReply = (link.Device, actor.PlayerSession);
        try
        {
            RaiseLocalEvent(link.Device, ref radio);
        }
        finally
        {
            _intercomReply = null;
        }
        RaiseLocalEvent(brain, ref radio);
        _adminLog.Add(LogType.Chat, LogImpact.Low, $"{ToPrettyString(brain):user} via {ToPrettyString(link.Device):target}: {text}");
    }

    private void ExcludeIntercomSender(ExpandICChatRecipientsEvent ev)
    {
        if (_intercomReply is { } reply && ev.Source == reply.Device)
            ev.Recipients.Remove(reply.Sender);
    }

    private void OnLocalSpeech(EntitySpokeEvent ev)
    {
        var query = EntityQueryEnumerator<StationAiIntercomComponent, ActorComponent>();
        while (query.MoveNext(out var brain, out _, out _))
        {
            if (IntercomMessage(brain, ev) is not { } feed)
                continue;

            var radio = feed.Radio;
            RaiseLocalEvent(brain, ref radio);
            if (!feed.Recognized)
                continue;

            var spoken = new RadioSpokeEvent(ev.Source, radio.Message, radio.Channel, [brain], ev.Language);
            RaiseLocalEvent(ref spoken);
        }
    }

    internal (RadioReceiveEvent Radio, bool Recognized)? IntercomMessage(EntityUid brain, EntitySpokeEvent ev)
    {
        if (!TryComp<StationAiIntercomComponent>(brain, out var link) || !link.Running ||
            !TryComp<StationAiProjectsComponent>(brain, out var data) ||
            ev.Source == brain || !ev.Language.Vocal || ev.Language.LanguageType is not Generic gen ||
            !TryComp<MobStateComponent>(ev.Source, out var state) ||
            _mob.IsDead(ev.Source, state) ||
            HasComp<RadioSpeakerComponent>(ev.Source) || _containers.IsEntityOrParentInContainer(ev.Source) ||
            !TryComp(link.Device, out TransformComponent? xform) || xform.GridUid is not { } grid ||
            Transform(ev.Source).GridUid != grid)
            return null;

        var whisper = ev.ObfuscatedMessage != null;
        var range = data.Modifier(AiModifier.Intercom) + data.Modifier(AiModifier.IntercomRange);
        var voiceRange = whisper ? SharedChatSystem.WhisperMuffledRange : SharedChatSystem.VoiceRange;
        if (!xform.Coordinates.TryDistance(EntityManager, Transform(ev.Source).Coordinates, out var distance) ||
            distance > range || distance >= voiceRange || !CanListen(brain, link.Device) ||
            !_chat.HasLineOfSight(link.Device, ev.Source, range) || !_languages.CanUnderstand(brain, ev.Language))
            return null;

        if (HasComp<ChatRequiresVisibilityComponent>(ev.Source) && TryComp<VisibilityComponent>(ev.Source, out var visibility) &&
            (!TryComp<EyeComponent>(brain, out var eye) || (eye.VisibilityMask & visibility.Layer) != visibility.Layer))
            return null;

        var listen = new ListenAttemptEvent(ev.Source);
        RaiseLocalEvent(link.Device, listen);
        if (listen.Cancelled)
            return null;

        var attempt = new CanReceiveChatMessageEvent(ev.Source, whisper);
        RaiseLocalEvent(brain, ref attempt);
        if (attempt.Cancelled)
            return null;
        foreach (var condition in ev.Language.Conditions)
        {
            if (condition.RaiseOnListener && !condition.Condition(brain, ev.Source, EntityManager))
                return null;
        }

        var muffled = whisper && distance >= SharedChatSystem.WhisperClearRange;
        var directRange = whisper && !muffled ? SharedChatSystem.WhisperClearRange : voiceRange;
        if (Transform(brain).Coordinates.TryDistance(EntityManager, Transform(ev.Source).Coordinates, out var direct) &&
            direct < directRange && _chat.HasLineOfSight(brain, ev.Source, voiceRange))
            return null;

        var text = FormattedMessage.RemoveMarkupPermissive(muffled ? ev.ObfuscatedMessage! : ev.Message);
        var recognized = !muffled && data.Modifier(AiModifier.VoicePrint) > 0;
        var speaker = Loc.GetString("adt-ai-project-intercom");
        if (recognized)
        {
            var name = new TransformSpeakerNameEvent(ev.Source, Name(ev.Source));
            RaiseLocalEvent(ev.Source, name);
            speaker = name.VoiceName;
        }
        if (data.Modifier(AiModifier.SoundBearing) > 0)
        {
            var offset = _transform.GetGridOrMapTilePosition(ev.Source) - _transform.GetGridOrMapTilePosition(link.Device);
            speaker = Loc.GetString("adt-ai-intercom-bearing", ("x", offset.X), ("y", offset.Y), ("speaker", speaker));
        }

        return (_radio.CreateDirectedMessage(link.Device, ProtoMan.Index(StationAiIntercomComponent.Channel),
            ev.Language, gen, speaker, text, recognized ? ev.Source : null), recognized);
    }
}
