using Robust.Client.UserInterface;

namespace Content.Client.UserInterface.Systems.Storage.Controls;

public sealed partial class ItemGridPiece
{
    protected override void MouseWheel(GUIMouseWheelEventArgs args)
    {
        base.MouseWheel(args);

        if (_storageController.IsDragging && _storageController.DraggingGhost == this)
            _storageController.ScrollUnderGhost(this, args);
    }
}
