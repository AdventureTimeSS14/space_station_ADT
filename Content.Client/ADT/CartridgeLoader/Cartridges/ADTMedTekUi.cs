using Content.Client.UserInterface.Fragments;
using Content.Shared.ADT.CartridgeLoader.Cartridges;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.CartridgeLoader.Cartridges;

public sealed partial class ADTMedTekUi : UIFragment
{
    private ADTMedTekUiFragment? _fragment;

    public override Control GetUIFragmentRoot()
    {
        return _fragment!;
    }

    public override void Setup(BoundUserInterface userInterface, EntityUid? fragmentOwner)
    {
        _fragment = new ADTMedTekUiFragment();
    }

    public override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is ADTMedTekUiState cast)
            _fragment?.UpdateState(cast.Scan);
    }
}
