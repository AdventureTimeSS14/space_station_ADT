using Content.Client.UserInterface.Systems.Chat.Widgets;
using Content.Shared.Chat;

namespace Content.Client.UserInterface.Systems.Chat;

public sealed partial class ChatUIController
{
    private static void PrepareAdtChatMessage(
        ChatBox box,
        ref ChatSelectChannel channel,
        ChatSelectChannel prefixChannel,
        ref string text)
    {
        if (prefixChannel != ChatSelectChannel.None)
            channel = prefixChannel;
        else if (channel == ChatSelectChannel.Radio)
            text = box.ChatInput.ChannelSelector.PrefixRadioMessage(text);
    }

    private bool TrySendAdtChatMessage(ChatBox box, ChatSelectChannel channel, string text)
    {
        return TrySendEmoteMode(box, channel, text) || TrySendCustomEmote(box, channel, text);
    }
}
