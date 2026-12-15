using Content.Shared.ADT.Heretic.Components;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;

namespace Content.Server.ADT.Heretic.Systems;

public sealed partial class SandSystem
{
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;

    private void InitializeRelic()
    {
        SubscribeLocalEvent<SandRelicComponent, UseInHandEvent>(OnRelicUse);
        SubscribeLocalEvent<SandRelicComponent, AfterInteractEvent>(OnRelicAfterInteract);
        SubscribeLocalEvent<SandRelicComponent, SandRewindDoAfterEvent>(OnRewindDoAfter);
        SubscribeLocalEvent<SandAnchorComponent, InteractUsingEvent>(OnAnchorInteractUsing);
    }

    private void OnRelicUse(Entity<SandRelicComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !IsSandHeretic(args.User, out _, out var sand))
            return;

        args.Handled = true;

        if (ent.Comp.TempAnchor is { } temp)
        {
            ent.Comp.TempAnchor = null;

            if (!TerminatingOrDeleted(temp) && InRange(args.User, temp, ent.Comp.ReturnRange))
            {
                if (TeleportToAnchor(args.User, temp))
                {
                    QueueDel(temp);
                    _audio.PlayPvs(ent.Comp.PointSound, args.User);
                }

                return;
            }
        }

        var now = Timing.CurTime;
        if (now >= ent.Comp.NextRewind &&
            NearestAnchor(args.User, ent.Comp.RewindRange) is { } anchor &&
            TryRewind(ent, args.User, anchor))
            return;

        if (now < ent.Comp.NextReturn)
            return;

        ent.Comp.TempAnchor = SpawnAnchor(args.User, sand, Transform(args.User).Coordinates, true);
        ent.Comp.NextReturn = now + ent.Comp.ReturnCooldown;
        _audio.PlayPvs(ent.Comp.PointSound, args.User);
    }

    private void OnRelicAfterInteract(Entity<SandRelicComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!TryComp(target, out SandHourglassComponent? hourglass) ||
            hourglass.Heretic != args.User ||
            !LineClear(args.User, target, ent.Comp.DelayRange))
            return;

        if (DelayHourglass((target, hourglass), args.User))
            args.Handled = true;
    }

    private void OnAnchorInteractUsing(Entity<SandAnchorComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled ||
            ent.Comp.Temporary ||
            ent.Comp.Heretic != args.User ||
            !TryComp(args.Used, out SandRelicComponent? relic) ||
            !IsSandHeretic(args.User, out _, out _) ||
            !InRange(args.User, ent, relic.RewindRange))
            return;

        if (TryRewind((args.Used, relic), args.User, ent))
            args.Handled = true;
    }

    private bool TryRewind(Entity<SandRelicComponent> relic, EntityUid user, EntityUid anchor)
    {
        if (Timing.CurTime < relic.Comp.NextRewind)
            return false;

        var doAfter = new DoAfterArgs(EntityManager, user, relic.Comp.RewindTime, new SandRewindDoAfterEvent(GetNetEntity(anchor)), relic, used: relic)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return false;

        relic.Comp.NextRewind = Timing.CurTime + relic.Comp.RewindCooldown;
        _audio.PlayPvs(relic.Comp.RewindSound, user);
        StatusNew.TryAddStatusEffectDuration(user, relic.Comp.RewindStatus, relic.Comp.RewindTime);
        return true;
    }

    private void OnRewindDoAfter(Entity<SandRelicComponent> ent, ref SandRewindDoAfterEvent args)
    {
        StatusNew.TryRemoveStatusEffect(args.User, ent.Comp.RewindStatus);

        if (args.Cancelled || args.Handled || !CanUse(args.User))
            return;

        if (!TryGetEntity(args.Anchor, out var anchor) || !HasComp<SandAnchorComponent>(anchor))
            return;

        args.Handled = TeleportToAnchor(args.User, anchor.Value);
    }

    private bool InRange(EntityUid user, EntityUid target, float range)
    {
        var userCoords = Xform.GetMapCoordinates(user);
        var targetCoords = Xform.GetMapCoordinates(target);
        return userCoords.MapId == targetCoords.MapId &&
               (userCoords.Position - targetCoords.Position).Length() <= range;
    }
}
