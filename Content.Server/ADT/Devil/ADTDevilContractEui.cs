using Content.Server.EUI;
using Content.Shared.ADT.Devil;
using Content.Shared.Eui;

namespace Content.Server.ADT.Devil;

public sealed class ADTDevilContractEui(
    ADTDevilSystem devil, EntityUid author, EntityUid seller, List<DevilContractChoice> choices,
    bool draft, EntityUid? authorMind = null) : BaseEui
{
    private string _warning = "";
    private bool _executed;
    private EntityUid CurrentAuthor => authorMind is { } mind ? devil.ResolveContractAuthor(mind) : author;

    public override EuiStateBase GetNewState() => devil.DescribeContract(CurrentAuthor, seller, choices, draft, _warning);

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);
        if (IsShutDown || _executed || Player.AttachedEntity != (draft ? author : seller))
            return;

        _warning = "";
        switch (msg)
        {
            case DevilContractAdd add when draft && choices.Count < DevilContractRules.MaxTerms:
                if (devil.ValidateChoice(author, seller, add.Choice))
                    choices.Add(add.Choice);
                else
                    _warning = Loc.GetString("adt-devil-contract-invalid");
                break;
            case DevilContractRemove remove when draft && remove.Index >= 0 && remove.Index < choices.Count:
                choices.RemoveAt(remove.Index);
                break;
            case DevilContractOffer when draft:
                _warning = devil.OfferContract(author, seller, choices);
                if (_warning.Length == 0)
                {
                    Close();
                    return;
                }
                break;
            case DevilContractSign when !draft:
                _warning = devil.SignContract(CurrentAuthor, seller, choices);
                if (_warning.Length == 0)
                {
                    _executed = true;
                    Close();
                    return;
                }
                break;
            case DevilContractRefresh:
                break;
            default:
                return;
        }

        StateDirty();
    }
}
