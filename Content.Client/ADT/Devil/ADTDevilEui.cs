using System.Globalization;
using System.Numerics;
using Content.Client.ADT.Conjurer;
using Content.Client.Eui;
using Content.Shared.ADT.Conjurer;
using Content.Shared.ADT.Devil;
using Content.Shared.Eui;
using Content.Shared.FixedPoint;
using Robust.Client.GameObjects;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Devil;

public sealed partial class ADTDevilContractEui : BaseEui
{
    [Dependency] private IPrototypeManager _prototypes = default!;

    private readonly DevilContractWindow _window = new();
    private List<ConjurerCatalogEntry>? _catalog;
    private ConjurerWindow? _itemPicker;

    public ADTDevilContractEui()
    {
        IoCManager.InjectDependencies(this);

        _window.OnAddTerm += choice => SendMessage(new DevilContractAdd(choice));
        _window.OnRemoveTerm += index => SendMessage(new DevilContractRemove(index));
        _window.OnOffer += () => SendMessage(new DevilContractOffer());
        _window.OnRefresh += () => SendMessage(new DevilContractRefresh());
        _window.OnItemRequested += OpenItemPicker;
    }

    public override void Opened()
    {
        base.Opened();

        _window.OnClose += OnWindowClosed;
        SendMessage(new DevilContractCatalogRequest());
        DevilContractWindow.OpenFitted(_window, new Vector2(865, 635));
    }

    public override void Closed()
    {
        base.Closed();

        _window.OnClose -= OnWindowClosed;
        _itemPicker?.Close();
        _window.Close();
    }

    private void OnWindowClosed()
    {
        _itemPicker?.Close();
        SendMessage(new CloseEuiMessage());
    }

    public override void HandleState(EuiStateBase state)
    {
        if (state is DevilContractState contract)
            _window.SetState(contract);
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        if (msg is not DevilContractCatalogMessage catalog)
            return;

        _catalog = catalog.Entries;
        _itemPicker?.SetCatalog(_catalog);
    }

    private void OpenItemPicker()
    {
        if (_itemPicker is { IsOpen: true })
            return;

        _itemPicker = new ConjurerWindow();
        _itemPicker.SetPickerMode(Loc.GetString("adt-devil-contract-catalog-title"),
            Loc.GetString("adt-devil-contract-catalog-confirm"),
            FormatSouls);
        _itemPicker.OnPick += PickItem;

        if (_catalog != null)
            _itemPicker.SetCatalog(_catalog);

        _itemPicker.OpenCentered();
    }

    private void PickItem(string id)
    {
        var index = _catalog?.FindIndex(entry => entry.Id == id) ?? -1;
        if (index < 0 || !_prototypes.TryIndex<EntityPrototype>(id, out var prototype))
            return;

        _window.SetItem(id, prototype.Name, _catalog![index].Cost.Float().ToString("0.##", CultureInfo.CurrentCulture));
        _itemPicker?.Close();
    }

    private static string FormatSouls(FixedPoint2 cost)
    {
        return Loc.GetString("adt-devil-contract-catalog-row-price", ("price", cost.Float().ToString("0.##", CultureInfo.CurrentCulture)));
    }
}

public sealed partial class ADTDevilDisguiseEui : BaseEui
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IResourceCache _resources = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;

    private const float FrameWidth = 64;

    private readonly DefaultWindow _window = new()
    {
        Title = Loc.GetString("adt-devil-disguise-title"),
        MinSize = new Vector2(280, 310),
    };

    private readonly BoxContainer _list = new()
    {
        Orientation = BoxContainer.LayoutOrientation.Vertical,
    };

    public ADTDevilDisguiseEui()
    {
        IoCManager.InjectDependencies(this);

        var scroll = new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            HScrollEnabled = false,
        };
        scroll.AddChild(_list);

        var frame = new PanelContainer
        {
            PanelOverride = DevilContractWindow.CreateScrollFrame(_resources),
        };
        frame.AddChild(scroll);

        _window.Contents.AddChild(frame);
    }

    public override void Opened()
    {
        base.Opened();

        _window.OnClose += OnWindowClosed;
        DevilContractWindow.OpenFitted(_window, new Vector2(280, 410));
    }

    public override void Closed()
    {
        base.Closed();

        _window.OnClose -= OnWindowClosed;
        _window.Close();
    }

    private void OnWindowClosed()
    {
        SendMessage(new CloseEuiMessage());
    }

    public override void HandleState(EuiStateBase state)
    {
        if (state is not DevilDisguiseState disguise)
            return;

        var sprites = _entities.System<SpriteSystem>();
        var buttons = new List<Button>();
        _list.RemoveAllChildren();

        foreach (var target in disguise.Targets)
        {
            _list.AddChild(CreateRow(target, sprites, buttons));
        }

        _list.Measure(new Vector2(float.PositiveInfinity));

        foreach (var button in buttons)
        {
            button.ClipText = true;
        }

        var width = Math.Max(280, _list.DesiredSize.X + FrameWidth);
        var available = _ui.WindowRoot.Size.X - 32;
        _window.SetSize = new Vector2(available > 0 ? Math.Min(width, available) : width, _window.Height);
    }

    private Control CreateRow(DevilContractTarget target, SpriteSystem sprites, List<Button> buttons)
    {
        var row = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 6,
        };

        var size = new Vector2(36, 36);
        if (_entities.TryGetEntity(target.Entity, out var entity) && _entities.HasComponent<SpriteComponent>(entity))
        {
            var view = new SpriteView
            {
                SetSize = size,
                Stretch = SpriteView.StretchMode.Fit,
                MouseFilter = Control.MouseFilterMode.Ignore,
            };
            view.SetEntity(entity.Value);
            row.AddChild(view);
        }
        else
        {
            row.AddChild(new TextureRect
            {
                SetSize = size,
                Texture = target.PreviewPrototype is { } prototype ? sprites.GetPrototypeIcon(prototype).Default : null,
                Stretch = TextureRect.StretchMode.KeepAspectCentered,
            });
        }

        var button = new Button
        {
            Text = target.Name,
            ToolTip = target.Name,
            HorizontalExpand = true,
        };
        button.OnPressed += _ => SendMessage(new DevilDisguiseChoose(target.Entity));
        row.AddChild(button);
        buttons.Add(button);

        return row;
    }
}
