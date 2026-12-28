using Content.Shared.ADT.Body;
using Content.Shared.StatusEffectNew;

namespace Content.Server.Body.Systems;

public sealed partial class RespiratorSystem
{
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    private bool IsBreathBlocked(EntityUid uid)
    {
        return _statusEffects.HasEffectComp<ADTBreathBlockedStatusEffectComponent>(uid);
    }
}
