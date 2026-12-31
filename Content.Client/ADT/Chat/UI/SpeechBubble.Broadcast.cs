using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Holopad;

namespace Content.Client.Chat.UI;

public abstract partial class SpeechBubble
{
    private NetEntity? _broadcastProjection;
    private StationAiBroadcastComponent? _broadcast;
    private EntityUid _projectionEntity;
    protected bool IsHolopad => _entityManager.HasComponent<HolopadComponent>(_senderEntity);

    private float AdtBroadcastTimeLeft(float ordinaryTimeLeft)
    {
        if (_broadcastProjection is not { } projection)
            return ordinaryTimeLeft;

        if (_broadcast != null)
            return _broadcast.LifeStage < ComponentLifeStage.Stopping && _broadcast.Projection == _projectionEntity
                ? float.PositiveInfinity : 0;

        if (!_entityManager.TryGetComponent<StationAiBroadcastComponent>(_senderEntity, out var broadcast) ||
            !_entityManager.TryGetNetEntity(broadcast.Projection, out var current) || current != projection)
            return ordinaryTimeLeft;

        _broadcast = broadcast;
        _projectionEntity = broadcast.Projection;
        return float.PositiveInfinity;
    }

    private void StopAdtBroadcast()
    {
        if (_broadcastProjection == null)
            return;
        _broadcastProjection = null;
        _broadcast = null;
        _deathTime = _timing.RealTime + FadeTime;
    }
}
