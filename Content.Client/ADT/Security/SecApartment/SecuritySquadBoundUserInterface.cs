using Content.Shared.ADT.Security.SecApartment;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.Security.SecApartment;

[UsedImplicitly]
public sealed class SecuritySquadBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private SecuritySquadWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<SecuritySquadWindow>();
        _window.OnMessage += SendMessage;
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is SecuritySquadState update)
            _window?.UpdateState(update);
    }
}
