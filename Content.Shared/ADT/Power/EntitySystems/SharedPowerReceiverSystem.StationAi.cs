using Content.Shared.Power.Components;

namespace Content.Shared.Power.EntitySystems;

public abstract partial class SharedPowerReceiverSystem
{
    public void SetBatteryIdleLoad(EntityUid uid, float load, ApcPowerReceiverBatteryComponent? component = null)
    {
        if (Resolve(uid, ref component))
            component.IdleLoad = Math.Max(0f, load);
    }
}
