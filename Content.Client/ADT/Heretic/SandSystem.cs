using Content.Shared.ADT.Heretic.Systems;
using Robust.Client.Graphics;

namespace Content.Client.ADT.Heretic;

public sealed partial class SandSystem : SharedSandSystem
{
    [Dependency] private readonly IOverlayManager _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        _overlay.AddOverlay(new SandRecallOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlay.RemoveOverlay<SandRecallOverlay>();
    }
}
