using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Robust.Client.Player;
using Robust.Shared.Utility;

namespace Content.Client.UserInterface.Systems.Alerts.Controls;

public sealed partial class AlertControl
{
    private void UpdateStationAiTooltip(FormattedMessage description)
    {
        if (Alert.ID != "ADTAtmosVision" ||
            IoCManager.Resolve<IPlayerManager>().LocalEntity is not { } player ||
            !_entityManager.TryGetComponent<StationAiSensorDisplayComponent>(player, out var display))
            return;

        description.Clear();
        description.AddText(display.Atmosphere);
    }
}
