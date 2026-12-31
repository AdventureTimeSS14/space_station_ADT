using Content.Shared.ADT.Segmented.Components;

namespace Content.Server.ADT.SpaceWhale;

public sealed partial class ADTSpaceWhaleSystem
{
    private void UpdateTail(Entity<ADTSpaceWhaleComponent, ADTSegmentedComponent> ent)
    {
        var (uid, whale, segmented) = ent;

        if (_timing.CurTime < whale.NextSever)
            return;

        var health = Math.Clamp(_megafauna.GetHealth(uid) / _megafauna.GetMaxHealth(uid), 0f, 1f);
        var total = segmented.Segments.Count;
        var wanted = whale.MinSegments + (int) MathF.Ceiling((total - whale.MinSegments) * health);

        if (_segmented.CountSegments(segmented) <= wanted || _segmented.CutTail((uid, segmented)) is not { } cut)
            return;

        whale.NextSever = _timing.CurTime + whale.SeverInterval;
        _audio.PlayPvs(whale.SeverSound, cut);

        if (whale.SeverEffect is { } effect)
            Spawn(effect, cut);
    }
}
