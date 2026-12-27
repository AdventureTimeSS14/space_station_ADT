using Content.Client.UserInterface.Systems.Storage.Controls;
using Content.Shared.ADT.CCVar;
using Robust.Client.UserInterface;

namespace Content.Client.UserInterface.Systems.Storage;

public sealed partial class StorageUIController
{
    public const int MinCompactColumns = 5;
    public const int MaxCompactColumns = 20;
    public const int MinCompactRows = 3;
    public const int MaxCompactRows = 10;

    public bool CompactLargeStorage => _configuration.GetCVar(ADTCCVars.CompactLargeStorage);

    public Vector2i CompactStorageSize => new(
        _configuration.GetCVar(ADTCCVars.CompactStorageFullWidth)
            ? int.MaxValue
            : Math.Clamp(_configuration.GetCVar(ADTCCVars.CompactStorageColumns), MinCompactColumns, MaxCompactColumns),
        Math.Clamp(_configuration.GetCVar(ADTCCVars.CompactStorageRows), MinCompactRows, MaxCompactRows));

    public void ScrollUnderGhost(ItemGridPiece ghost, GUIMouseWheelEventArgs args)
    {
        var filter = ghost.MouseFilter;
        ghost.MouseFilter = Control.MouseFilterMode.Ignore;
        var target = UIManager.MouseGetControl(args.GlobalPixelPosition);
        ghost.MouseFilter = filter;

        while (target != null && target is not StorageWindow)
        {
            target = target.Parent;
        }

        if (target is StorageWindow window)
            window.ScrollRows(args);
    }
}
