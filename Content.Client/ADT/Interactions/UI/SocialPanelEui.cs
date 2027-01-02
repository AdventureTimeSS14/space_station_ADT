using Content.Client.Eui;
using Content.Client.UserInterface.Systems.Emotes;
using Content.Shared.ADT.Interactions;
using Content.Shared.Eui;
using JetBrains.Annotations;

namespace Content.Client.ADT.Interactions.UI;

[UsedImplicitly]
public sealed partial class SocialPanelEui : BaseEui
{
    [Dependency] private IEntitySystemManager _systems = default!;
    private readonly SocialPanelWindow _window;
    private readonly SocialInteractionSystem _system;

    public SocialPanelEui()
    {
        IoCManager.InjectDependencies(this);
        _system = _systems.GetEntitySystem<SocialInteractionSystem>();
        _window = new SocialPanelWindow(_system);
        _window.Command += SendMessage;
        _window.OnClose += RequestClose;
        _system.Changed += _window.RefreshSettings;
    }

    private void RequestClose() => SendMessage(new CloseEuiMessage());

    public override void Opened() => _window.OpenCentered();

    public override void HandleState(EuiStateBase state)
    {
        if (state is not SocialPanelState panel || !_window.IsOpen)
            return;

        _window.SetState(panel);
        if (panel.Self)
            _window.UserInterfaceManager.GetUIController<EmotesUIController>().TrackSelfPanel(_window);
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        if (msg is FocusSocialPanel && _window.IsOpen)
            _window.MoveToFront();
    }

    public override void Closed()
    {
        _system.Changed -= _window.RefreshSettings;
        _window.Command -= SendMessage;
        _window.OnClose -= RequestClose;
        _window.Close();
    }
}
