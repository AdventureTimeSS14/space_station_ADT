using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.Silicons.StationAiOverhaul.UI;

public sealed class AiProjectsBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private AiProjectsWindow? _window;

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);
        if (!IsOpened || message is not AiProjectsUpdateMessage projects)
            return;

        if (_window == null)
        {
            _window = this.CreateWindow<AiProjectsWindow>();
            _window.Panel.OnCommand += SendMessage;
        }

        _window.Panel.UpdateState(projects);
    }
}
