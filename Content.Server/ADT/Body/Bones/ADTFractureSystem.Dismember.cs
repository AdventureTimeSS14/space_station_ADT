using System.Linq;
using Content.Shared.ADT.Body.Bones;
using Content.Shared.Body;
using Content.Shared.Damage.Components;
using Content.Shared.Explosion;

namespace Content.Server.ADT.Body.Bones;

public sealed partial class ADTFractureSystem
{
    [Dependency] private DetachableOrganSystem _detachableOrgan = default!;

    private void TryExplosionDismember(Entity<ADTBonesComponent> ent, float brute, string explosionId)
    {
        if (!ent.Comp.CanBreak || brute < ent.Comp.ExplosionDismemberHeavy || HasComp<GodmodeComponent>(ent))
            return;

        var count = _random.Next(0, 3);
        if (brute >= ent.Comp.ExplosionDismemberDevastating)
            count = _random.Next(1, 4);

        var resistance = new GetExplosionResistanceEvent(explosionId);
        RaiseLocalEvent(ent, ref resistance);

        var protection = Math.Clamp(1f - resistance.DamageCoefficient, 0f, 1f);
        if (ent.Comp.ExplosionDismemberProtectionStep > 0f)
            count -= (int) MathF.Floor(protection / ent.Comp.ExplosionDismemberProtectionStep);

        if (count <= 0)
            return;

        var zones = ent.Comp.ExplosionDismemberZones.ToList();
        _random.Shuffle(zones);

        foreach (var zone in zones)
        {
            if (count <= 0)
                break;

            if (!TryGetBone(ent, zone, out var bone) || !CanBreak(bone.Value, bone.Value.Comp))
                continue;

            if (!HasComp<DetachableOrganComponent>(bone.Value))
                continue;

            if (_detachableOrgan.Detach(bone.Value.Owner) == null)
                continue;

            count--;
        }
    }
}
