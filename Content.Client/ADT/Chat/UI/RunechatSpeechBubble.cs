using System.Numerics;
using Content.Client.Chat.UI;
using Content.Shared.Chat;
using Content.Shared.IdentityManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Chat.UI;

public sealed class RunechatSpeechBubble : SpeechBubble
{
    public const string StyleClassNormal = "runechat";
    public const string StyleClassLoud = "runechatLoud";
    public const int NormalSize = 12;
    public const int LoudSize = 18;

    private const string EmoteStyle = "emote";
    private const string LoocStyle = "looc";
    private const string SayStyle = "say";
    private const float DesignPixelsPerEm = 8f;
    private const float MaxBubbleWidth = 200;
    private static readonly TimeSpan FadeInTime = TimeSpan.FromSeconds(0.15);
    private static readonly Color LoocColor = Color.FromHex("#48d1cc");

    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IGameTiming _timing = default!;

    private TimeSpan _spawnTime;

    public RunechatSpeechBubble(ChatMessage message, EntityUid senderEntity, SpeechType type)
        : base(message, senderEntity, GetStyle(type))
    {
    }

    private static string GetStyle(SpeechType type)
    {
        return type switch
        {
            SpeechType.Emote => EmoteStyle,
            SpeechType.Looc => LoocStyle,
            _ => SayStyle,
        };
    }

    protected override Control BuildBubble(ChatMessage message, string speechStyleClass, Color? fontColor = null)
    {
        _spawnTime = _timing.RealTime;

        string text;
        Color color;
        var size = NormalSize;

        switch (speechStyleClass)
        {
            case EmoteStyle:
                text = "*" + FormattedMessage.RemoveMarkupPermissive(message.Message).Trim() + "*";
                color = GetNameColor(GetSpeakerName(message));
                break;
            case LoocStyle:
                text = $"{Loc.GetString("hud-chatbox-channel-LOOC")}: {FormattedMessage.RemoveMarkupPermissive(message.Message).Trim()}";
                color = LoocColor;
                break;
            default:
                var content = SharedChatSystem.GetStringInsideTag(message, "BubbleContent");
                if (content.Length == 0)
                    content = message.Message;

                if (content.Contains("[bold]"))
                    size = LoudSize;

                text = FormattedMessage.RemoveMarkupPermissive(content);
                color = GetNameColor(GetSpeakerName(message));
                break;
        }

        var msg = new FormattedMessage();
        msg.PushColor(color);
        msg.AddText(text.Trim());
        msg.Pop();

        var outline = size * 96f / 72f / DesignPixelsPerEm;
        var pad = MathF.Ceiling(outline);
        var label = new RichTextLabel
        {
            MaxWidth = MaxBubbleWidth,
            OutlineThicknessOverride = outline,
            OutlineColorOverride = Color.Black,
            Margin = new Thickness(pad, pad, pad, pad + 2),
            StyleClasses = { size == LoudSize ? StyleClassLoud : StyleClassNormal },
        };
        label.SetMessage(msg);

        return label;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        LayoutContainer.SetPosition(this, (Position * UIScale).Rounded() / UIScale);

        var fadeIn = (float) ((_timing.RealTime - _spawnTime).TotalSeconds / FadeInTime.TotalSeconds);
        if (fadeIn < 1f)
            Modulate = Modulate.WithAlpha(Modulate.A * fadeIn);
    }

    private string GetSpeakerName(ChatMessage message)
    {
        var header = FormattedMessage.RemoveMarkupPermissive(SharedChatSystem.GetStringInsideTag(message, "BubbleHeader")).Trim();
        if (header.Length > 0)
            return header;

        var sender = _entMan.GetEntity(message.SenderEntity);
        return _entMan.EntityExists(sender) ? Identity.Name(sender, _entMan) : string.Empty;
    }

    private static Color GetNameColor(string name)
    {
        var hash = 2166136261u;
        foreach (var c in name)
        {
            hash ^= c;
            hash *= 16777619u;
        }

        var hue = (hash % 360) / 360f;
        var saturation = 0.55f + ((hash >> 9) % 30) / 100f;
        var lightness = 0.65f + ((hash >> 17) % 15) / 100f;
        return Color.FromHsl(new Vector4(hue, saturation, lightness, 1f));
    }
}
