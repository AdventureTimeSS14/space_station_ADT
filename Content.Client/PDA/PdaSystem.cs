using Content.Shared.PDA;
using Robust.Shared.Containers; //adt-tweak

namespace Content.Client.PDA;

//adt-tweak-start
public sealed partial class PdaSystem : SharedPdaSystem
{
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    protected override void OnItemRemoved(EntityUid uid, PdaComponent pda, EntRemovedFromContainerMessage args)
    {
        base.OnItemRemoved(uid, pda, args);
        if (args.Container.ID == PdaComponent.PdaIdSlotId) RefreshIdSlot(uid);
    }

    protected override void OnItemInserted(EntityUid uid, PdaComponent pda, EntInsertedIntoContainerMessage args)
    {
        base.OnItemInserted(uid, pda, args);
        if (args.Container.ID == PdaComponent.PdaIdSlotId) RefreshIdSlot(uid);
    }

    private void RefreshIdSlot(EntityUid uid)
    {
        if (!TerminatingOrDeleted(uid) && _ui.TryGetOpenUi<PdaBoundUserInterface>(uid, PdaUiKey.Key, out var bui))
            bui.RefreshIdSlot();
    }
}
//adt-tweak-end
