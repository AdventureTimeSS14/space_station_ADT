using System.Linq;
using Content.Shared.ADT.Heretic.Prototypes;
using Content.Shared.Heretic;
using Content.Shared.Heretic.Prototypes;
using Content.Shared.Store;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Heretic.UI.Store;

public enum HereticNodeStatus : byte
{
    Learned,
    Buyable,
    Unaffordable,
    Locked,
}

public sealed class HereticNodeEntry
{
    public required ListingPrototype Listing { get; init; }
    public HereticKnowledgePrototype? Knowledge { get; init; }
    public HereticRitualPrototype? Ritual { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public List<(string Name, int Count)> RecipeIngredients { get; init; } = new();
    public string? RecipeCondition { get; init; }
    public Texture? Icon { get; init; }
    public int Cost { get; init; }
    public int Stage { get; init; }
    public bool IsSide { get; init; }
    public bool IsAscension { get; init; }
    public bool IsExcluded { get; init; }
    public string? Path { get; init; }
    public HereticNodeStatus Status { get; init; }
    public int RemainingStock { get; init; }
    public int MaxStock { get; init; }
}

public static class HereticStoreCatalogHelper
{
    public static List<string> GetPaths(IPrototypeManager protoMan)
    {
        return protoMan.EnumeratePrototypes<HereticPathPrototype>()
            .OrderBy(p => p.Order)
            .Select(p => p.ID)
            .ToList();
    }

    public static string GetPathCategoryId(string path)
    {
        return IoCManager.Resolve<IPrototypeManager>().TryIndex<HereticPathPrototype>(path, out var proto)
            ? proto.Category.Id
            : $"HereticPath{path}";
    }

    public static string GetPathName(string path)
    {
        return IoCManager.Resolve<IPrototypeManager>().TryIndex<HereticPathPrototype>(path, out var proto)
            ? Loc.GetString(proto.Name)
            : path;
    }

    public static List<HereticNodeEntry> BuildPathStarters(
        IPrototypeManager protoMan,
        SpriteSystem sprite,
        HereticComponent? heretic,
        IReadOnlyDictionary<string, ListingDataWithCostModifiers> availableListings,
        int balance)
    {
        var result = new List<HereticNodeEntry>();

        foreach (var path in GetPaths(protoMan))
        {
            var catId = GetPathCategoryId(path);
            var listing = protoMan.EnumeratePrototypes<ListingPrototype>()
                .Where(l => l.Categories.Contains(catId) && l.ProductHereticKnowledge != null)
                .Select(l => (Listing: l, Knowledge: protoMan.Index(l.ProductHereticKnowledge!.Value)))
                .Where(x => !x.Knowledge.SideKnowledge && x.Knowledge.Stage == 1)
                .Select(x => x.Listing)
                .FirstOrDefault();

            if (listing == null)
                continue;

            result.Add(CreateEntry(listing, protoMan, sprite, heretic, availableListings, balance, path));
        }

        return result;
    }

    public static List<HereticNodeEntry> BuildPathTree(
        string path,
        IPrototypeManager protoMan,
        SpriteSystem sprite,
        HereticComponent? heretic,
        IReadOnlyDictionary<string, ListingDataWithCostModifiers> availableListings,
        int balance,
        bool includeSideNodes = true)
    {
        var catId = GetPathCategoryId(path);
        var entries = new List<HereticNodeEntry>();

        foreach (var listing in protoMan.EnumeratePrototypes<ListingPrototype>())
        {
            if (!listing.Categories.Contains(catId))
                continue;

            var entry = CreateEntry(listing, protoMan, sprite, heretic, availableListings, balance, path);
            if (!includeSideNodes && entry.IsSide)
                continue;

            if (entry.Stage >= 20)
                continue;

            entries.Add(entry);
        }

        return entries
            .OrderBy(e => e.Stage)
            .ThenBy(e => e.IsSide)
            .ThenBy(e => e.Listing.Priority)
            .ThenBy(e => e.Cost)
            .ThenBy(e => e.Name)
            .ToList();
    }

