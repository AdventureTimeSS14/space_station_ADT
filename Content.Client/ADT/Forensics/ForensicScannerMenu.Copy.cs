using Content.Shared.Forensics.Components;
using Content.Shared.Popups;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Forensics;

public sealed partial class ForensicScannerMenu
{
    [Dependency] private IClipboardManager _clipboard = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IEntityManager _entities = default!;

    private void InitializeCopying()
    {
        NameButton.OnPressed += _ =>
        {
            if (!string.IsNullOrEmpty(NameLabel.Text))
                CopyText(NameLabel.Text);
        };
    }

    private bool TryUpdateCopyableDiagnostics(ForensicScannerComponent scanner)
    {
        Diagnostics.RemoveAllChildren();
        NameButton.Visible = !string.IsNullOrEmpty(scanner.LastScannedName);
        if (!NameButton.Visible)
            return false;

        AddSection(Loc.GetString("forensic-scanner-interface-fingerprints"), scanner.Fingerprints);
        AddSection(Loc.GetString("forensic-scanner-interface-fibers"), scanner.Fibers);
        AddSection(Loc.GetString("forensic-scanner-interface-dnas"), scanner.DNAs);
        AddSection(Loc.GetString("forensic-scanner-interface-residues"), scanner.Residues);
        return true;
    }

    private void AddSection(string heading, IEnumerable<string> values)
    {
        Diagnostics.AddChild(new Label { Text = heading });

        foreach (var value in values)
        {
            var button = new ContainerButton
            {
                HorizontalExpand = true,
                Children =
                {
                    new Label { Text = value }
                }
            };
            button.OnPressed += _ => CopyText(value);
            Diagnostics.AddChild(button);
        }

        Diagnostics.AddChild(new Control { MinHeight = 6 });
    }

    private void CopyText(string text)
    {
        _clipboard.SetText(text);
        _entities.System<SharedPopupSystem>().PopupCursor(Loc.GetString("ui-copy-text-in-pda"), _player.LocalEntity);
    }
}
