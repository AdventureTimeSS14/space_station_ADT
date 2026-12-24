using Content.Shared.ADT.Cargo.Components;
using Content.Shared.ADT.Cargo;
using System.Linq;
using Content.Client.ADT.Cargo.UI;
using Content.Shared.ADT.Cargo.Prototypes;
using Content.Shared.Cargo;
using Content.Shared.Cargo.BUI;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Events;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.IdentityManagement;
using Robust.Client.GameObjects;
using Robust.Client.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Cargo.BUI
{
    public sealed partial class ADTCargoOrderConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
    {
        [Dependency] private SharedCargoSystem _cargoSystem = default!;
        [Dependency] private IdentitySystem _identity = default!;
        [Dependency] private IPrototypeManager _prototypes = default!;

        [ViewVariables]
        private ADTCargoConsoleMenu? _menu;

        [ViewVariables]
        private ADTCargoConsoleOrderMenu? _orderMenu;

        private IReadOnlyDictionary<ProtoId<CargoCorporationPrototype>, int> _reputation =
            new Dictionary<ProtoId<CargoCorporationPrototype>, int>();
        private string? _orderRequester;
        private IReadOnlySet<string> _completedPromotions = new HashSet<string>();
        private NetEntity _station;

        [ViewVariables]
        public string? AccountName { get; private set; }

        [ViewVariables]
        public int BankBalance { get; private set; }

        [ViewVariables]
        public int OrderCapacity { get; private set; }

        [ViewVariables]
        public int OrderCount { get; private set; }

        [ViewVariables]
        private CargoProductPrototype? _product;

        protected override void Open()
        {
            base.Open();

            var spriteSystem = EntMan.System<SpriteSystem>();
            var dependencies = IoCManager.Instance!;
            _menu = new ADTCargoConsoleMenu(Owner, EntMan, _prototypes, spriteSystem);
            var localPlayer = dependencies.Resolve<IPlayerManager>().LocalEntity;

            var orderRequester = Loc.GetString("cargo-console-paper-approver-default");
            if (EntMan.EntityExists(localPlayer))
                orderRequester = _identity.GetIdentityShortInfo(localPlayer.Value, Owner) ?? orderRequester;

            _orderRequester = orderRequester;
            _orderMenu = new ADTCargoConsoleOrderMenu();
            _orderMenu.Amount.IsValid = amount => amount > 0 && amount <= OrderCapacity;
            _orderMenu.Amount.ValueChanged += _ => UpdateProductRequirement();
            _menu.OnClose += () => _orderMenu?.Close();
            _menu.OnClose += Close;
            _menu.OnItemSelected += row =>
            {
                if (row != null)
                    OpenOrderForProduct(row);
            };
            _menu.OnOrderApproved += ApproveOrder;
            _menu.OnOrderCanceled += RemoveOrder;
            _menu.OnBountyLabelPrinted += bounty => SendMessage(new ADTBountyPrintLabelMessage(bounty.Id, bounty.InstanceId, bounty.PromotionId, _station));
            _menu.OnBountyFrozen += bounty => SendMessage(new ADTBountyFreezeMessage(bounty.Id, bounty.InstanceId, _station));
            _orderMenu.SubmitButton.OnPressed += _ =>
            {
                if (AddOrder())
                    _orderMenu.Close();
            };

            _menu.OnAccountAction += (account, amount) =>
            {
                SendMessage(new CargoConsoleWithdrawFundsMessage(account, amount));
            };

            _menu.OnToggleUnboundedLimit += _ =>
            {
                SendMessage(new CargoConsoleToggleLimitMessage());
            };

            _menu.OpenCentered();
        }

        private void OpenOrderForProduct(ADTCargoProductRow row)
        {
            if (_orderMenu == null || row.Product == null)
                return;

            var product = row.Product;
            if (_menu == null || !_menu.VisibleProducts.Any(visible => visible.ID == product.ID) ||
                CargoReputationUi.GetLockReason(product, _reputation, _prototypes, _completedPromotions) != null)
                return;

            _product = product;
            _orderMenu.ProductName.Text = product.Name;
            _orderMenu.ProductName.ToolTip = product.Name;
            _orderMenu.Icon.Texture = row.Icon.Texture;
            _orderMenu.Requester.Text = _orderRequester ?? "";
            _orderMenu.Reason.Text = "";
            _orderMenu.Amount.Value = 1;
            UpdateProductRequirement();
            _orderMenu.OpenCentered();
            _orderMenu.SetPositionLast();
        }

        private void UpdateProductRequirement()
        {
            if (_orderMenu == null || _product == null || _menu == null)
                return;

            var isVisible = _menu.VisibleProducts.Any(visible => visible.ID == _product.ID);
            var requirement = CargoReputationUi.GetLockReason(_product, _reputation, _prototypes, _completedPromotions);
            var lockReason = !isVisible ? Loc.GetString("adt-cargo-reputation-product-unavailable") : requirement;
            var amount = _orderMenu.Amount.Value;
            if (lockReason == null && (amount < 1 || amount > OrderCapacity))
                lockReason = Loc.GetString("adt-cargo-console-quantity-invalid", ("capacity", OrderCapacity));

            _orderMenu.Description.SetMessage(FormattedMessage.FromUnformatted(_product.Description));
            _orderMenu.SupplierLabel.Text = CargoReputationUi.GetSupplierName(_product, _prototypes);
            _orderMenu.SupplierLabel.ToolTip = _orderMenu.SupplierLabel.Text;
            _orderMenu.CategoryLabel.Text = string.IsNullOrWhiteSpace(_product.Category)
                ? Loc.GetString("adt-cargo-supply-category-unspecified") : Loc.GetString(_product.Category);
            _orderMenu.CategoryLabel.ToolTip = _orderMenu.CategoryLabel.Text;
            _orderMenu.AccessLabel.Text = CargoReputationUi.GetAccessText(_product, _prototypes);
            _orderMenu.AccessLabel.ToolTip = _orderMenu.AccessLabel.Text;
            _orderMenu.ReputationLabel.Text = CargoReputationUi.GetReputationText(_product, _reputation, _prototypes, _completedPromotions);
            _orderMenu.ReputationLabel.ToolTip = _orderMenu.ReputationLabel.Text;
            var cost = _menu.GetProductCost(_product);
            _orderMenu.PointCost.Text = Loc.GetString("cargo-console-menu-points-amount", ("amount", cost));
            _orderMenu.EstimatedTotal.Text = Loc.GetString("adt-cargo-console-estimated-total",
                ("amount", (long) cost * Math.Max(0, amount)));
            _orderMenu.QuantityLimit.Text = Loc.GetString("adt-cargo-console-quantity-limit", ("capacity", OrderCapacity));
            _orderMenu.RequirementLabel.Visible = lockReason != null;
            _orderMenu.RequirementLabel.SetMessage(FormattedMessage.FromUnformatted(lockReason ?? string.Empty));
            _orderMenu.SubmitButton.Disabled = lockReason != null;
            _orderMenu.SubmitButton.ToolTip = lockReason;

            if (EntMan.TryGetComponent<CargoOrderConsoleComponent>(Owner, out var console))
            {
                var account = _prototypes.Index(console.Account);
                _orderMenu.FundingLabel.Text = Loc.GetString("adt-cargo-console-funding-account",
                    ("name", Loc.GetString(account.Name)), ("code", Loc.GetString(account.Code)));
                _orderMenu.FundingLabel.ToolTip = _orderMenu.FundingLabel.Text;
                _orderMenu.SubmitButton.Text = Loc.GetString(console.Mode switch
                {
                    CargoOrderConsoleMode.PrintSlip => "adt-cargo-console-submit-slip",
                    CargoOrderConsoleMode.SendToPrimary => "adt-cargo-console-submit-forward",
                    _ => "adt-cargo-console-submit-request",
                });
            }
        }

        private void Populate(List<CargoOrderData> orders)
        {
            if (_menu == null)
                return;

            _menu.PopulateCategories();
            _menu.PopulateProducts();
            _menu.PopulateOrders(orders, OrderCount, OrderCapacity);
            _menu.PopulateAccountActions();
            _menu.UpdateReputation();
        }

        protected override void UpdateState(BoundUserInterfaceState state)
        {
            base.UpdateState(state);

            if (state is not ADTCargoConsoleInterfaceState cState || !EntMan.TryGetComponent<CargoOrderConsoleComponent>(Owner, out var orderConsole))
                return;
            var station = EntMan.GetEntity(cState.Station);
            _station = cState.Station;

            OrderCapacity = cState.Capacity;
            OrderCount = cState.Count;
            BankBalance = _cargoSystem.GetBalanceFromAccount(station, orderConsole.Account);
            AccountName = cState.Name;
            if (_menu == null)
                return;

            _menu.ProductCatalogue = cState.Products;
            _menu.ProductCosts = cState.ProductCosts;
            _menu.Reputation = cState.Reputation;
            _reputation = cState.Reputation;
            _menu.CompletedPromotions = cState.CompletedPromotions;
            _completedPromotions = cState.CompletedPromotions;
            _menu.ShuttleCapacityLabel.Text = Loc.GetString(
                "cargo-console-menu-order-capacity-number",
                ("count", OrderCount),
                ("capacity", OrderCapacity)
            );

            _menu.UpdateStation(station);
            Populate(cState.Orders);
            _menu.PopulateAcceptedBounties(cState.AcceptedBounties, cState.NextFreezeTime);
            UpdateProductRequirement();
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (!disposing)
                return;

            _orderMenu?.Close();
            _menu?.Dispose();
            _orderMenu?.Dispose();
        }

        private bool AddOrder()
        {
            if (_product == null || _menu == null ||
                !_menu.VisibleProducts.Any(visible => visible.ID == _product.ID) ||
                CargoReputationUi.GetLockReason(_product, _reputation, _prototypes, _completedPromotions) != null)
            {
                UpdateProductRequirement();
                return false;
            }

            var orderAmt = _orderMenu?.Amount.Value ?? 0;
            if (orderAmt < 1 || orderAmt > OrderCapacity)
                return false;

            SendMessage(new CargoConsoleAddOrderMessage(
                _orderMenu?.Requester.Text ?? "",
                _orderMenu?.Reason.Text ?? "",
                _product.ID,
                orderAmt));
            return true;
        }

        private void RemoveOrder(CargoOrderData? order)
        {
            if (order == null)
                return;
            SendMessage(new CargoConsoleRemoveOrderMessage(order.OrderId));
        }

        private void ApproveOrder(CargoOrderData? order)
        {
            if (order == null)
                return;
            if (EntMan.TryGetComponent<CargoOrderConsoleComponent>(Owner, out var console) &&
                order.Account == console.Account && OrderCount >= OrderCapacity)

                return;
            SendMessage(new CargoConsoleApproveOrderMessage(order.OrderId));
        }
    }
}
