using Content.Client.Radio.Ui;
using Content.Client.UserInterface.Systems.Chat;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Robust.Client.Player;
using Robust.Client.UserInterface;

namespace Content.Client.Radio.EntitySystems;

public sealed partial class RadioDeviceSystem
{
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IUserInterfaceManager _uiManager = default!;

    [SubscribeLocalEvent]
    private void OnIntercomAccessStartup(Entity<StationAiIntercomComponent> ent, ref ComponentStartup args) =>
        RefreshIntercomMenus(ent);

    [SubscribeLocalEvent]
    private void OnIntercomAccessShutdown(Entity<StationAiIntercomComponent> ent, ref ComponentShutdown args) =>
        RefreshIntercomMenus(ent);

    private void RefreshIntercomMenus(EntityUid user)
    {
        if (user != _players.LocalEntity)
            return;

        _uiManager.GetUIController<ChatUIController>().UpdateIntercomChannel();

        var intercoms = EntityQueryEnumerator<IntercomComponent>();
        while (intercoms.MoveNext(out var uid, out var intercom))
        {
            if (_ui.TryGetOpenUi<IntercomBoundUserInterface>(uid, IntercomUiKey.Key, out var bui))
                bui.Update((uid, intercom));
        }
    }
}
