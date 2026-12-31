using Content.Client.UserInterface.Systems.Chat;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Robust.Client.UserInterface;

namespace Content.Client.Chat;

public sealed partial class ChatSystem
{
    [Dependency] private IUserInterfaceManager _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StationAiIntercomComponent, ComponentStartup>(OnConnected);
        SubscribeLocalEvent<StationAiIntercomComponent, ComponentShutdown>(OnDisconnected);
    }

    private void OnConnected(Entity<StationAiIntercomComponent> ent, ref ComponentStartup args) =>
        _ui.GetUIController<ChatUIController>().UpdateIntercomChannel(ent.Owner, true);

    private void OnDisconnected(Entity<StationAiIntercomComponent> ent, ref ComponentShutdown args) =>
        _ui.GetUIController<ChatUIController>().UpdateIntercomChannel(ent.Owner, false);
}
