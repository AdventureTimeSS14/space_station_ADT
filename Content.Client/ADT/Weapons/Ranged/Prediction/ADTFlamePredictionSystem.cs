using Content.Shared._RMC14.Atmos;
using Content.Shared._RMC14.Line;
using Content.Shared._RMC14.Map;
using Robust.Client.GameObjects;
using Robust.Client.Timing;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Weapons.Ranged.Prediction;

public sealed partial class ADTFlamePredictionSystem : EntitySystem
{
    [Dependency] private ADTProjectilePredictionSystem _projectilePrediction = default!;
    [Dependency] private IClientGameTiming _timing = default!;
    [Dependency] private RMCMapSystem _rmcMap = default!;

    private const uint UnmatchedTicks = 5;

    private readonly List<PredictedFlame> _flames = new();

    private sealed record PredictedFlame(EntProtoId Fire, List<LineTile> Tiles);

    public override void Initialize()
    {
        base.Initialize();

        UpdatesOutsidePrediction = true;
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _flames.Clear();
    }

    public void Predict(EntProtoId fire, List<LineTile> tiles)
    {
        if (!_projectilePrediction.Enabled || !_timing.IsFirstTimePredicted)
            return;

        _flames.Add(new PredictedFlame(fire, new List<LineTile>(tiles)));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_timing.IsFirstTimePredicted)
            return;

        for (var i = _flames.Count - 1; i >= 0; i--)
        {
            SpawnNextTile(_flames[i]);

            if (_flames[i].Tiles.Count == 0)
                _flames.RemoveAt(i);
        }

        var query = EntityQueryEnumerator<ADTPredictedFireComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var fire, out var xform))
        {
            if (HasServerFire(xform.Coordinates) || _timing.LastRealTick.Value > fire.Tick.Value + UnmatchedTicks)
                QueueDel(uid);
        }
    }

    private void SpawnNextTile(PredictedFlame flame)
    {
        for (var i = 0; i < flame.Tiles.Count; i++)
        {
            var tile = flame.Tiles[i];
            if (_timing.CurTime < tile.At)
                continue;

            flame.Tiles.RemoveAt(i);
            SpawnFire(flame.Fire, tile.Coordinates);
            return;
        }
    }

    private void SpawnFire(EntProtoId fire, EntityCoordinates coordinates)
    {
        if (!coordinates.IsValid(EntityManager) || HasServerFire(coordinates) || !ProtoMan.TryIndex(fire, out var prototype))
            return;

        var registry = new ComponentRegistry();
        CopyEntry<SpriteComponent>(prototype, registry);
        CopyEntry<PointLightComponent>(prototype, registry);

        var uid = SpawnAtPosition(null, coordinates);
        EntityManager.AddComponents(uid, registry);
        EnsureComp<ADTPredictedFireComponent>(uid).Tick = _timing.CurTick;
    }

    private bool HasServerFire(EntityCoordinates coordinates)
    {
        return _rmcMap.HasAnchoredEntityEnumerator<TileFireComponent>(coordinates);
    }

    private void CopyEntry<T>(EntityPrototype prototype, ComponentRegistry registry) where T : IComponent, new()
    {
        if (prototype.Components.TryGetValue(Factory.GetComponentName<T>(), out var entry))
            registry[Factory.GetComponentName<T>()] = entry;
    }
}
