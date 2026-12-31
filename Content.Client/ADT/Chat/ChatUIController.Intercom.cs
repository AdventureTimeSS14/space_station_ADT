using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Chat;
using Content.Shared.Radio;

namespace Content.Client.UserInterface.Systems.Chat;

public sealed partial class ChatUIController
{
    internal RadioChannelPrototype? IntercomChannel { get; private set; }

    internal void UpdateIntercomChannel(EntityUid? owner = null, bool connected = false)
    {
        if (owner != null && owner != _player.LocalEntity)
            return;

        if (owner == null)
            connected = EntityManager.HasComponent<StationAiIntercomComponent>(_player.LocalEntity);

        if (connected == (IntercomChannel != null))
            return;

        IntercomChannel = connected ? _prototypeManager.Index(StationAiIntercomComponent.Channel) : null;
        if (!connected)
        {
            foreach (var chat in _chats)
            {
                var input = chat.ChatInput;
                if (input.ChannelSelector.SelectedRadio == null)
                    continue;

                if (!string.IsNullOrWhiteSpace(input.Input.Text) && SplitInputContents(input.Input.Text).chatChannel == ChatSelectChannel.None)
                    input.Input.Text = input.ChannelSelector.PrefixRadioMessage(input.Input.Text);
                input.ChannelSelector.Select(MapLocalIfGhost(ChatSelectChannel.Local));
            }
        }

        if (owner != null)
            SelectableChannelsChanged?.Invoke(SelectableChannels);
    }
}
