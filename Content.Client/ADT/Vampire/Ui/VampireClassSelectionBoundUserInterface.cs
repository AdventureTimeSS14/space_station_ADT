using System.Linq;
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

    private VampireClassRadialMenu? _menu;

    protected override void Open()
    {
        base.Open();

        var classes = _proto.EnumeratePrototypes<VampireClassPrototype>()
            .Where(c => c.Selectable)
            .OrderBy(c => c.Order);

        _menu = new VampireClassRadialMenu(classes, EntMan.System<SpriteSystem>(), _cache);
        _menu.OnClassSelected += Select;
        _menu.OnPopupHide += Close;

        _ui.ModalRoot.AddChild(_menu);
        _menu.OpenAtScreenPosition(_ui.MousePositionScaled.Position);
    }

    private void Select(ProtoId<VampireClassPrototype> classId)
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
