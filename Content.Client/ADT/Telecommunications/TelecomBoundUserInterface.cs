using Content.Shared.ADT.Telecommunications;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.Telecommunications;

public sealed class TelecomBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private TelecomWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<TelecomWindow>();
        _window.OnAction += message => SendMessage(message);
        if (State is TelecomUiState state) _window.UpdateState(state);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is TelecomUiState telecom) _window?.UpdateState(telecom);
    }
}
