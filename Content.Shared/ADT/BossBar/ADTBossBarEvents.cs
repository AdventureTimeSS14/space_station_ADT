using Robust.Shared.Serialization;

namespace Content.Shared.ADT.BossBar;

[Serializable, NetSerializable]
public sealed class ADTBossBarUpdateEvent(NetEntity boss, string prototype, float health, Dictionary<int, TimeSpan> marks) : EntityEventArgs
{
    public readonly NetEntity Boss = boss;
    public readonly string Prototype = prototype;
    public readonly float Health = health;
    public readonly Dictionary<int, TimeSpan> Marks = marks;
}

[Serializable, NetSerializable]
public sealed class ADTBossBarHideEvent(NetEntity boss) : EntityEventArgs
{
    public readonly NetEntity Boss = boss;
}
