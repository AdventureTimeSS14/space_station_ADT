using Content.Shared.Body.Components;
using Content.Shared.Damage;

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
}