    public static List<HereticNodeEntry> BuildSideShop(
        IPrototypeManager protoMan,
        SpriteSystem sprite,
        HereticComponent? heretic,
        IReadOnlyDictionary<string, ListingDataWithCostModifiers> availableListings,
        int balance)
    {
        var entries = new List<HereticNodeEntry>();
        var currentPath = heretic?.CurrentPath;

        foreach (var listing in protoMan.EnumeratePrototypes<ListingPrototype>())
        {
            if (!listing.Categories.Contains("HereticPathSide"))
                continue;

            HereticKnowledgePrototype? knowledge = null;
            if (listing.ProductHereticKnowledge != null &&
                protoMan.TryIndex(listing.ProductHereticKnowledge.Value, out var kProto))
            {
                knowledge = kProto;
            }

            if (knowledge != null && knowledge.Stage >= 20)
                continue;

            if (knowledge?.Path != null && currentPath != null && knowledge.Path != currentPath)
                continue;

            var entry = CreateEntry(listing, protoMan, sprite, heretic, availableListings, balance, knowledge?.Path);
            entries.Add(entry);
        }

        return entries
            .OrderBy(e => e.Knowledge == null ? 1 : 0)
            .ThenBy(e => e.Stage)
            .ThenBy(e => e.Cost)
            .ThenBy(e => e.Name)
            .ToList();
    }

    public static HereticNodeEntry CreateEntry(
        ListingPrototype listing,
        IPrototypeManager protoMan,
        SpriteSystem sprite,
        HereticComponent? heretic,
        IReadOnlyDictionary<string, ListingDataWithCostModifiers> availableListings,
        int balance,
        string? fallbackPath = null)
    {
        HereticKnowledgePrototype? knowledge = null;
        if (listing.ProductHereticKnowledge != null &&
            protoMan.TryIndex(listing.ProductHereticKnowledge.Value, out var kProto))
        {
            knowledge = kProto;
        }

        HereticRitualPrototype? ritual = null;
        if (knowledge?.RitualPrototypes is { Count: > 0 } &&
            protoMan.TryIndex(knowledge.RitualPrototypes[0], out var rProto))
        {
            ritual = rProto;
        }

        var path = knowledge?.Path ?? fallbackPath;
        var stage = knowledge?.Stage ?? 0;
        var isSide = knowledge?.SideKnowledge ?? listing.Categories.Contains("HereticPathSide");
        var isAscension = knowledge != null && !isSide && stage >= 9;

        var cost = GetCost(listing, availableListings);
        var name = ListingLocalisationHelpers.GetLocalisedNameOrEntityName(listing, protoMan);
        var desc = ListingLocalisationHelpers.GetLocalisedDescriptionOrEntityDescription(listing, protoMan);

        var icon = ResolveIcon(listing, ritual, protoMan, sprite);
        var (ingredients, condition) = BuildRecipe(ritual, protoMan);

        var isAvailable = availableListings.TryGetValue(listing.ID, out var liveData);
        var isLearned = false;

        if (!isAvailable && heretic != null)
        {
            if (knowledge != null && heretic.LearnedKnowledge.Contains(knowledge.ID))
                isLearned = true;
            else if (heretic.PurchasedListings.GetValueOrDefault(listing.ID) > 0)
                isLearned = true;
        }

        var status = HereticNodeStatus.Locked;
        var isExcluded = false;
        if (isLearned)
        {
            status = HereticNodeStatus.Learned;
        }
        else if (isAvailable && liveData != null && !liveData.Locked)
        {
            status = balance >= cost ? HereticNodeStatus.Buyable : HereticNodeStatus.Unaffordable;
        }
        else if (heretic != null && knowledge?.IncompatibleKnowledge != null)
        {
            foreach (var incompatible in knowledge.IncompatibleKnowledge)
            {
                if (heretic.LearnedKnowledge.Contains(incompatible.Id))
                {
                    isExcluded = true;
                    break;
                }
            }
        }

        var maxStock = listing.ID is "HereticSideSoulBottle" or "HereticSandPathSustain" ? 3 : 1;
        var purchased = heretic?.PurchasedListings.GetValueOrDefault(listing.ID) ?? 0;
        if (liveData != null && liveData.PurchaseAmount > purchased)
            purchased = liveData.PurchaseAmount;
        var remaining = Math.Max(0, maxStock - purchased);

        return new HereticNodeEntry
        {
            Listing = listing,
            Knowledge = knowledge,
            Ritual = ritual,
            Name = name,
            Description = desc,
            RecipeIngredients = ingredients,
            RecipeCondition = condition,
            Icon = icon,
            Cost = cost,
            Stage = stage,
            IsSide = isSide,
            IsAscension = isAscension,
            IsExcluded = isExcluded,
            Path = path,
            Status = status,
            RemainingStock = remaining,
            MaxStock = maxStock,
        };
    }

