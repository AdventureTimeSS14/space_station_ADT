using System.Linq;
using Content.Shared.ADT.Body.Bones;
using Content.Shared.Body;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Throwing;

namespace Content.Server.ADT.Body.Bones;

public sealed partial class ADTFractureSystem
{
    [Dependency] private DetachableOrganSystem _detachableOrgan = default!;
    [Dependency] private ThrowingSystem _throwing = default!;

    private const float DismemberThrowMinDistance = 1.5f;
    private const float DismemberThrowMaxDistance = 4f;
    private const float DismemberThrowSpeed = 8f;

    private void TryExplosionDismember(Entity<ADTBonesComponent> ent, DamageSpecifier brute)
    {
        if (!ent.Comp.CanBreak || HasComp<GodmodeComponent>(ent))
            return;

        var candidates = new List<(Entity<ADTBoneComponent> Bone, float Damage)>();
        var strongest = 0f;

        foreach (var zone in ent.Comp.ExplosionDismemberZones)
        {
            if (!TryGetBone(ent, zone, out var bone) || !CanBreak(bone.Value, bone.Value.Comp))
                continue;

            if (!HasComp<DetachableOrganComponent>(bone.Value))
                continue;

            var damage = GetZoneDamage(ent, zone, brute).GetTotal().Float();
            if (damage < ent.Comp.ExplosionDismemberHeavy)
                continue;

            candidates.Add((bone.Value, damage));
            strongest = Math.Max(strongest, damage);
        }

        if (candidates.Count == 0)
            return;

        var count = strongest >= ent.Comp.ExplosionDismemberDevastating
            ? _random.Next(1, 4)
            : _random.Next(0, 3);

        _random.Shuffle(candidates);

        foreach (var (bone, _) in candidates.OrderByDescending(c => c.Damage >= ent.Comp.ExplosionDismemberDevastating))
        {
            if (count <= 0)
                break;

            if (_detachableOrgan.Detach(bone.Owner) is not { } limb)
                continue;

            ThrowDetachedLimb(limb);
            count--;
        }
    }

    private void ThrowDetachedLimb(EntityUid limb)
    {
        var direction = _random.NextAngle().ToVec() * _random.NextFloat(DismemberThrowMinDistance, DismemberThrowMaxDistance);
        _throwing.TryThrow(limb, direction, DismemberThrowSpeed, recoil: false, playSound: false);
    }
}
