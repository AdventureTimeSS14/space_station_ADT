using Content.Shared.FixedPoint;
using Content.Shared.Heretic;
using Content.Shared.Store;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Heretic.UI.Store;

[UsedImplicitly]
public sealed class HereticStoreBoundUserInterface : BoundUserInterface
{
    private readonly HereticSystem _hereticSystem;

    private HereticStoreMenu? _menu;
    private HashSet<ListingDataWithCostModifiers> _listings = new();
    private Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> _balance = new();

    public HereticStoreBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
        _hereticSystem = EntMan.System<HereticSystem>();
    }

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<HereticStoreMenu>();
        _menu.OnBuyListing += listingId =>
        {
            SendMessage(new StoreBuyListingMessage(listingId, EntMan.GetNetEntity(Owner)));
        };

        _hereticSystem.OnHereticUpdated += OnHereticUpdated;
        RefreshMenu();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is not StoreUpdateState msg)
            return;

        _listings = msg.Listings;
        _balance = msg.Balance;
        RefreshMenu();
    }

    private void OnHereticUpdated(EntityUid uid)
    {
        if (uid != Owner)
            return;

        RefreshMenu();
    }

    private void RefreshMenu()
    {
        if (_menu == null)
            return;

        EntMan.TryGetComponent<HereticComponent>(Owner, out var heretic);
        _menu.UpdateState(heretic, _balance, _listings);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _hereticSystem.OnHereticUpdated -= OnHereticUpdated;
    }
}