    private static int GetCost(
        ListingPrototype listing,
        IReadOnlyDictionary<string, ListingDataWithCostModifiers> availableListings)
    {
        if (availableListings.TryGetValue(listing.ID, out var liveData))
        {
            foreach (var (_, amount) in liveData.Cost)
                return amount.Int();
        }

        foreach (var (_, amount) in listing.OriginalCost)
            return amount.Int();

        return 0;
    }

    private static Texture? ResolveIcon(
        ListingPrototype listing,
        HereticRitualPrototype? ritual,
        IPrototypeManager protoMan,
        SpriteSystem sprite)
    {
        if (listing.Icon != null)
            return sprite.Frame0(listing.Icon);

        if (listing.ProductEntity != null && protoMan.TryIndex(listing.ProductEntity.Value, out var entProto))
            return sprite.GetPrototypeIcon(entProto).Default;

        if (ritual != null)
            return sprite.Frame0(ritual.Icon);

        return sprite.Frame0(new SpriteSpecifier.Rsi(new ResPath("/Textures/ADT/Heretic/book.rsi"), "icon-on"));
    }

    private static (List<(string Name, int Count)> Ingredients, string? Condition) BuildRecipe(
        HereticRitualPrototype? ritual,
        IPrototypeManager protoMan)
    {
        var ingredients = new List<(string Name, int Count)>();
        if (ritual == null)
            return (ingredients, null);

        var loc = IoCManager.Resolve<ILocalizationManager>();

        if (ritual.RequiredTags != null)
        {
            foreach (var (tag, count) in ritual.RequiredTags.OrderBy(x => x.Key.Id))
            {
                ingredients.Add((GetIngredientName(tag.Id, loc), count));
            }
        }

        if (ritual.RequiredItems != null)
        {
            foreach (var (item, count) in ritual.RequiredItems.OrderBy(x => x.Key.Id))
            {
                ingredients.Add((GetIngredientName(item.Id, loc), count));
            }
        }

        if (ritual.RequiredEntityNames != null)
        {
            foreach (var (entityName, count) in ritual.RequiredEntityNames.OrderBy(x => x.Key))
            {
                var label = protoMan.TryIndex<EntityPrototype>(entityName, out var proto)
                    ? proto.Name
                    : entityName;
                ingredients.Add((label, count));
            }
        }

        string? condition = null;
        if (loc.TryGetString($"heretic-guide-behavior-{ritual.ID}", out var condText))
        {
            condition = condText;
        }

        return (ingredients, condition);
    }

    private static string GetIngredientName(string id, ILocalizationManager loc)
    {
        return loc.TryGetString($"heretic-guide-tag-{id}", out var localized) ? localized : id;
    }
}
