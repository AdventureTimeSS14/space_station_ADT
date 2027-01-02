using Content.Shared.Radio.Components;
using Content.Shared.Radio.EntitySystems;
using Robust.Client.Player;
using Robust.Shared.Utility;

namespace Content.Client.Radio.Ui;

public sealed partial class IntercomMenu
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IPlayerManager _players = default!;

    private void InitializeAiChannel()
    {
        ChannelOptions.OnItemSelected += args =>
        {
            if (!_channels.TryGetValue(args.Id, out var proto))
                return;

            ChannelOptions.SelectId(args.Id);
            OnChannelSelected?.Invoke(proto);
        };
    }

    public void Update(Entity<IntercomComponent> entity)
    {
        MicButton.Pressed = entity.Comp.MicrophoneEnabled;
        SpeakerButton.Pressed = entity.Comp.SpeakerEnabled;

        var channels = _entities.System<SharedRadioDeviceSystem>().GetIntercomChannels(entity, _players.LocalEntity);
        var available = channels.Count;
        if (entity.Comp.CurrentChannel is { } current && !channels.Contains(current))
            channels.Add(current);

        MicButton.Disabled = channels.Count == 0;
        SpeakerButton.Disabled = channels.Count == 0;
        ChannelOptions.Disabled = available == 0;

        ChannelOptions.Clear();
        _channels.Clear();
        for (var i = 0; i < channels.Count; i++)
        {
            var channel = channels[i];
            if (!_prototype.Resolve(channel, out var prototype))
                continue;

            var index = _channels.Count;
            _channels.Add(channel);
            ChannelOptions.AddItem(Loc.GetString(prototype.Name), index);
            ChannelOptions.SetItemDisabled(index, i >= available);

            if (channel == entity.Comp.CurrentChannel)
                ChannelOptions.Select(index);
        }

        if (_channels.Count == 0)
        {
            ChannelOptions.AddItem(Loc.GetString("intercom-options-none"), 0);
            ChannelOptions.Select(0);
        }
    }
}
