using System.Numerics;
using Robust.Shared.Map;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Shuttles;

[Serializable, NetSerializable]
public sealed class ADTRadarBlipsEvent(List<ADTRadarBlipData> blips) : EntityEventArgs
{
    public readonly List<ADTRadarBlipData> Blips = blips;
}

[Serializable, NetSerializable]
public sealed class ADTRadarBlipData(NetEntity source, MapId map, List<Vector2> points, Color color, float size, ResPath? sprite)
{
    public readonly NetEntity Source = source;
    public readonly MapId Map = map;
    public readonly List<Vector2> Points = points;
    public readonly Color Color = color;
    public readonly float Size = size;
    public readonly ResPath? Sprite = sprite;
}
