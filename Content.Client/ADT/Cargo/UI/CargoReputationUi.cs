using System.Linq;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.ADT.Cargo.Prototypes;
using Content.Shared.Cargo.Prototypes;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Cargo.UI;

public static class CargoReputationUi
{
    public static string GetSupplierName(CargoProductPrototype product, IPrototypeManager prototypes)
    {
        if (product.Corporation is not { } corporationId)
            return Loc.GetString("adt-cargo-supply-supplier-neutral");

        return prototypes.Resolve(corporationId, out var corporation)
            ? Loc.GetString(corporation.Name)
            : Loc.GetString("adt-cargo-supply-supplier-unspecified");
    }

    public static string GetSupplierAbbreviation(CargoProductPrototype product, IPrototypeManager prototypes)
    {
        if (product.Corporation is not { } corporationId)
            return Loc.GetString("adt-cargo-supply-supplier-neutral-short");

        return prototypes.Resolve(corporationId, out var corporation) && corporation.Abbreviation is { } abbreviation
            ? Loc.GetString(abbreviation)
            : Loc.GetString("adt-cargo-supply-supplier-unspecified-short");
    }

    public static string GetAccessText(CargoProductPrototype product, IPrototypeManager prototypes)
    {
        var deliveredId = product.Container is { } container ? (EntProtoId)container.Entity : product.Product;
        if (!prototypes.Resolve(deliveredId, out var delivered))
            return Loc.GetString("adt-cargo-supply-access-unspecified");

        if (!delivered.TryComp<AccessReaderComponent>(out var reader, IoCManager.Resolve<IComponentFactory>()) ||
            !reader.Enabled)
        {
            return Loc.GetString("adt-cargo-supply-access-none");
        }

        if (reader.ContainerAccessProvider != null)
            return Loc.GetString("adt-cargo-supply-access-unspecified");

        var unrestricted = reader.AccessLists.Count == 0 || reader.AccessLists.Any(group => group.Count == 0);
        if (reader.AccessKeys.Count > 0 && (!unrestricted || reader.DenyTags.Count > 0))
            return Loc.GetString("adt-cargo-supply-access-unspecified");

        var groups = new List<string>();
        if (!unrestricted)
        {
            foreach (var group in reader.AccessLists)
            {
                var names = GetAccessNames(group, prototypes);
                if (names == null)
                    return Loc.GetString("adt-cargo-supply-access-unspecified");

                var groupText = JoinAccessNames(names);
                groups.Add(names.Count == 1
                    ? groupText
                    : Loc.GetString("adt-cargo-supply-access-all-of", ("access", groupText)));
            }
        }

        var requirement = groups.Count switch
        {
            0 => Loc.GetString("adt-cargo-supply-access-no-requirement"),
            1 => groups[0],
            _ => Loc.GetString("adt-cargo-supply-access-one-of", ("groups", JoinAccessNames(groups))),
        };

        if (reader.DenyTags.Count > 0)
        {
            var deniedNames = GetAccessNames(reader.DenyTags, prototypes);
            if (deniedNames == null)
                return Loc.GetString("adt-cargo-supply-access-unspecified");

            var denied = Loc.GetString("adt-cargo-supply-access-denied", ("access", JoinAccessNames(deniedNames)));
            requirement = unrestricted
                ? denied
                : Loc.GetString("adt-cargo-supply-access-restricted", ("required", requirement), ("denied", denied));
        }

        return Loc.GetString("adt-cargo-supply-access", ("access", requirement));
    }

    public static string GetReputationText(
        CargoProductPrototype product,
        IReadOnlyDictionary<ProtoId<CargoCorporationPrototype>, int> reputation,
        IPrototypeManager prototypes,
        IReadOnlySet<string>? completedPromotions = null)
    {
        return FormatReputationText(product, prototypes, reputation, completedPromotions);
    }

    private static List<string>? GetAccessNames(
        IEnumerable<ProtoId<AccessLevelPrototype>> access,
        IPrototypeManager prototypes)
    {
        var names = new List<string>();
        foreach (var id in access)
        {
            if (!prototypes.Resolve(id, out var prototype) || string.IsNullOrWhiteSpace(prototype.Name))
                return null;

            names.Add(prototype.GetAccessLevelName());
        }

        names.Sort(StringComparer.CurrentCulture);
        return names;
    }

    private static string JoinAccessNames(IEnumerable<string> names)
    {
        return string.Join(Loc.GetString("adt-cargo-supply-list-separator"), names);
    }

    private static string FormatReputationText(
        CargoProductPrototype product,
        IPrototypeManager prototypes,
        IReadOnlyDictionary<ProtoId<CargoCorporationPrototype>, int>? reputation = null,
        IReadOnlySet<string>? completedPromotions = null)
    {
        if (product.Corporation is not { } corporationId)
            return Loc.GetString("adt-cargo-supply-reputation-none");

        if (!prototypes.Resolve(corporationId, out var corporation))
            return Loc.GetString("adt-cargo-supply-reputation-unspecified");

        if (reputation == null)
            return Loc.GetString("adt-cargo-supply-reputation-required", ("required", product.RequiredReputationLevel));

        var points = reputation.GetValueOrDefault(corporationId, corporation.InitialReputation);
        return Loc.GetString("adt-cargo-supply-reputation-current",
            ("current", corporation.GetEffectiveLevel(points, completedPromotions)),
            ("required", product.RequiredReputationLevel));
    }

