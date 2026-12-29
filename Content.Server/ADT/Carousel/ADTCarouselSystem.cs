using System.Numerics;
using Content.Shared.ADT.Carousel;
using Content.Shared.Interaction;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Carousel;

public sealed partial class ADTCarouselSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private TransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTCarouselComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ADTCarouselComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ADTCarouselPartComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<ADTCarouselPartComponent, GetVerbsEvent<ActivationVerb>>(OnGetVerbs);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<ADTActiveCarouselComponent, ADTCarouselComponent>();
        while (query.MoveNext(out var uid, out _, out var carousel))
        {
            UpdateRide((uid, carousel), frameTime);
        }
    }

    private void OnMapInit(Entity<ADTCarouselComponent> ent, ref MapInitEvent args)
    {
        var deck = SpawnAttachedTo(ent.Comp.Deck, new EntityCoordinates(ent, Vector2.Zero), rotation: ent.Comp.StartAngle);
        ent.Comp.DeckEntity = deck;

        var center = Spawn(ent.Comp.Center, Transform(ent).Coordinates);
        ent.Comp.CenterEntity = center;
        LinkPart(ent, center);

        var step = MathF.Tau / Math.Max(ent.Comp.Seats.Count, 1);
        for (var i = 0; i < ent.Comp.Seats.Count; i++)
        {
            var angle = new Angle(step * i);
            var position = angle.RotateVec(new Vector2(ent.Comp.SeatRadius, 0f));
            var rotation = new Angle(angle.Theta + Math.PI);

            var seat = SpawnAttachedTo(ent.Comp.Seats[i], new EntityCoordinates(deck, position), rotation: rotation);
            LinkPart(ent, seat);

            if (TryComp<ADTCarouselSeatComponent>(seat, out var seatComp) && seatComp.Pole is { } pole)
                SpawnAttachedTo(pole, new EntityCoordinates(seat, Vector2.Zero));
        }
    }

    private void OnShutdown(Entity<ADTCarouselComponent> ent, ref ComponentShutdown args)
    {
        ent.Comp.MusicStream = _audio.Stop(ent.Comp.MusicStream);

        if (ent.Comp.CenterEntity is { } center && !TerminatingOrDeleted(center))
            QueueDel(center);

        if (ent.Comp.DeckEntity is { } deck && !TerminatingOrDeleted(deck))
            QueueDel(deck);
    }

    private void OnActivate(Entity<ADTCarouselPartComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        args.Handled = TryToggle(ent.Comp.Carousel);
    }

    private void OnGetVerbs(Entity<ADTCarouselPartComponent> ent, ref GetVerbsEvent<ActivationVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !args.CanComplexInteract)
            return;

        if (!TryComp<ADTCarouselComponent>(ent.Comp.Carousel, out var carousel) || carousel.Phase == ADTCarouselPhase.Braking)
            return;

        var target = ent.Comp.Carousel;
        var text = carousel.Phase == ADTCarouselPhase.Idle
            ? "adt-carousel-verb-start"
            : "adt-carousel-verb-stop";

        args.Verbs.Add(new ActivationVerb
        {
            Text = Loc.GetString(text),
            Act = () => TryToggle(target),
        });
    }

    public bool TryToggle(EntityUid? uid)
    {
        if (!TryComp<ADTCarouselComponent>(uid, out var carousel))
            return false;

        if (_timing.CurTime < carousel.NextToggle)
            return false;

        var ent = new Entity<ADTCarouselComponent>(uid.Value, carousel);
        switch (carousel.Phase)
        {
            case ADTCarouselPhase.Idle:
                StartRide(ent);
                break;
            case ADTCarouselPhase.Riding:
                StopRide(ent);
                break;
            default:
                return false;
        }

        carousel.NextToggle = _timing.CurTime + carousel.ToggleDelay;

        if (carousel.CenterEntity is { } center)
            _audio.PlayPvs(carousel.LeverSound, center);

        return true;
    }

    private void StartRide(Entity<ADTCarouselComponent> ent)
    {
        ent.Comp.Phase = ADTCarouselPhase.Riding;
        ent.Comp.RideEnd = _timing.CurTime + ent.Comp.RideTime;
        EnsureComp<ADTActiveCarouselComponent>(ent);
        _appearance.SetData(ent, ADTCarouselVisuals.Riding, true);

        if (ent.Comp.CenterEntity is not { } center)
            return;

        _audio.PlayPvs(ent.Comp.StartSound, center);
        ent.Comp.MusicStream = _audio.Stop(ent.Comp.MusicStream);

        if (ent.Comp.Music is { } music)
            ent.Comp.MusicStream = _audio.PlayPvs(music, center, music.Params.WithLoop(true))?.Entity;
    }

    private void StopRide(Entity<ADTCarouselComponent> ent)
    {
        ent.Comp.Phase = ADTCarouselPhase.Braking;

        if (ent.Comp.CenterEntity is { } center)
            _audio.PlayPvs(ent.Comp.StopSound, center);
    }

    private void FinishRide(Entity<ADTCarouselComponent> ent)
    {
        ent.Comp.Phase = ADTCarouselPhase.Idle;
        ent.Comp.Speed = Angle.Zero;
        ent.Comp.MusicStream = _audio.Stop(ent.Comp.MusicStream);
        _appearance.SetData(ent, ADTCarouselVisuals.Riding, false);
        RemCompDeferred<ADTActiveCarouselComponent>(ent);
    }

    private void UpdateRide(Entity<ADTCarouselComponent> ent, float frameTime)
    {
        if (ent.Comp.DeckEntity is not { } deck || TerminatingOrDeleted(deck))
        {
            FinishRide(ent);
            return;
        }

        var change = ent.Comp.Acceleration.Theta * frameTime;
        if (ent.Comp.Phase == ADTCarouselPhase.Riding)
        {
            ent.Comp.Speed = new Angle(Math.Min(ent.Comp.Speed.Theta + change, ent.Comp.MaxSpeed.Theta));

            if (ent.Comp.RideEnd is { } rideEnd && _timing.CurTime >= rideEnd)
                StopRide(ent);
        }
        else
        {
            ent.Comp.Speed = new Angle(Math.Max(ent.Comp.Speed.Theta - change, 0));

            if (ent.Comp.Speed.Theta <= 0)
            {
                FinishRide(ent);
                return;
            }
        }

        var rotation = Transform(deck).LocalRotation.Theta + ent.Comp.Speed.Theta * frameTime;
        _transform.SetLocalRotation(deck, new Angle(rotation));
    }

    private void LinkPart(Entity<ADTCarouselComponent> ent, EntityUid part)
    {
        EnsureComp<ADTCarouselPartComponent>(part).Carousel = ent;
    }
}
