using Content.Server.ADT.Salvage.Systems;
using Content.Shared.ADT.Wendigo.Loot;
using Content.Shared.Examine;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Wendigo.Loot;

public sealed partial class ADTWendigoHornSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private MegafaunaSystem _megafauna = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    private readonly HashSet<Entity<MobStateComponent>> _targets = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTWendigoHornComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<ADTWendigoHornComponent, ExaminedEvent>(OnExamined);
    }

    private void OnUseInHand(Entity<ADTWendigoHornComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        var now = _timing.CurTime;
        if (now < ent.Comp.NextUseAt)
        {
            var remaining = (int) MathF.Ceiling((float) (ent.Comp.NextUseAt - now).TotalSeconds);
            _popup.PopupEntity(Loc.GetString("adt-wendigo-horn-cooldown", ("seconds", remaining)), args.User, args.User);
            args.Handled = true;
            return;
        }

        args.Handled = true;
        ent.Comp.NextUseAt = now + ent.Comp.Cooldown;

        var coords = _transform.GetMapCoordinates(args.User);
        _audio.PlayPvs(ent.Comp.UseSound, args.User, AudioParams.Default.WithPitchScale(ent.Comp.SoundPitch));
        _megafauna.ShakeScreens(coords, ent.Comp.ShakeRange, ent.Comp.ShakeDuration, ent.Comp.ShakeStrength);

        _status.TryUpdateStatusEffectDuration(args.User, ent.Comp.FrenzyEffect, ent.Comp.FrenzyDuration);

        _targets.Clear();
        _lookup.GetEntitiesInRange(coords, ent.Comp.Range, _targets);

        foreach (var mob in _targets)
        {
            if (mob.Owner == args.User || _mobState.IsDead(mob.Owner))
                continue;

            if (_faction.IsEntityFriendly(args.User, mob.Owner))
                continue;

            _status.TryUpdateStatusEffectDuration(mob.Owner, ent.Comp.FrostbiteEffect, ent.Comp.FrostbiteDuration);
        }
    }

    private void OnExamined(Entity<ADTWendigoHornComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString("adt-wendigo-horn-active-examine",
            ("range", ent.Comp.Range.ToString("0.#")),
            ("frenzy", ent.Comp.FrenzyDuration.TotalSeconds.ToString("0.#")),
            ("frost", ent.Comp.FrostbiteDuration.TotalSeconds.ToString("0.#")),
            ("cooldown", ent.Comp.Cooldown.TotalSeconds.ToString("0"))));
    }
}
