using Content.Client.UserInterface.Controls;
using Content.Shared.ADT.Research;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.Research;

[UsedImplicitly]
public sealed class ExperimentorBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private ExperimentorWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<ExperimentorWindow>();
        _window.SetTitleFromEntity(EntMan, Owner);
        _window.OnAction += (type, item) => SendMessage(new ExperimentorMessage(type, item));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is ExperimentorState experimentor)
            _window?.UpdateState(experimentor);
    }
}
