using Content.Client.Hands.Systems;
using Content.Shared.ADT.Cult;
using Content.Shared.Interaction;
using Robust.Client.Placement;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Cult;

public sealed partial class ADTCultPlacementSystem : EntitySystem
{
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private IPlacementManager _placement = default!;
    [Dependency] private IPlayerManager _player = default!;

    private PlacementInformation? _current;
    private ProtoId<ADTCultProductPrototype>? _product;

    public override void Initialize()
    {
        base.Initialize();

        CommandBinds.Builder
            .BindBefore(EngineKeyFunctions.Use, new PointerInputCmdHandler(OnUse), typeof(SharedInteractionSystem))
            .Register<ADTCultPlacementSystem>();
    }

    public bool TryGetPlacement(EntityUid player, out Entity<ADTCultPlacementComponent> placement)
    {
        placement = default;
        if (TryComp<ADTCultPlacementComponent>(player, out var own))
        {
            placement = (player, own);
            return true;
        }

        if (_hands.GetActiveItem(player) is not { } tome || !TryComp<ADTCultPlacementComponent>(tome, out var held))
            return false;

        placement = (tome, held);
        return true;
    }

    private bool OnUse(ICommonSession? session, EntityCoordinates coordinates, EntityUid uid)
    {
        if (!HasComp<ADTCultPlacementComponent>(_player.LocalEntity))
            return false;

        RaiseNetworkEvent(new ADTCultPlaceBuildingEvent(GetNetCoordinates(coordinates)));
        return true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var placing = _current != null && _placement.CurrentPermission == _current;
        if (_placement.Eraser || _placement.IsActive && !placing)
            return;

        if (_player.LocalEntity is not { } player
            || !TryGetPlacement(player, out var source)
            || !ProtoMan.TryIndex(source.Comp.Product, out var product))
        {
            if (placing)
                _placement.Clear();

            _current = null;
            return;
        }

        if (placing && _current?.MobUid == source.Owner && _product == source.Comp.Product)
            return;

        _product = source.Comp.Product;
        _current = new PlacementInformation
        {
            MobUid = source,
            PlacementOption = nameof(AlignADTCultBuilding),
            EntityType = product.Entity,
            Range = (int) Math.Ceiling(SharedInteractionSystem.InteractionRange),
            IsTile = product.Tile != null,
            UseEditorContext = false,
        };

        _placement.BeginPlacing(_current);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        CommandBinds.Unregister<ADTCultPlacementSystem>();

        if (_current != null && _placement.CurrentPermission == _current)
            _placement.Clear();
    }
}
