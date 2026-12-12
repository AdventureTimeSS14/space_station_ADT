using Content.Client.ADT.Heretic.UI;
using Content.Shared.ADT.Heretic;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Shared.Timing;

namespace Content.Client.ADT.Heretic.Systems;

public sealed class LivingHeartArrowSystem : EntitySystem
{
    [Dependency] private readonly IOverlayManager _overlay = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly IEyeManager _eye = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly IResourceCache _resCache = default!;

    private LivingHeartArrowOverlay? _overlayInstance;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<LivingHeartArrowEvent>(OnArrow);
    }

    private void OnArrow(LivingHeartArrowEvent ev)
    {
        if (_overlayInstance == null)
        {
            _overlayInstance = new LivingHeartArrowOverlay(EntityManager, _eye, _transform, _timing, _player, _resCache);
            _overlay.AddOverlay(_overlayInstance);
        }

        _overlayInstance.SetTarget(ev.Target, ev.Duration);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_overlayInstance == null || !_overlayInstance.Expired)
            return;

        _overlay.RemoveOverlay(_overlayInstance);
        _overlayInstance = null;
    }

    public override void Shutdown()
    {
        base.Shutdown();
        if (_overlayInstance != null)
        {
            _overlay.RemoveOverlay(_overlayInstance);
            _overlayInstance = null;
        }
    }
}