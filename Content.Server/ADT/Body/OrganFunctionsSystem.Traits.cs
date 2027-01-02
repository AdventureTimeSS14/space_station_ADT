using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;

namespace Content.Server.ADT.Body;

public sealed partial class OrganFunctionsSystem
{
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private RespiratorSystem _respirator = default!;

    private void RefreshTraits(EntityUid body)
    {
        if (TerminatingOrDeleted(body) || Prototype(body) is not { } proto)
            return;

        OrganTraitsComponent? lungs = null;
        OrganTraitsComponent? heart = null;
        foreach (var organ in _body.EnumerateOrgans<OrganTraitsComponent>(body))
        {
            if (organ.Comp1.Category == Lungs)
                lungs ??= organ.Comp2;
            else if (organ.Comp1.Category == Heart)
                heart ??= organ.Comp2;
        }

        if (proto.TryComp<RespiratorComponent>(out var respirator, Factory))
        {
            _respirator.SetBreathing(
                body,
                lungs?.BreathDamage ?? respirator.Damage,
                lungs?.BreathRecovery ?? respirator.DamageRecovery,
                lungs?.MaxSaturation ?? respirator.MaxSaturation);
        }

        if (proto.TryComp<BloodstreamComponent>(out var bloodstream, Factory))
            _bloodstream.SetBloodRefreshAmount(body, heart?.BloodRefresh ?? bloodstream.BloodRefreshAmount);
    }
}
