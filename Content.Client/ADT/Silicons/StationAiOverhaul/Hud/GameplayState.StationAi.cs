using Content.Client.ADT.Silicons.StationAiOverhaul.Hud;

namespace Content.Client.Gameplay;

public partial class GameplayState
{
    private bool TryLoadStationAiScreen()
    {
        if (!IoCManager.Resolve<IEntityManager>().System<StationAiHudSystem>().ShouldUseHud)
            return false;

        _uiManager.LoadScreen<StationAiGameScreen>();
        _loadController.LoadScreen();
        return true;
    }
}
