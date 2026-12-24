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
    private NetEntity _station;

    public ADTCargoBountyConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<ADTCargoBountyMenu>();

        _menu.OnLabelButtonPressed += bounty =>
        {
            if (_acceptedBounties.Contains(bounty.Id))
                SendMessage(new ADTBountyPrintLabelMessage(bounty.Id, bounty.PromotionId, _station));
            else
                SendMessage(new ADTBountyAcceptMessage(bounty.Id));
        };

        _menu.OnFreezeButtonPressed += id =>
        {
            SendMessage(new ADTBountyFreezeMessage(id));
        };
    }

    protected override void UpdateState(BoundUserInterfaceState message)
    {
        base.UpdateState(message);

        if (message is not ADTCargoBountyConsoleState state)
            return;

        _station = state.Station;
        _acceptedBounties.Clear();
        foreach (var bounty in state.Bounties)
        {
            if (bounty.Accepted)
                _acceptedBounties.Add(bounty.Id);
        }
        _menu?.UpdateEntries(state.Bounties, state.History, state.NextFreezeTime);
    }
}
