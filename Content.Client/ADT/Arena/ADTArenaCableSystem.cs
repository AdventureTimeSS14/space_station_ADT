using Robust.Client.Graphics;

namespace Content.Client.ADT.Arena;

public sealed class ADTArenaCableSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;

    private ADTArenaCableOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        _overlay = new ADTArenaCableOverlay(EntityManager);
        _overlays.AddOverlay(_overlay);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlays.RemoveOverlay(_overlay);
    }
}
