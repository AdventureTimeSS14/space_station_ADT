using Content.Shared.ADT.Devil;
using Content.Shared.ADT.NightVision;
using Content.Shared.ADT.ThermalVision;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem
{
    [Dependency] private SharedNightVisionSystem _contractNightVision = default!;
    [Dependency] private SharedThermalVisionSystem _contractThermalVision = default!;
    [Dependency] private SharedEyeSystem _contractEyes = default!;

    private bool CanApplyContractVision(EntityUid target, DevilBodyChangeKind kind)
    {
        if (!TryComp<EyeComponent>(target, out var eye))
            return false;

        if (TryComp<ADTDevilContractVisionComponent>(target, out var vision) && vision.Kind == kind)
            return true;

        return kind switch
        {
            DevilBodyChangeKind.NightVision => !HasComp<NightVisionComponent>(target),
            DevilBodyChangeKind.ThermalVision => !HasComp<ThermalVisionComponent>(target),
            DevilBodyChangeKind.XrayVision => eye.DrawFov,
            _ => false,
        };
    }

    private bool ApplyContractVision(EntityUid target, DevilBodyChangeKind kind, TimeSpan? duration)
    {
        if (!CanApplyContractVision(target, kind))
            return false;

        var vision = EnsureComp<ADTDevilContractVisionComponent>(target);
        vision.Until = _timing.CurTime + duration;
        if (vision.Kind == kind)
            return true;

        ClearContractVision(target, vision);
        vision.Kind = kind;
        switch (kind)
        {
            case DevilBodyChangeKind.NightVision:
                var night = EnsureComp<NightVisionComponent>(target);
                _contractNightVision.SetVision((target, night), night.Shader, night.EffectPrototype, night.Tint, true, true);
                _contractNightVision.SetActive((target, night), true);
                break;
            case DevilBodyChangeKind.ThermalVision:
                var thermal = EnsureComp<ThermalVisionComponent>(target);
                _contractThermalVision.SetInnate((target, thermal), true);
                break;
            case DevilBodyChangeKind.XrayVision:
                _contractEyes.SetDrawFov(target, false);
                break;
        }

        return true;
    }

    private void ClearContractVision(EntityUid target, ADTDevilContractVisionComponent vision)
    {
        switch (vision.Kind)
        {
            case DevilBodyChangeKind.NightVision when TryComp<NightVisionComponent>(target, out var night):
                if (_inventory.TryGetSlotEntity(target, "eyes", out var nvg) &&
                    TryComp<NightVisionItemComponent>(nvg, out var nightGear) && nightGear.User == target)
                    _contractNightVision.SetVision((target, night), nightGear.Shader, nightGear.EffectPrototype, night.Tint, false, false);
                else
                    RemComp<NightVisionComponent>(target);
                break;
            case DevilBodyChangeKind.ThermalVision when TryComp<ThermalVisionComponent>(target, out var thermal):
                if (_inventory.TryGetSlotEntity(target, "eyes", out var goggles) &&
                    TryComp<ThermalVisionItemComponent>(goggles, out var thermalGear) && thermalGear.User == target)
                    _contractThermalVision.SetInnate((target, thermal), false);
                else
                    RemComp<ThermalVisionComponent>(target);
                break;
            case DevilBodyChangeKind.XrayVision:
                _contractEyes.SetDrawFov(target, true);
                break;
        }
    }

    private void UpdateContractVision(TimeSpan now)
    {
        var query = EntityQueryEnumerator<ADTDevilContractVisionComponent>();
        while (query.MoveNext(out var uid, out var vision))
        {
            if (vision.Until is not { } until || until > now)
                continue;

            ClearContractVision(uid, vision);
            RemCompDeferred<ADTDevilContractVisionComponent>(uid);
        }
    }
}

[RegisterComponent]
public sealed partial class ADTDevilContractVisionComponent : Component
{
    public DevilBodyChangeKind? Kind;
    public TimeSpan? Until;
}
