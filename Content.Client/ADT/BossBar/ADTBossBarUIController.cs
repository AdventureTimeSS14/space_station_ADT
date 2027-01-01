using Content.Client.Gameplay;
using Content.Client.UserInterface.Screens;
using Content.Client.UserInterface.Systems.Gameplay;
using Content.Shared.ADT.BossBar;
using Robust.Client.UserInterface.Controllers;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.BossBar;

public sealed class ADTBossBarUIController : UIController, IOnStateExited<GameplayState>
{
    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    private const float TopMargin = 10f;

    private readonly Dictionary<NetEntity, ADTBossBarControl> _bars = new();

    private BoxContainer? _holder;

    public override void Initialize()
    {
        base.Initialize();

        var gameplay = UIManager.GetUIController<GameplayStateLoadController>();
        gameplay.OnScreenLoad += Attach;
        gameplay.OnScreenUnload += Detach;

        SubscribeNetworkEvent<ADTBossBarUpdateEvent>(OnUpdate);
        SubscribeNetworkEvent<ADTBossBarHideEvent>(OnHide);
    }

    public void OnStateExited(GameplayState state)
    {
        _bars.Clear();
        _holder?.RemoveAllChildren();
    }

    private void Attach()
    {
        if (UIManager.ActiveScreen is not InGameScreen screen)
            return;
        var viewport = screen.ViewportRoot;

        _holder ??= new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
        };

        _holder.Orphan();
        viewport.AddChild(_holder);

        LayoutContainer.SetAnchorPreset(_holder, LayoutContainer.LayoutPreset.CenterTop);
        LayoutContainer.SetGrowHorizontal(_holder, LayoutContainer.GrowDirection.Both);
        LayoutContainer.SetMarginTop(_holder, TopMargin);
    }

    private void Detach()
    {
        _holder?.Orphan();
    }

    private void OnUpdate(ADTBossBarUpdateEvent msg, EntitySessionEventArgs args)
    {
        if (!_bars.TryGetValue(msg.Boss, out var bar))
        {
            if (_holder == null
                || !_prototype.TryIndex<EntityPrototype>(msg.Prototype, out var prototype)
                || !prototype.TryGetComponent<ADTBossBarComponent>(out var component, _factory))
            {
                return;
            }

            bar = new ADTBossBarControl(component, msg.Health);
            _bars.Add(msg.Boss, bar);
            _holder.AddChild(bar);
        }

        bar.SetState(msg.Health, msg.Marks);
    }

    private void OnHide(ADTBossBarHideEvent msg, EntitySessionEventArgs args)
    {
        if (_bars.Remove(msg.Boss, out var bar))
            bar.Orphan();
    }
}
