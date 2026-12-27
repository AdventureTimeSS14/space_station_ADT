using Content.Client.UserInterface.Fragments;
using Content.Shared.ADT.Cargo.Components;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.Cargo.UI;

public sealed partial class ADTCargoBountyCartridgeUi : UIFragment
{
    private ADTCargoBountyView? _view;

    public override Control GetUIFragmentRoot()
    {
        return _view!;
    }

    public override void Setup(BoundUserInterface userInterface, EntityUid? fragmentOwner)
    {
        _view = new ADTCargoBountyView(readOnly: true);
    }

    public override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is not ADTCargoBountyConsoleState bountyState)
            return;

        _view?.UpdateEntries(bountyState.Bounties, bountyState.History, bountyState.NextFreezeTime);
    }
}
