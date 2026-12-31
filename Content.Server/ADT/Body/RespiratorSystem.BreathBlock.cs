using Content.Server.Body.Components;
using Content.Shared.ADT.Body;
using Content.Shared.Damage;
using Content.Shared.StatusEffectNew;

namespace Content.Server.Body.Systems;

public sealed partial class RespiratorSystem
{
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    private bool IsBreathBlocked(EntityUid uid)
    {
        return _statusEffects.HasEffectComp<ADTBreathBlockedStatusEffectComponent>(uid);
    }

    public void SetBreathing(Entity<RespiratorComponent?> ent, DamageSpecifier damage, DamageSpecifier recovery, float maxSaturation)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        ent.Comp.Damage = damage;
        ent.Comp.DamageRecovery = recovery;
        ent.Comp.MaxSaturation = maxSaturation;
        ent.Comp.Saturation = Math.Min(ent.Comp.Saturation, maxSaturation);
    }
}
