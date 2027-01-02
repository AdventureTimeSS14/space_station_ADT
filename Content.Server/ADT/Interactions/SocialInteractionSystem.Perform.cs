using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Shared.ADT.Components.PickupHumans;
using Content.Shared.ADT.Emoting;
using Content.Shared.ADT.Interactions;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Players.RateLimiting;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Interactions;

public sealed partial class SocialInteractionSystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;

    private bool TryPerform(Entity<SocialPanelComponent> user, EntityUid target, string key, bool hidden,
        SocialPanelEui? panel = null, string? expectedRevision = null)
    {
        if (_timing.CurTime < user.Comp.NextAction)
            return false;

        if (!TryGetContext(user, target, out var context))
        {
            panel?.Close();
            return false;
        }

        if (!TrySelect(context, user.Comp, key, out var selected) || panel == null && !CanBind(selected))
        {
            _popup.PopupEntity(Loc.GetString("adt-social-unavailable"), user, user);
            if (panel != null)
                MarkPanelDirty(panel, true);
            return false;
        }

        if (panel != null && selected.Custom is { } custom &&
            (expectedRevision == null || custom.Revision() != expectedRevision))
        {
            _popup.PopupEntity(Loc.GetString("adt-social-unavailable"), user, user);
            MarkPanelDirty(panel, true);
            return false;
        }

        if (_chatManager.HandleRateLimit(Comp<ActorComponent>(user).PlayerSession) != RateLimitStatus.Allowed ||
            !PerformSelected(user, target, key, hidden, selected, panel))
            return false;

        StartActionCooldown(user.Comp);
        return true;
    }

    private void StartActionCooldown(SocialPanelComponent comp)
    {
        var now = _timing.CurTime;
        comp.NextAction = now + Rules.ActionCooldown;
        foreach (var action in comp.QuickActions.Values)
            _quickActions.SetCooldown(action, now, comp.NextAction);
    }

    private bool PerformSelected(EntityUid user, EntityUid target, string key, bool hidden,
        in Selection selected, SocialPanelEui? panel)
    {
        if (selected.Emote is { } emote)
            return TryPerformEmote(user, emote, key, hidden);

        if (selected.Custom is { } custom)
        {
            DisplayCustom(user, target, custom, key, hidden);
            return true;
        }

        if (selected.Action is not { } action)
            return false;
        if (action.Carry != null)
            return panel != null && TryStartCarry(panel, action, hidden);
        if (selected.Gesture is { } gesture)
            return panel != null && TryGesture(panel, action, gesture, hidden);

        DisplayAction(user, target, action, hidden);
        return true;
    }

    private bool TryStartCarry(SocialPanelEui panel, SocialInteractionPrototype action, bool hidden)
    {
        var ev = new SocialCarryDoAfterEvent { Action = action.ID, Hidden = hidden };
        var delay = Comp<PickupHumansComponent>(panel.Target).PickupTime;
        var args = new DoAfterArgs(EntityManager, panel.User, delay, ev, panel.User, target: panel.Target)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = true,
        };
        if (!_doAfter.TryStartDoAfter(args))
            return false;

        Display(panel.User, panel.Target, action.ID + ":start", hidden, null, (user, target) =>
            Loc.GetString("adt-social-carry-start", ("user", user), ("target", target)));
        return true;
    }

    private void OnCarryFinished(Entity<SocialPanelComponent> ent, ref SocialCarryDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Args.Target is not { } target ||
            !TryGetContext(ent, target, out var context) || !context.CanAct ||
            !ProtoMan.TryIndex(args.Action, out var action) || action.Carry is not { } carry ||
            !MeetsCarryRequirements(context, action) ||
            !_pickup.Pickup(ent, target, carry.Hands, carry.FaceToFace))
            return;

        args.Handled = true;
        DisplayAction(ent.Owner, target, action, args.Hidden);
    }

    private void TryReact(EntityUid initiator, EntityUid responder, SocialInteractionPrototype action, bool hidden)
    {
        if (action.Reaction == SocialReaction.None || !TryComp<SocialPanelComponent>(responder, out var comp) || !comp.AllowCustom ||
            !comp.Reactions.TryGetValue(action.Reaction, out var response) ||
            !TryComp<SocialPanelComponent>(initiator, out var other) || !other.AllowCustom ||
            _timing.CurTime < comp.NextReaction || !_mobs.IsAlive(responder) || !_blocker.CanEmote(responder))
            return;

        var (reaction, isPrivate) = response;
        if ((GetCapabilities(responder) & reaction.User) != reaction.User ||
            (GetCapabilities(initiator) & reaction.Target) != reaction.Target ||
            !TryComp<ActorComponent>(responder, out var actor) ||
            _chatManager.HandleRateLimit(actor.PlayerSession) != RateLimitStatus.Allowed)
            return;

        comp.NextReaction = _timing.CurTime + Rules.ReactionCooldown;
        DisplayCustom(responder, initiator, reaction, $"reaction:{action.ID}:{reaction.Id}", hidden || isPrivate);
    }

    private void DisplayCustom(EntityUid user, EntityUid target, CustomInteraction custom, string key, bool hidden)
    {
        var variant = _random.Pick(custom.Variants());
        var sound = custom.Sounds.Count == 0 ? null : _sounds.GetSound(_random.Pick(custom.Sounds));
        Display(user, target, key, hidden, sound, (from, to) => CustomInteraction.Format(variant, from, to));
    }

    private void DisplayAction(EntityUid user, EntityUid target, SocialInteractionPrototype action, bool hidden,
        HandEmotePrototype? gesture = null)
    {
        var replacement = Comp<SocialPanelComponent>(user).Overrides.GetValueOrDefault(action.ID);
        var sound = PickSound(replacement) ?? gesture?.Sound ?? (action.SoundId is { } id ? ProtoMan.Index(id).Sound : action.Sound);
        var variant = PickText(replacement);
        var message = variant == null ? _random.Pick(action.Messages) : default;
        Display(user, target, action.ID, hidden, sound, (from, to) => variant != null
                ? CustomInteraction.Format(variant, from, to)
                : Loc.GetString(message, ("user", from), ("target", to)),
            gesture != null ? target : null, action.Range);
        TryReact(user, target, action, hidden);
    }

    private string? PickText(SocialActionOverride? value) =>
        value is { Message.Length: > 0 } ? _random.Pick(value.Variants()) : null;

    private SoundSpecifier? PickSound(SocialActionOverride? value) =>
        value is { Sounds.Count: > 0 } ? _sounds.GetSound(_random.Pick(value.Sounds)) : null;

    private void LogSocial(EntityUid user, EntityUid target, string key, bool hidden, string text) =>
        _adminLog.Add(LogType.Chat, LogImpact.Low,
            $"{user} used social interaction {key} on {target} (hidden: {hidden}): {text}");

    private void Display(EntityUid user, EntityUid target, string key, bool hidden,
        SoundSpecifier? sound, Func<string, string, string> format, EntityUid? soundSource = null,
        int? targetRange = null, EntityUid? source = null)
    {
        if (!TryComp<ActorComponent>(user, out var sender))
            return;

        var speaker = source ?? user;
        var rules = Rules;
        var prefix = hidden && rules.HiddenPrefixes.Count != 0 ? Loc.GetString(_random.Pick(rules.HiddenPrefixes)) + " " : string.Empty;
        string TextFor(EntityUid viewer)
        {
            var from = Identity.Name(speaker, EntityManager, viewer);
            return prefix + format(from, user == target ? from : Identity.Name(target, EntityManager, viewer));
        }

        var senderText = TextFor(user);
        LogSocial(user, target, key, hidden, senderText);

        void Send(ICommonSession session)
        {
            if (session.AttachedEntity is not { } viewer)
                return;

            var plain = viewer == user ? senderText : TextFor(viewer);
            var wrapped = Loc.GetString("adt-social-chat", ("message", FormattedMessage.EscapeText(plain)));
            _chatManager.ChatMessageToOne(ChatChannel.Emotes, plain, wrapped, speaker, false,
                session.Channel, author: sender.PlayerSession.UserId);
        }

        if (hidden)
        {
            Send(sender.PlayerSession);
            var filter = Filter.SinglePlayer(sender.PlayerSession);
            if (target != user && TryComp<ActorComponent>(target, out var actor))
            {
                Send(actor.PlayerSession);
                filter.AddPlayer(actor.PlayerSession);
            }

            if (sound != null)
                _audio.PlayGlobal(sound, filter, false);
            return;
        }

        var reach = targetRange is { } tiles && tiles > rules.MessageRange ? MathF.BitIncrement(tiles) : rules.MessageRange;
        foreach (var (session, data) in _chat.GetRecipients(user, reach))
        {
            if (data.Range < 0 || data.HideChatOverride == true || session.AttachedEntity is not { } listener)
                continue;

            var range = listener == target ? reach : rules.MessageRange;
            if (data.Range >= range || !_chat.HasLineOfSight(listener, user, range))
                continue;
            Send(session);
        }

        if (sound != null)
            _audio.PlayPvs(sound, soundSource ?? user);
    }
}
