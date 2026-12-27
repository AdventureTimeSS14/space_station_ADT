using Content.Client.UserInterface.Fragments;
using Content.Shared.CartridgeLoader.Cartridges;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.CartridgeLoader.Cartridges;

public sealed partial class ADTWantedListUi : UIFragment
{
    private ADTWantedListUiFragment? _fragment;

    public override Control GetUIFragmentRoot()
    {
        return _fragment!;
    }

    public override void Setup(BoundUserInterface userInterface, EntityUid? fragmentOwner)
    {
        _fragment = new ADTWantedListUiFragment();
    }

    public override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is WantedListUiState cast)
            _fragment?.UpdateState(cast.Records);
    }
}
