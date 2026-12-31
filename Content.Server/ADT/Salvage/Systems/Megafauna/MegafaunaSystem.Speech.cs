using Content.Server.Chat.Managers;
using Content.Shared.ADT.Salvage.Components;
using Content.Shared.Chat;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Salvage.Systems;

[ByRefEvent]
public readonly record struct MegafaunaSpokeEvent(string Message);

public sealed partial class MegafaunaSystem
{
    [Dependency] private IChatManager _chatManager = default!;

    public string? Say(EntityUid uid, string locId, int count = 1, bool force = false)
    {
        if (!TryComp<MegafaunaComponent>(uid, out var comp))
            return null;

        var now = _timing.CurTime;

        if (!force)
        {
            if (now < comp.NextSpeechTime)
                return null;

            if (!_random.Prob(comp.SpeechChance))
                return null;
        }

        comp.NextSpeechTime = now + comp.SpeechCooldown;

        var message = count > 1
            ? Loc.GetString($"{locId}-{_random.Next(1, count + 1)}")
            : Loc.GetString(locId);

        if (comp.SpeechUppercase)
            message = message.ToUpperInvariant();

        SpeakLine(uid, message, comp.SpeechFont, comp.SpeechFontSize, comp.SpeechColor, comp.SpeechBold);

        var ev = new MegafaunaSpokeEvent(message);
        RaiseLocalEvent(uid, ref ev);

        return message;
    }

    public void SpeakLine(
        EntityUid uid,
        string message,
        string font = "Blackcraft",
        int fontSize = 16,
        Color? color = null,
        bool bold = false)
    {
        if (!Exists(uid))
            return;

        var wrappedMessage = WrapLine(uid, message, font, fontSize, color, bold);

        _chat.SendInVoiceRange(
            ChatChannel.Local,
            message,
            wrappedMessage,
            wrappedMessage,
            uid,
            ChatTransmitRange.HideChat);
    }

    public void SpeakTo(EntityUid uid, string message, IEnumerable<EntityUid> listeners)
    {
        if (!TryComp<MegafaunaComponent>(uid, out var comp))
            return;

        var wrapped = WrapLine(uid, message, comp.SpeechFont, comp.SpeechFontSize, comp.SpeechColor, comp.SpeechBold);

        foreach (var listener in listeners)
        {
            if (TryComp<ActorComponent>(listener, out var actor))
                _chatManager.ChatMessageToOne(ChatChannel.Local, message, wrapped, uid, false, actor.PlayerSession.Channel);
        }
    }

    private string WrapLine(EntityUid uid, string message, string font, int fontSize, Color? color, bool bold)
    {
        var name = FormattedMessage.EscapeText(Name(uid));
        var styled = FormattedMessage.EscapeText(message);

        if (bold)
            styled = $"[bold]{styled}[/bold]";

        if (color is { } tint)
            styled = $"[color={tint.ToHex()}]{styled}[/color]";

        return Loc.GetString("chat-manager-entity-say-wrap-message",
            ("entityName", name),
            ("verb", Loc.GetString("chat-speech-verb-default")),
            ("fontType", font),
            ("fontSize", fontSize),
            ("defaultFont", "NotoSans"),
            ("defaultSize", 12),
            ("message", styled));
    }
}
