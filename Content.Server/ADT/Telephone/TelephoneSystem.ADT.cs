using Content.Shared.Telephone;

namespace Content.Server.Telephone;

public sealed partial class TelephoneSystem
{
    public void RefreshIdleTimer(Entity<TelephoneComponent> entity)
    {
        entity.Comp.StateStartTime = _timing.CurTime;

        foreach (var linked in entity.Comp.LinkedTelephones)
        {
            if (TryComp<TelephoneComponent>(linked, out var telephone))
                telephone.StateStartTime = _timing.CurTime;
        }
    }
}
