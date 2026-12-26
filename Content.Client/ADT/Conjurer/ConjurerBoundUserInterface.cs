using Content.Shared.ADT.Conjurer;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.Conjurer;

[UsedImplicitly]
public sealed class ConjurerBoundUserInterface : BoundUserInterface
{
    [ViewVariables]
    private ConjurerWindow? _window;

    public ConjurerBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<ConjurerWindow>();
        _window.OnSpawn += (id, mode) => SendMessage(new ConjurerSpawnMessage(id, mode));

        SendMessage(new ConjurerCatalogRequestMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is ConjurerBoundUserInterfaceState cast)
            _window?.SetState(cast);
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        if (message is ConjurerCatalogMessage catalog)
            _window?.SetCatalog(catalog.Entries);
    }
}
