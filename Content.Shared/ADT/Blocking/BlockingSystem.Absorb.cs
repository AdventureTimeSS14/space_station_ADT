using Content.Shared.Damage;

namespace Content.Shared.Blocking;

public sealed partial class BlockingSystem
{
    private static bool AbsorbsEverything(DamageModifierSet modifiers)
    {
        if (modifiers.Coefficients.Count == 0)
            return false;

        foreach (var coefficient in modifiers.Coefficients.Values)
        {
            if (coefficient > 0f)
                return false;
        }

        return true;
    }
}
