using System.Numerics;
using Content.Shared.ADT.Shuttles;
using Robust.Shared.Timing;

namespace Content.Client.ADT.Shuttles;

public sealed class ADTRadarBlipSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;

    private const float MaxLerpDistance = 5f;

    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(0.5);

    private readonly Dictionary<NetEntity, List<Vector2>> _previous = new();

    private List<ADTRadarBlipData> _blips = new();
    private TimeSpan _receivedAt;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<ADTRadarBlipsEvent>(OnBlips);
    }

    private void OnBlips(ADTRadarBlipsEvent args)
    {
        _previous.Clear();

        foreach (var blip in GetBlips())
        {
            _previous[blip.Source] = blip.Points;
        }

        _blips = args.Blips;
        _receivedAt = _timing.RealTime;
    }

    public IReadOnlyList<ADTRadarBlipData> GetBlips()
    {
        if (_blips.Count > 0 && _timing.RealTime - _receivedAt > Lifetime)
            _blips = new List<ADTRadarBlipData>();

        return _blips;
    }

    public Vector2 GetPoint(ADTRadarBlipData blip, int index)
    {
        var point = blip.Points[index];

        if (!_previous.TryGetValue(blip.Source, out var previous) || index >= previous.Count)
            return point;

        if ((point - previous[index]).LengthSquared() > MaxLerpDistance * MaxLerpDistance)
            return point;

        var progress = (float) Math.Clamp((_timing.RealTime - _receivedAt) / _timing.TickPeriod, 0, 1);
        return Vector2.Lerp(previous[index], point, progress);
    }
}
