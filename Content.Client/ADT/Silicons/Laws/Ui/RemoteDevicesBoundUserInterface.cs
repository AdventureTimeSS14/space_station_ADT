using Content.Client.ADT.Silicons.Laws.Ui;
using Content.Shared.ADT.Silicons.Borgs.Components;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.Silicons.Laws.Ui;

public sealed class RemoteDevicesBoundUserInterface : BoundUserInterface
{
    private RemoteDevicesMenu? _menu;

    public RemoteDevicesBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey) { }

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<RemoteDevicesMenu>();
        _menu.OnRemoteDeviceAction += OnRemoteDeviceAction;
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is RemoteDevicesBuiState devices)
            _menu?.Update(devices);
    }

    private void OnRemoteDeviceAction(RemoteDeviceActionMessage message)
    {
        SendMessage(message);

        if (message.ActionType == RemoteDeviceActionType.TakeControl)
            Close();
    }
}
