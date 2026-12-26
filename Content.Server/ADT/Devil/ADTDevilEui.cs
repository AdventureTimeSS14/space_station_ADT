using Content.Server.EUI;
using Content.Shared.ADT.Devil;
using Content.Shared.Eui;

namespace Content.Server.ADT.Devil;

public sealed class ADTDevilContractEui : BaseEui
{
    private readonly ADTDevilSystem _devil;
    private readonly EntityUid _author;
    private readonly EntityUid _seller;
    private readonly List<DevilContractChoice> _choices = new();
    private string _warning = string.Empty;
    private bool _catalogRequested;

    public ADTDevilContractEui(ADTDevilSystem devil, EntityUid author, EntityUid seller)
    {
        _devil = devil;
        _author = author;
        _seller = seller;
    }

    public override EuiStateBase GetNewState()
    {
        return _devil.DescribeContract(_author, _seller, _choices, _warning);
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        if (IsShutDown || Player.AttachedEntity != _author)
            return;

        _warning = string.Empty;

        switch (msg)
        {
            case DevilContractCatalogRequest when !_catalogRequested:
                _catalogRequested = true;
                _devil.RequestItemCatalog(_author, entries =>
                {
                    if (!IsShutDown)
                        SendMessage(new DevilContractCatalogMessage(entries));
                });
                return;
            case DevilContractAdd add when _choices.Count < DevilContractRules.MaxTerms:
                if (_devil.ValidateChoice(_author, _seller, add.Choice))
                    _choices.Add(add.Choice);
                else
                    _warning = Loc.GetString("adt-devil-contract-invalid");
                break;
            case DevilContractRemove remove when remove.Index >= 0 && remove.Index < _choices.Count:
                _choices.RemoveAt(remove.Index);
                break;
            case DevilContractOffer:
                _warning = _devil.OfferContract(_author, _seller, _choices);
                if (_warning.Length == 0)
                {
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

public sealed class ADTDevilDisguiseEui : BaseEui
{
    private readonly ADTDevilSystem _devil;
    private readonly EntityUid _author;

    public ADTDevilDisguiseEui(ADTDevilSystem devil, EntityUid author)
    {
        _devil = devil;
        _author = author;
    }

    public override EuiStateBase GetNewState()
    {
        return new DevilDisguiseState(_devil.GetDisguiseTargets(_author));
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        if (IsShutDown || Player.AttachedEntity != _author || msg is not DevilDisguiseChoose choice)
            return;

        if (_devil.TryDisguise(_author, choice.Target))
            Close();
        else
            StateDirty();
    }
}
