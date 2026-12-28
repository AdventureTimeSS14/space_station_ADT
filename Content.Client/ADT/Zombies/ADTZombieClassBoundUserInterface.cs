using System.Linq;
using Content.Client.ADT.UserInterface.Controls;
using Content.Shared.ADT.Zombies;
using JetBrains.Annotations;
using Robust.Client.GameObjects;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Zombies;

[UsedImplicitly]
public sealed partial class ADTZombieClassBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IResourceCache _cache = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;

    private ADTClassRadialMenu? _menu;

    protected override void Open()
    {
        base.Open();

        var sprite = EntMan.System<SpriteSystem>();
        var options = _proto.EnumeratePrototypes<ADTZombieClassPrototype>()
            .OrderBy(c => c.Order)
            .Select(c => new ADTClassRadialOption(
                c.ID,
                Loc.GetString(c.Name),
                Loc.GetString(c.Description),
                c.Color,
                sprite.Frame0(c.Icon)));

        _menu = new ADTClassRadialMenu(options, Loc.GetString("adt-zombie-class-menu-hint"), _cache)
        {
            AccentColor = Color.FromHex("#4f6b2a"),
            CenterColor = Color.FromHex("#0b1006"),
            HintColor = Color.FromHex("#b3c49a"),
            TextColor = Color.FromHex("#dde6cf"),
        };
        _menu.OnClassSelected += Select;
        _menu.OnPopupHide += Close;

        _ui.ModalRoot.AddChild(_menu);
        _menu.OpenAtScreenPosition(_ui.MousePositionScaled.Position);
    }

    private void Select(string zombieClass)
    {
        SendMessage(new ADTZombieClassSelectedMessage(zombieClass));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (!disposing || _menu == null)
            return;

        _menu.OnPopupHide -= Close;
        _menu.Close();
        _menu.Orphan();
        _menu = null;
    }
}
