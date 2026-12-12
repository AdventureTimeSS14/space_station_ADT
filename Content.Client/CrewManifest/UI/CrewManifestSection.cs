using System.Numerics;
using Content.Shared.CrewManifest;
using Content.Shared.Roles;
using Content.Shared.StatusIcon;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Client.CrewManifest.UI;

public sealed class CrewManifestSection : BoxContainer
{
    public CrewManifestSection(
        IPrototypeManager prototypeManager,
        SpriteSystem spriteSystem,
        DepartmentPrototype section,
        List<CrewManifestEntry> entries)
    {
        Orientation = LayoutOrientation.Vertical;
        HorizontalExpand = true;
        Margin = new Thickness(0, 6, 0, 2);

        var header = new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            Margin = new Thickness(0, 0, 8, 4),
        };
        header.AddChild(new PanelContainer
        {
            SetWidth = 4,
            VerticalExpand = true,
            Margin = new Thickness(0, 2, 8, 2),
            PanelOverride = new StyleBoxFlat(section.Color),
        });
        header.AddChild(new Label
        {
            Text = Loc.GetString(section.Name),
            StyleClasses = { "LabelHeading" },
            VerticalAlignment = VAlignment.Center,
            HorizontalExpand = true,
        });
        header.AddChild(new Label
        {
            Text = Loc.GetString("crew-manifest-section-count", ("count", entries.Count)),
            StyleClasses = { "LabelSubText" },
            VerticalAlignment = VAlignment.Center,
        });
        AddChild(header);

        foreach (var entry in entries)
            AddChild(CreateEntry(prototypeManager, spriteSystem, section.Color, entry));
    }

    private static Control CreateEntry(
        IPrototypeManager prototypeManager,
        SpriteSystem spriteSystem,
        Color departmentColor,
        CrewManifestEntry entry)
    {
        var card = new PanelContainer
        {
            StyleClasses = { "BackgroundDark" },
            HorizontalExpand = true,
            Margin = new Thickness(0, 0, 8, 4),
        };

        var row = new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            Margin = new Thickness(0, 4, 8, 4),
        };

        row.AddChild(new PanelContainer
        {
            SetWidth = 4,
            VerticalExpand = true,
            Margin = new Thickness(0, 0, 8, 0),
            PanelOverride = new StyleBoxFlat(departmentColor),
        });

        if (prototypeManager.TryIndex<JobIconPrototype>(entry.JobIcon, out var jobIcon))
        {
            row.AddChild(new TextureRect
            {
                TextureScale = new Vector2(2, 2),
                VerticalAlignment = VAlignment.Center,
                Texture = spriteSystem.Frame0(jobIcon.Icon),
                Margin = new Thickness(0, 0, 8, 0),
            });
        }

        var text = new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            VerticalAlignment = VAlignment.Center,
        };
        text.AddChild(new Label
        {
            Text = entry.JobTitle,
            StyleClasses = { "LabelKeyText" },
            VerticalAlignment = VAlignment.Center,
        });
        text.AddChild(new Label
        {
            Text = entry.Name,
            StyleClasses = { "LabelSubText" },
            VerticalAlignment = VAlignment.Center,
            HorizontalAlignment = HAlignment.Right,
            Margin = new Thickness(8, 0, 0, 0),
            ClipText = true,
            HorizontalExpand = true,
        });
        row.AddChild(text);
        card.AddChild(row);
        return card;
    }
}
