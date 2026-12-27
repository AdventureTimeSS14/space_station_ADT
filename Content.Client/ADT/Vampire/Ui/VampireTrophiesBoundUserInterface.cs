using Content.Shared.ADT.Vampire;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.Vampire.Ui;

[UsedImplicitly]
public sealed class VampireTrophiesBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private TrophiesMenu? _menu;

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<TrophiesMenu>();
        _menu.OpenCenteredLeft();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is TrophiesBoundUserInterfaceState trophies)
            _menu?.Populate(trophies);
    }
}
