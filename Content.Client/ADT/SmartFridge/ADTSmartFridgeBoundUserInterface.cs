using Content.Client.SmartFridge;
using Content.Shared.SmartFridge;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.SmartFridge;

public sealed class ADTSmartFridgeBoundUserInterface : SmartFridgeBoundUserInterface
{
    private ADTSmartFridgeMenu? _menu;

    public ADTSmartFridgeBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        if (IsOpened)
            return;

        IsOpened = true;

        _menu = this.CreateWindow<ADTSmartFridgeMenu>();
        _menu.OnItemSelected += OnItemSelected;
        _menu.OnDeleteEmpty += OnDeleteEmpty;
        Refresh();
    }

    public new void Refresh()
    {
        if (_menu is not { } menu || !EntMan.TryGetComponent(Owner, out SmartFridgeComponent? fridge))
            return;

        menu.SetFlavorText(Loc.GetString(fridge.FlavorText));
        menu.Populate((Owner, fridge));
    }

    private void OnItemSelected(SmartFridgeEntry entry)
    {
        SendMessage(new SmartFridgeDispenseItemMessage(entry));
    }

    private void OnDeleteEmpty(SmartFridgeEntry entry)
    {
        SendMessage(new SmartFridgeDeleteEmptyMessage(entry));
    }
}
