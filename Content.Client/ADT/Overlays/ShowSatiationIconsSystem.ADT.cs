using Content.Shared.Overlays;

namespace Content.Client.Overlays;

public sealed partial class ShowSatiationIconsSystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ShowSatiationIconsComponent, AfterAutoHandleStateEvent>(OnHandleState);
    }

    private void OnHandleState(Entity<ShowSatiationIconsComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        RefreshOverlay();
    }
}
