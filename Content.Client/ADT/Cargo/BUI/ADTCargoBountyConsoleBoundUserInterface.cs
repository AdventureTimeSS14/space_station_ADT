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
            if (_acceptedBounties.Contains(bounty.InstanceId))
                SendMessage(new ADTBountyPrintLabelMessage(bounty.Id, bounty.InstanceId, bounty.PromotionId, _station));
            else
                SendMessage(new ADTBountyAcceptMessage(bounty.Id, bounty.InstanceId));
        };

        _menu.OnFreezeButtonPressed += bounty =>
        {
            SendMessage(new ADTBountyFreezeMessage(bounty.Id, bounty.InstanceId, _station));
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
                _acceptedBounties.Add(bounty.InstanceId);
        }
        _menu?.UpdateEntries(state.Bounties, state.History, state.NextFreezeTime);
    }
}
