using System.Diagnostics.CodeAnalysis;
using Content.Server.ADT.Chat;
using Content.Server.ADT.Deafness;
using Content.Server.ADT.Language;
using Content.Server.Chat.Systems;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Content.Shared.ADT.InconnuOS;
using Content.Shared.Chat;
using Content.Shared.Popups;
using Content.Shared.Radio;
using Content.Shared.Strip.Components;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server.ADT.Arena;

public sealed partial class ADTArenaSystem
{
    [Dependency] private ADTDeafnessSystem _deafness = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private LanguageSystem _language = default!;

    private static readonly TimeSpan StripAlertCooldown = TimeSpan.FromSeconds(3);

    private void InitializeRealWorld()
    {
        SubscribeLocalEvent<ADTArenaAvatarComponent, ADTRedirectChatSourceEvent>(OnAvatarChat);
        SubscribeLocalEvent<ADTArenaPlayerComponent, HeadsetRadioReceiveRelayEvent>(OnPlayerRadio);
        SubscribeLocalEvent<ADTArenaPlayerComponent, BeforeGettingStrippedEvent>(OnPlayerStripped);
        SubscribeLocalEvent<ExpandICChatRecipientsEvent>(OnExpandChatRecipients);
    }

    private void OnAvatarChat(Entity<ADTArenaAvatarComponent> ent, ref ADTRedirectChatSourceEvent args)
    {
        if (ent.Comp.Player is { } player && HasComp<ADTArenaPlayerComponent>(player))
            args.Source = player;
    }

    private void OnExpandChatRecipients(ExpandICChatRecipientsEvent ev)
    {
        if (!TryComp<TransformComponent>(ev.Source, out var sourceXform))
            return;

        var whisper = Math.Abs(ev.VoiceRange - SharedChatSystem.WhisperMuffledRange) < 0.01f;

        var query = EntityQueryEnumerator<ADTArenaPlayerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var player, out var xform))
        {
            if (xform.MapID != sourceXform.MapID || !TryGetAvatarSession(player, out var session))
                continue;

            if (!sourceXform.Coordinates.TryDistance(EntityManager, xform.Coordinates, out var distance) || distance >= ev.VoiceRange)
                continue;

            var muffled = whisper && distance >= SharedChatSystem.WhisperClearRange;
            ev.Recipients[session] = new ChatSystem.ICChatRecipientData(distance, false, Muffled: muffled, Listener: uid);
        }
    }

    private void OnPlayerRadio(Entity<ADTArenaPlayerComponent> ent, ref HeadsetRadioReceiveRelayEvent args)
    {
        if (HasComp<ActorComponent>(ent) || !TryGetAvatarSession(ent.Comp, out var session))
            return;

        var radio = args.RelayedEvent;
        if (_deafness.TryInterceptRadio(ent.Owner, session, radio.Message, radio.MessageSource))
            return;

        var message = _language.CanUnderstand(ent.Owner, radio.Language) ? radio.ChatMsg : radio.UnknownLanguageChatMsg;
        _net.ServerSendMessage(message, session.Channel);
    }

    private void OnPlayerStripped(Entity<ADTArenaPlayerComponent> ent, ref BeforeGettingStrippedEvent args)
    {
        if (args.Stealth || _timing.CurTime < ent.Comp.NextStripAlert)
            return;

        ent.Comp.NextStripAlert = _timing.CurTime + StripAlertCooldown;

        var text = Loc.GetString("adt-arena-alert-stripped");

        if (ent.Comp.Avatar is { } avatar && !TerminatingOrDeleted(avatar))
            _popup.PopupEntity(text, avatar, avatar, PopupType.LargeCaution);

        if (ent.Comp.Console is { } console && !TerminatingOrDeleted(console))
            _ui.ServerSendUiMessage(console, ADTComputerUiKey.Key, new ADTArenaAlertMessage(text), ent.Owner);
    }

    private bool TryGetAvatarSession(ADTArenaPlayerComponent player, [NotNullWhen(true)] out ICommonSession? session)
    {
        session = null;

        if (player.Avatar is not { } avatar || !TryComp<ActorComponent>(avatar, out var actor))
            return false;

        session = actor.PlayerSession;
        return true;
    }
}
