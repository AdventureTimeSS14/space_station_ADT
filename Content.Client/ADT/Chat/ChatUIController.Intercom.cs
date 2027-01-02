using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Chat;
using Content.Shared.Radio;

namespace Content.Client.UserInterface.Systems.Chat;

public sealed partial class ChatUIController
{
    internal RadioChannelPrototype? IntercomChannel { get; private set; }

    internal void UpdateIntercomChannel()
    {
        var available = EntityManager.TryGetComponent<StationAiIntercomComponent>(_player.LocalEntity, out var access) &&
            access.LifeStage is ComponentLifeStage.Starting or ComponentLifeStage.Running;
        if (available == (IntercomChannel != null))
            return;

        IntercomChannel = available ? _prototypeManager.Index(StationAiIntercomComponent.Channel) : null;
        if (!available)
        {
            foreach (var chat in _chats)
            {
                var selector = chat.ChatInput.ChannelSelector;
                if (selector.SelectedRadio is { } radio && radio.ID == StationAiIntercomComponent.Channel)
                    selector.Select(MapLocalIfGhost(ChatSelectChannel.Local));
            }
        }

        SelectableChannelsChanged?.Invoke(SelectableChannels);
    }
}
