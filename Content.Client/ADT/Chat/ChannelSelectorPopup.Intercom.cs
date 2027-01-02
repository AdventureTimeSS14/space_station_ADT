using Content.Shared.Chat;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.UserInterface.Systems.Chat.Controls;

public sealed partial class ChannelSelectorPopup
{
    private Button? _intercom;

    private void AddIntercomChannel(ChatSelectChannel channels)
    {
        if ((channels & ChatSelectChannel.Radio) == 0 || _chatUIController.IntercomChannel is not { } radio)
            return;

        if (_intercom == null)
        {
            _intercom = new Button();
            _intercom.AddStyleClass(ChannelSelectorItemButton.StyleClassChatSelectorOptionButton);
            _intercom.OnPressed += _ =>
            {
                if (_chatUIController.IntercomChannel is not { } channel)
                    return;

                _chatUIController.HandleEmoteModeSelectorPressed(ChatSelectChannel.Radio);
                Select(ChatSelectChannel.Radio, channel);
            };
        }

        _intercom.Text = Loc.GetString("hud-chatbox-select-name-prefixed", ("name", radio.LocalizedName),
            ("prefix", $"{SharedChatSystem.RadioChannelPrefix}{radio.KeyCode}"));
        _intercom.Modulate = radio.Color;
        _channelSelectorHBox.AddChild(_intercom);
    }
}
