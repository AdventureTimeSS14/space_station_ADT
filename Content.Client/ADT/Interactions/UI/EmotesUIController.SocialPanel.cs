using Content.Client.ADT.Interactions;
using Content.Client.ADT.Interactions.UI;
using Robust.Client.UserInterface;

namespace Content.Client.UserInterface.Systems.Emotes;

public sealed partial class EmotesUIController
{
    [UISystemDependency] private SocialInteractionSystem _interactions = default!;
    private SocialPanelWindow? _selfPanel;

    private void ToggleSocialPanel()
    {
        if (_selfPanel != null)
        {
            _selfPanel.Close();
            return;
        }

        if (EmotesButton is { } button)
            button.Pressed = false;
        _interactions.OpenSelfPanel();
    }

    internal void TrackSelfPanel(SocialPanelWindow window)
    {
        if (_selfPanel == window)
            return;

        if (_selfPanel != null)
            _selfPanel.OnClose -= OnSelfPanelClosed;
        _selfPanel = window;
        window.OnClose += OnSelfPanelClosed;
        if (EmotesButton is { } button)
            button.Pressed = true;
    }

    private void OnSelfPanelClosed()
    {
        if (_selfPanel != null)
            _selfPanel.OnClose -= OnSelfPanelClosed;
        _selfPanel = null;
        if (EmotesButton is { } button)
            button.Pressed = false;
    }
}
