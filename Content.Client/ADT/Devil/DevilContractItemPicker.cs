using System.Numerics;
using System.Globalization;
using Content.Client.ADT.SpawnMenu;
using Content.Client.ADT.SpawnMenu.UI;
using Content.Shared.ADT.Devil;
using Content.Shared.ADT.SpawnMenu;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Devil;

public sealed class DevilContractItemPicker : IDisposable
{
    private readonly ADTEntitySpawnWindow _window = new();
    private readonly List<ADTSpawnListItem> _items = new();
    private readonly List<(string Raw, string Normalized)> _tags = new();
    private readonly Action<EntityPrototype> _selected;
    private static readonly HashSet<string> Favorites = new();
    private static readonly List<string> Recent = new();
    private ADTEntitySpawnIndex? _index;
    private ADTSpawnCategoryNode? _category;
    private ADTSpawnSearchQuery _query = ADTSpawnSearchQuery.Parse(string.Empty);

    public bool IsOpen => _window.IsOpen;

    public DevilContractItemPicker(Action<EntityPrototype> selected)
    {
        _selected = selected;
        _window.Title = Loc.GetString("adt-devil-contract-catalog-title");
        _window.ConfigurePicker(prototype => Loc.GetString("adt-devil-contract-catalog-row-price",
            ("price", FormatPrice(prototype))));
        _window.SetFavoriteChecker(Favorites.Contains);
        var catalog = _window.Contents.GetChild(0);
        _window.Contents.RemoveChild(catalog);
        _window.Contents.AddChild(DevilWindowLayout.Scroll(catalog));
        _window.OnPrototypeSelected += prototype =>
        {
            _window.SetSelected(prototype);
            _window.ConfirmPickerButton.Disabled = prototype == null;
        };
        _window.ConfirmPickerButton.OnPressed += _ =>
        {
            if (_window.SelectedPrototype is { } prototype)
                Select(prototype);
        };
        _window.OnClose += Dispose;
        _window.OnSearchChanged += text =>
        {
            _query = ADTSpawnSearchQuery.Parse(text);
            Refresh();
        };
        _window.OnCategorySelected += category =>
        {
            _category = category;
            Refresh();
        };
        _window.OnFavoriteToggled += prototype =>
        {
            if (!Favorites.Add(prototype.ID))
                Favorites.Remove(prototype.ID);
            Refresh();
        };
        _window.OnTagToggled += (raw, normalized, add) =>
        {
            _tags.RemoveAll(tag => tag.Normalized == normalized);
            if (add)
                _tags.Add((raw, normalized));
            Refresh();
        };
    }

    public async void OpenCentered()
    {
        _window.ShowLoading();
        DevilWindowLayout.Open(_window, new Vector2(900, 620));
        var controller = IoCManager.Resolve<IUserInterfaceManager>().GetUIController<ADTEntitySpawningUIController>();
        var index = await controller.GetPickerIndex();
        if (_window.Disposed)
            return;

        if (index == null)
        {
            _window.ShowCatalogError();
            return;
        }

        _index = index;
        _window.SetCategories(index.Roots.FindAll(root => !root.Service), index.All);
        Refresh();
    }

    public void Close()
    {
        if (!_window.Disposed)
            _window.Close();
    }

    public void Dispose()
    {
        if (_window.Disposed)
            return;

        _window.OnClose -= Dispose;
        _window.Dispose();
    }

    public static string FormatPrice(EntityPrototype prototype) =>
        DevilContractCatalog.GetPrice(prototype).ToString("0.##", CultureInfo.CurrentCulture);

    private void Select(EntityPrototype prototype)
    {
        Recent.Remove(prototype.ID);
        Recent.Insert(0, prototype.ID);
        if (Recent.Count > 30)
            Recent.RemoveAt(30);

        _selected(prototype);
        Close();
    }

    private void Refresh()
    {
        if (_index is not { } index)
            return;

        foreach (var node in index.Nodes)
            node.Count = 0;

        var category = _category ?? index.All;
        _items.Clear();
        foreach (var entry in index.Entries)
        {
            if (entry.ServiceCategory != null || !DevilContractCatalog.IsEligible(entry.Prototype) ||
                !_query.Matches(entry, index) ||
                !_tags.TrueForAll(tag => entry.HasTag(tag.Normalized)))
                continue;

            var normal = entry.Category ?? index.Other;
            var favorite = Favorites.Contains(entry.Prototype.ID);
            var recent = Recent.Contains(entry.Prototype.ID);
            index.All.Count++;
            if (favorite)
                index.Favorites.Count++;
            if (recent)
                index.Recent.Count++;
            if (entry.Untranslated && index.Untranslated is { } untranslated)
                untranslated.Count++;
            Count(normal);

            var show = category == index.All ||
                category == index.Favorites && favorite ||
                category == index.Recent && recent ||
                category == index.Untranslated && entry.Untranslated ||
                category.Contains(normal);
            if (show)
                _items.Add(new ADTSpawnListItem(entry, [entry]));
        }

        if (_query.RankToken != null)
            _items.Sort((a, b) => _query.Rank(a.Representative).CompareTo(_query.Rank(b.Representative)));
        else if (category == index.Recent)
            _items.Sort((a, b) => Recent.IndexOf(a.Representative.Prototype.ID).CompareTo(Recent.IndexOf(b.Representative.Prototype.ID)));

        _window.SetTagBar(_tags);
        _window.UpdateCategoryCounts(hideEmpty: !(_query.IsEmpty && _tags.Count == 0));
        if (_window.SelectedPrototype is { } selected && !_items.Exists(item => item.Contains(selected)))
        {
            _window.SetSelected(null);
            _window.ConfirmPickerButton.Disabled = true;
        }

        _window.SetItems(_items, _items.Count);
    }

    private static void Count(ADTSpawnCategoryNode? node)
    {
        for (; node != null; node = node.Parent)
            node.Count++;
    }
}
