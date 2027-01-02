using Content.Shared.Chat;
using Content.Shared.Radio;

namespace Content.Client.UserInterface.Systems.Chat.Controls;

public sealed partial class ChannelSelectorButton
{
    internal RadioChannelPrototype? SelectedRadio { get; private set; }

    private void OnChannelSelected(ChatSelectChannel channel, RadioChannelPrototype? radio)
    {
        if (Popup.Visible)
            Popup.Close();

        if (SelectedChannel == channel && SelectedRadio == radio)
            return;

        SelectedRadio = radio;
        SelectedChannel = channel;
        OnChannelSelect?.Invoke(channel);
    }

    internal string PrefixRadioMessage(string text) => SelectedRadio is { } radio
        ? $"{SharedChatSystem.RadioChannelPrefix}{radio.KeyCode} {text}"
        : $"{SharedChatSystem.RadioCommonPrefix}{text}";
}
