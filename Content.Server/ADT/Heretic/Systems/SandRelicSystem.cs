using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Heretic.Systems;

public sealed class SandRelicSystem : EntitySystem
{
    [Dependency] private readonly SandSystem _sand = default!;
    [Dependency] private readonly SharedSandSystem _sandShared = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly ExamineSystemShared _examine = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly StatusEffectsSystem _status = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SandRelicComponent, UseInHandEvent>(OnUse);
        SubscribeLocalEvent<SandRelicComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<SandAnchorComponent, InteractUsingEvent>(OnAnchorInteractUsing);
        SubscribeLocalEvent<SandRewindDoAfterEvent>(OnRewindDoAfter);
    }

    private void OnUse(Entity<SandRelicComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !_sandShared.IsSandHeretic(args.User, out _, out _))
            return;

        args.Handled = true;

        if (ent.Comp.TempAnchor is { } temp)
        {
            if (Exists(temp) &&
                TryComp(temp, out SandAnchorComponent? tempAnchor) &&
                tempAnchor.Expiry > _timing.CurTime)
            {
                if (_sand.ReturnToAnchor(args.User, (temp, tempAnchor), ent.Comp.ReturnRange))
                {
                    ent.Comp.TempAnchor = null;
                    _audio.PlayPvs(ent.Comp.PointSound, args.User);
                }

                return;
            }

            ent.Comp.TempAnchor = null;
        }

        if (_timing.CurTime >= ent.Comp.NextRewind &&
            _sand.NearestAnchor(args.User, ent.Comp.RewindRange) is { } anchor &&
            TryRewind(ent, args.User, anchor))
            return;

        if (_timing.CurTime < ent.Comp.NextReturn)
            return;

        ent.Comp.TempAnchor = _sand.SpawnAnchor(args.User, Transform(args.User).Coordinates, true);
        ent.Comp.NextReturn = _timing.CurTime + ent.Comp.ReturnCooldown;
        _audio.PlayPvs(ent.Comp.PointSound, args.User);
    }

    private void OnAfterInteract(Entity<SandRelicComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!TryComp(target, out SandHourglassComponent? hourglass) || hourglass.Owner != args.User)
            return;

        if (!_examine.InRangeUnOccluded(args.User, target, ent.Comp.DelayRange))
            return;

        if (_sand.DelayHourglass((target, hourglass), args.User))
            args.Handled = true;
    }

    private void OnAnchorInteractUsing(Entity<SandAnchorComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled ||
            ent.Comp.Temporary ||
            ent.Comp.Owner != args.User ||
            !TryComp(args.Used, out SandRelicComponent? relic) ||
            !_sandShared.IsSandHeretic(args.User, out _, out _))
            return;

        if (!Transform(ent.Owner).Coordinates.TryDistance(EntityManager, Transform(args.User).Coordinates, out var distance) ||
            distance > relic.RewindRange)
            return;

        if (TryRewind((args.Used, relic), args.User, ent))
            args.Handled = true;
    }

    private bool TryRewind(Entity<SandRelicComponent> ent, EntityUid user, Entity<SandAnchorComponent> anchor)
    {
        if (_timing.CurTime < ent.Comp.NextRewind)
            return false;

        if (!_doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, ent.Comp.RewindTime, new SandRewindDoAfterEvent(anchor.Owner), user)
        {
            Broadcast = true,
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        }))
            return false;

        ent.Comp.NextRewind = _timing.CurTime + ent.Comp.RewindCooldown;
        _audio.PlayPvs(ent.Comp.RewindSound, user);
        _status.TryAddStatusEffectDuration(user, SharedSandSystem.RewindStatus, ent.Comp.RewindTime);
        return true;
    }

    private void OnRewindDoAfter(SandRewindDoAfterEvent args)
    {
        _status.TryRemoveStatusEffect(args.User, SharedSandSystem.RewindStatus);

        if (args.Cancelled || !Exists(args.Anchor) || !_sandShared.CanUse(args.User))
            return;

        if (!TryComp(args.Anchor, out SandAnchorComponent? anchor))
            return;

        _sand.RewindToAnchor(args.User, (args.Anchor, anchor));
    }
}