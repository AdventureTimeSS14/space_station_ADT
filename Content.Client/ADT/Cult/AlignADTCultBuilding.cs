using Content.Shared.ADT.Cult;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Robust.Client.Placement;
using Robust.Client.Player;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Cult;

public sealed partial class AlignADTCultBuilding : PlacementMode
{
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private readonly ADTCultSystem _cult;
    private readonly ADTCultPlacementSystem _placement;
    private readonly SharedTransformSystem _transform;
    private readonly TurfSystem _turf;

    private const float PlaceColorAlpha = 0.8f;

    private EntityCoordinates _cursor;

    public AlignADTCultBuilding(PlacementManager manager) : base(manager)
    {
        IoCManager.InjectDependencies(this);
        _cult = _entMan.System<ADTCultSystem>();
        _placement = _entMan.System<ADTCultPlacementSystem>();
        _transform = _entMan.System<SharedTransformSystem>();
        _turf = _entMan.System<TurfSystem>();
        ValidPlaceColor = Color.LightGreen.WithAlpha(PlaceColorAlpha);
        InvalidPlaceColor = Color.Red.WithAlpha(PlaceColorAlpha);
    }

    public override void AlignPlacementMode(ScreenCoordinates mouseScreen)
    {
        _cursor = ScreenToCursorGrid(mouseScreen);
        MouseCoords = _cursor;

        if (_turf.GetTileRef(_cursor) is not { } tile)
            return;

        CurrentTile = tile;
        MouseCoords = _turf.GetTileCenter(tile);
    }

    public override bool IsValidPosition(EntityCoordinates position)
    {
        if (_player.LocalEntity is not { } player
            || !_transform.InRange(_entMan.GetComponent<TransformComponent>(player).Coordinates, _cursor, SharedInteractionSystem.InteractionRange))
        {
            InvalidPlaceColor = InvalidPlaceColor.WithAlpha(0f);
            return false;
        }

        InvalidPlaceColor = InvalidPlaceColor.WithAlpha(PlaceColorAlpha);

        return _placement.TryGetPlacement(player, out var placement)
            && _proto.TryIndex(placement.Comp.Product, out var product)
            && _cult.CanPlaceBuilding(product, position, out _);
    }
}
