using Content.Shared.ADT.Cargo.Components;
using Content.Client.ADT.Cargo.UI;
using Content.Shared.Cargo.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.Cargo.BUI;

[UsedImplicitly]
public sealed class ADTCargoBountyConsoleBoundUserInterface : BoundUserInterface
{
    [ViewVariables]
    private ADTCargoBountyMenu? _menu;
    private readonly HashSet<string> _acceptedBounties = new();

    public ADTCargoBountyConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<ADTCargoBountyMenu>();

        _menu.OnLabelButtonPressed += id =>
        {
            if (_acceptedBounties.Contains(id))
                SendMessage(new ADTBountyPrintLabelMessage(id));
            else
                SendMessage(new ADTBountyAcceptMessage(id));
        };

        _menu.OnSkipButtonPressed += id =>
        {
            SendMessage(new ADTBountySkipMessage(id));
        };
    }

    protected override void UpdateState(BoundUserInterfaceState message)
    {
        base.UpdateState(message);

        if (message is not ADTCargoBountyConsoleState state)
            return;

        _acceptedBounties.Clear();
        foreach (var bounty in state.Bounties)
        {
            if (bounty.Accepted)
                _acceptedBounties.Add(bounty.Id);
        }
        _menu?.UpdateEntries(state.Bounties, state.History, state.NextSkipTime);
    }
}