    public static string? GetLockReason(
        CargoProductPrototype product,
        IReadOnlyDictionary<ProtoId<CargoCorporationPrototype>, int> reputation,
        IPrototypeManager prototypes,
        IReadOnlySet<string>? completedPromotions = null)
    {
        if (product.Corporation is not { } corporationId)
            return null;

        if (!prototypes.Resolve(corporationId, out var corporation))
            return Loc.GetString("adt-cargo-reputation-unavailable");

        var points = reputation.GetValueOrDefault(corporationId, corporation.InitialReputation);
        if (corporation.GetEffectiveLevel(points, completedPromotions) >= product.RequiredReputationLevel)
            return null;

        return Loc.GetString("adt-cargo-reputation-locked",
            ("corporation", Loc.GetString(corporation.Name)),
            ("level", product.RequiredReputationLevel),
            ("reputation", corporation.GetThreshold(product.RequiredReputationLevel)));
    }

    private static bool HasCrateAccessRequirement(CargoProductPrototype product, IPrototypeManager prototypes)
    {
        var deliveredId = product.Container is { } container ? (EntProtoId) container.Entity : product.Product;
        if (!prototypes.Resolve(deliveredId, out var delivered) ||
            !delivered.TryComp<AccessReaderComponent>(out var reader, IoCManager.Resolve<IComponentFactory>()) ||
            !reader.Enabled)
            return false;

        return reader.ContainerAccessProvider != null || reader.DenyTags.Count > 0 ||
               reader.AccessLists.Count > 0 && reader.AccessLists.All(group => group.Count > 0);
    }

    public static ADTCargoProductRow CreateProductControl(
        CargoProductPrototype product,
        int cost,
        SpriteSystem sprites,
        string? lockReason,
        IPrototypeManager prototypes,
        IReadOnlyDictionary<ProtoId<CargoCorporationPrototype>, int>? reputation = null,
        IReadOnlySet<string>? completedPromotions = null)
    {
        var icon = product.Icon.Equals(SpriteSpecifier.Invalid)
            ? prototypes.Resolve(product.Product, out var entity) ? sprites.Frame0(entity) : null
            : sprites.Frame0(product.Icon);

        var row = new ADTCargoProductRow
        {
            Icon = { Texture = icon },
        };
        UpdateProductControl(row, product, cost, lockReason, prototypes, reputation, completedPromotions);
        return row;
    }

    public static void UpdateProductControl(
        ADTCargoProductRow row,
        CargoProductPrototype product,
        int cost,
        string? lockReason,
        IPrototypeManager prototypes,
        IReadOnlyDictionary<ProtoId<CargoCorporationPrototype>, int>? reputation = null,
        IReadOnlySet<string>? completedPromotions = null)
    {
        var supplierCategory = Loc.GetString("adt-cargo-supply-supplier-category",
            ("supplier", GetSupplierName(product, prototypes)),
            ("category", string.IsNullOrWhiteSpace(product.Category)
                ? Loc.GetString("adt-cargo-supply-category-unspecified")
                : Loc.GetString(product.Category)));
        var accessText = GetAccessText(product, prototypes);
        var reputationText = reputation != null
            ? GetReputationText(product, reputation, prototypes, completedPromotions)
            : FormatReputationText(product, prototypes);
        var priceText = Loc.GetString("cargo-console-menu-points-amount", ("amount", cost));
        var tooltip = string.Join("\n", new[]
        {
            product.Name,
            product.Description,
            supplierCategory,
            accessText,
            reputationText,
            lockReason,
        }.Where(text => !string.IsNullOrWhiteSpace(text)));

        row.Product = product;
        row.ToolTip = tooltip;
        row.ProductName.Text = product.Name;
        row.ProductName.ToolTip = tooltip;
        row.Description.Text = product.Description;
        row.SupplierLabel.Text = GetSupplierAbbreviation(product, prototypes);
        row.SupplierLabel.ToolTip = GetSupplierName(product, prototypes);
        row.SupplierCategory.Text = supplierCategory;
        row.SupplierCategory.ToolTip = supplierCategory;
        row.AccessBadge.ToolTip = accessText;
        row.AccessBadge.Visible = HasCrateAccessRequirement(product, prototypes);
        row.AccessText.Text = accessText;
        row.AccessText.ToolTip = accessText;
        row.ReputationText.Text = reputationText;
        row.ReputationText.ToolTip = reputationText;
        row.ReputationBadge.Visible = lockReason != null;
        row.ReputationBadge.ToolTip = lockReason;
        row.ReputationBadgeText.Text = Loc.GetString("adt-cargo-supply-locked-badge",
            ("level", product.RequiredReputationLevel));
        row.PriceLabel.Text = priceText;
        row.MainButton.Disabled = lockReason != null;
        row.MainButton.ToolTip = lockReason ?? tooltip;
        row.LockReasonText.Visible = lockReason != null;
        row.LockReasonText.SetMessage(FormattedMessage.FromUnformatted(lockReason ?? string.Empty));
        row.LockReasonText.ToolTip = lockReason;
    }
}
