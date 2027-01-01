using Content.Client.ADT.Silicons.StationAiOverhaul.Hud;

namespace Content.Client.UserInterface.Systems.Vote;

public sealed partial class VoteUIController
{
    private bool TrySetStationAiPopupContainer()
    {
        if (UIManager.ActiveScreen is not StationAiGameScreen screen)
            return false;

        _votes.SetPopupContainer(screen.Terminal.VoteMenu);
        return true;
    }
}
