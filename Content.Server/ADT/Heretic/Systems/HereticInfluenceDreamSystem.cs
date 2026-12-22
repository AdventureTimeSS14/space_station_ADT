using System.Numerics;
using Content.Server.Chat.Managers;
using Content.Server.Heretic.Components;
using Content.Server.Mind;
using Content.Server.Pinpointer;
using Content.Shared.ADT.Areas;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.Bed.Sleep;
using Content.Shared.Chat;
using Content.Shared.Heretic;
using Robust.Server.Player;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.Heretic.Systems;

public sealed class HereticInfluenceDreamSystem : EntitySystem
{
    [Dependency] private readonly SharedHereticSystem _heretic = default!;
    [Dependency] private readonly MindSystem _mind = default!;
    [Dependency] private readonly IPlayerManager _playerMan = default!;
    [Dependency] private readonly IChatManager _chatMan = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly SharedTransformSystem _xform = default!;
    [Dependency] private readonly AreaSystem _area = default!;
    [Dependency] private readonly NavMapSystem _navMap = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SleepingComponent, SleepStateChangedEvent>(OnSleepChanged);
    }

    private void OnSleepChanged(Entity<SleepingComponent> ent, ref SleepStateChangedEvent args)
    {
        if (!args.FellAsleep || !_heretic.TryGetHereticComponent(ent.Owner, out var heretic, out _))
            return;

        if (!_random.Prob(_random.NextFloat(heretic.MinDreamChance, heretic.MaxDreamChance)))
            return;

        if (!_mind.TryGetMind(ent.Owner, out _, out var mind) ||
            !_playerMan.TryGetSessionById(mind.UserId, out var session))
            return;

        var text = GetDreamText(ent.Owner, heretic);
        var markup = Loc.GetString("heretic-influence-dream-hypno", ("text", text));
        _chatMan.ChatMessageToOne(ChatChannel.Server, text, markup, default, false, session.Channel);
    }

    private string GetDreamText(EntityUid sleeper, HereticComponent heretic)
    {
        var here = _xform.GetMapCoordinates(sleeper);
        if (FindNearestInfluence(here.MapId, here.Position, heretic.DreamMaxDistance) is not { } target)
            return Loc.GetString("heretic-influence-dream-silent");

        if (GetLocationName(target) is { } location)
            return Loc.GetString("heretic-influence-dream-at", ("place", location));

        var toShift = _xform.GetMapCoordinates(target).Position - here.Position;
        var distance = toShift.Length();

        var range = distance <= heretic.DreamCloseDistance
            ? "heretic-influence-dream-close"
            : distance <= heretic.DreamNearDistance
                ? "heretic-influence-dream-near"
                : "heretic-influence-dream-far";

        return Loc.GetString("heretic-influence-dream",
            ("dir", Loc.GetString(GetDirectionLoc(toShift))),
            ("range", Loc.GetString(range)));
    }

    private static string GetDirectionLoc(Vector2 v)
    {
        if (MathF.Abs(v.X) < MathF.Abs(v.Y) * 0.5f)
            return v.Y > 0f ? "heretic-track-north" : "heretic-track-south";

        if (MathF.Abs(v.Y) < MathF.Abs(v.X) * 0.5f)
            return v.X > 0f ? "heretic-track-east" : "heretic-track-west";

        if (v.Y > 0f)
            return v.X > 0f ? "heretic-track-northeast" : "heretic-track-northwest";

        return v.X > 0f ? "heretic-track-southeast" : "heretic-track-southwest";
    }

    private string? GetLocationName(EntityUid target)
    {
        if (_area.TryGetArea(Transform(target).Coordinates, out var area) && _proto.TryIndex(area, out var areaDef))
            return Loc.GetString(areaDef.Name);

        if (_navMap.TryGetNearestBeacon(target, out var beacon, out _) && !string.IsNullOrWhiteSpace(beacon.Value.Comp.Text))
            return beacon.Value.Comp.Text;

        return null;
    }

    private EntityUid? FindNearestInfluence(MapId map, Vector2 position, float maxDistance)
    {
        EntityUid? nearest = null;
        var best = maxDistance * maxDistance;

        var query = EntityQueryEnumerator<EldritchInfluenceComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var influence, out var xform))
        {
            if (influence.Spent || xform.MapID != map)
                continue;

            var distance = (_xform.GetWorldPosition(xform) - position).LengthSquared();
            if (distance >= best)
                continue;

            best = distance;
            nearest = uid;
        }

        return nearest;
    }
}
