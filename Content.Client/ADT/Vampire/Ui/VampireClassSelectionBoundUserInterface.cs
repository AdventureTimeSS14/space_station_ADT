using System.Linq;
using Content.Client.ADT.UserInterface.Controls;
using Content.Shared.ADT.Vampire;
using Content.Shared.ADT.Vampire.Prototypes;
using JetBrains.Annotations;
using Robust.Client.GameObjects;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Vampire.Ui;

[UsedImplicitly]
public sealed partial class VampireClassSelectionBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IResourceCache _cache = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;

    private ADTClassRadialMenu? _menu;

    protected override void Open()
    {
        base.Open();

        var sprite = EntMan.System<SpriteSystem>();
        var options = _proto.EnumeratePrototypes<VampireClassPrototype>()
            .Where(c => c.Selectable)
            .OrderBy(c => c.Order)
            .Select(c => new ADTClassRadialOption(
                c.ID,
                Loc.GetString(c.Name),
                c.Description is { } description ? Loc.GetString(description) : string.Empty,
                c.Color,
                c.Icon is { } icon ? sprite.Frame0(icon) : null));

        _menu = new ADTClassRadialMenu(options, Loc.GetString("vampire-class-menu-hint"), _cache);
        _menu.OnClassSelected += Select;
        _menu.OnPopupHide += Close;

        _ui.ModalRoot.AddChild(_menu);
        _menu.OpenAtScreenPosition(_ui.MousePositionScaled.Position);
    }

    private void Select(string classId)
    {
        SendPredictedMessage(new VampireClassSelectedMessage(classId));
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
