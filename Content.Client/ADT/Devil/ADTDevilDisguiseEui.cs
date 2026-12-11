using System.Numerics;
using Content.Client.Eui;
using Content.Shared.ADT.Devil;
using Content.Shared.Eui;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client.ADT.Devil;

public sealed class ADTDevilDisguiseEui : BaseEui
{
    private readonly DefaultWindow _window = new()
    {
        Title = Loc.GetString("adt-devil-disguise-title"),
        MinSize = new Vector2(280, 310),
    };

    private const float FrameAndScrollbarWidth = 64;

    public override void Opened()
    {
        _window.OnClose += OnClosed;
        DevilWindowLayout.Open(_window, new Vector2(280, 410));
    }

    public override void Closed()
    {
        _window.OnClose -= OnClosed;
        _window.Close();
    }

    private void OnClosed() => SendMessage(new CloseEuiMessage());

    public override void HandleState(EuiStateBase state)
    {
        if (state is not DevilDisguiseState disguise)
            return;

        _window.Contents.DisposeAllChildren();
        var entities = IoCManager.Resolve<IEntityManager>();
        var sprites = entities.System<SpriteSystem>();
        var scroll = new ScrollContainer { VerticalExpand = true, HorizontalExpand = true };
        var list = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
        var nameButtons = new List<Button>(disguise.Targets.Length);
        foreach (var target in disguise.Targets)
        {
            var row = new BoxContainer { SeparationOverride = 6 };
            var size = new Vector2(36, 36);
            if (entities.TryGetEntity(target.Entity, out var entity) && entities.HasComponent<SpriteComponent>(entity))
            {
                var view = new SpriteView { SetSize = size, Stretch = SpriteView.StretchMode.Fit,
                    MouseFilter = Control.MouseFilterMode.Ignore };
                view.SetEntity(entity.Value);
                row.AddChild(view);
            }
            else
            {
                row.AddChild(new TextureRect { SetSize = size,
                    Texture = target.PreviewPrototype is { } prototype ? sprites.GetPrototypeIcon(prototype).Default : null,
                    Stretch = TextureRect.StretchMode.KeepAspectCentered });
            }

            var button = new Button { Text = target.Name, ToolTip = target.Name, HorizontalExpand = true };
            button.OnPressed += _ => SendMessage(new DevilDisguiseChoose(target.Entity));
            row.AddChild(button);
            nameButtons.Add(button);
            list.AddChild(row);
        }

        scroll.HScrollEnabled = false;
        scroll.AddChild(list);
        _window.Contents.AddChild(DevilWindowLayout.Scroll(scroll));
        list.Measure(new Vector2(float.PositiveInfinity));
        var width = Math.Max(280, list.DesiredSize.X + FrameAndScrollbarWidth);
        foreach (var button in nameButtons)
            button.ClipText = true;
        var available = IoCManager.Resolve<IUserInterfaceManager>().WindowRoot.Size.X - 32;
        var windowSize = new Vector2(available > 0 ? Math.Min(width, available) : width, _window.Height);
        _window.SetSize = windowSize;
        _window.OpenCentered();
    }
}
