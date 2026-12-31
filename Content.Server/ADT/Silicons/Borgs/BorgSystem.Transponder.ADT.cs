using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.Silicons.Borgs.Components;

namespace Content.Server.Silicons.Borgs;

public sealed partial class BorgSystem
{
    private void Unfreeze(Entity<BorgTransponderComponent> ent)
    {
        if (ent.Comp.FakeDisabled)
        {
            ent.Comp.FakeDisabled = false;
            ent.Comp.NextBroadcast = _timing.CurTime;
            return;
        }

        if (RemComp<ADTBorgFrozenComponent>(ent))
            _popup.PopupEntity(Loc.GetString("adt-borg-transponder-unfrozen"), ent, ent);
    }

    private void OnBorgUnfrozen(Entity<ADTBorgFrozenComponent> ent, ref ComponentShutdown args)
    {
        if (TryComp<BorgTransponderComponent>(ent, out var transponder))
            transponder.NextBroadcast = _timing.CurTime;
    }

    private void OnTransponderRemoved(Entity<BorgTransponderComponent> ent, ref ComponentRemove args)
    {
        if (!TerminatingOrDeleted(ent))
            RemComp<ADTBorgFrozenComponent>(ent);
    }
}
