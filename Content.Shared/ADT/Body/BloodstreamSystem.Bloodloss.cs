using Content.Shared.Body.Components;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;

namespace Content.Shared.Body.Systems;

public sealed partial class BloodstreamSystem
{
    private static DamageSpecifier GetBloodlossDamage(BloodstreamComponent bloodstream, float bloodLevel)
    {
        foreach (var (level, multiplier) in bloodstream.BloodlossStages)
        {
            if (bloodLevel < level)
                return bloodstream.BloodlossDamage * multiplier;
        }

        return bloodstream.BloodlossDamage / (0.1f + bloodLevel);
    }

    public void SetBloodRefreshAmount(Entity<BloodstreamComponent?> ent, FixedPoint2 amount)
    {
        if (!Resolve(ent, ref ent.Comp, logMissing: false))
            return;

        ent.Comp.BloodRefreshAmount = amount;
        DirtyField(ent, ent.Comp, nameof(BloodstreamComponent.BloodRefreshAmount));
    }
}
