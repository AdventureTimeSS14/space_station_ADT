using Content.Server.ADT.InconnuOS;
using Content.Shared.ADT.Arena.Components;
using Content.Shared.ADT.InconnuOS.Components;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Arena;

public sealed class ADTArenaRtaSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private ADTOsSystem _os = default!;

    private const float GlitchLead = 1.5f;

    private readonly List<EntityUid> _shutdown = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTArenaRtaRuleComponent, ADTArenaRoundStartedEvent>(OnRoundStarted);
        SubscribeLocalEvent<ADTArenaRtaRuleComponent, ADTArenaPlayerJoinedEvent>(OnPlayerJoined);
        SubscribeLocalEvent<ADTArenaRtaRuleComponent, ADTArenaPlayerLeftEvent>(OnPlayerLeft);
        SubscribeLocalEvent<ADTArenaRtaRuleComponent, ADTArenaSessionEndingEvent>(OnSessionEnding);
    }

    private void OnRoundStarted(Entity<ADTArenaRtaRuleComponent> ent, ref ADTArenaRoundStartedEvent args)
    {
        var state = EnsureComp<ADTArenaRtaComponent>(ent);
        state.Started = _timing.CurTime;
        state.IntroTime = ent.Comp.IntroTime;
        state.ErrorTime = ent.Comp.ErrorTime;
        state.Players.Clear();
        Dirty(ent, state);

        ent.Comp.GlitchPlayed = false;
        ent.Comp.CrashPlayed = false;
        _audio.PlayPvs(ent.Comp.IntroSound, ent, AudioParams.Default.WithVolume(-4f));
    }

    private void OnPlayerJoined(Entity<ADTArenaRtaRuleComponent> ent, ref ADTArenaPlayerJoinedEvent args)
    {
        if (!TryComp<ADTArenaRtaComponent>(ent, out var state) || state.Players.Contains(args.User))
            return;

        state.Players.Add(args.User);
        Dirty(ent, state);
    }

    private void OnPlayerLeft(Entity<ADTArenaRtaRuleComponent> ent, ref ADTArenaPlayerLeftEvent args)
    {
        if (!TryComp<ADTArenaRtaComponent>(ent, out var state) || !state.Players.Remove(args.User))
            return;

        Dirty(ent, state);
    }

    private void OnSessionEnding(Entity<ADTArenaRtaRuleComponent> ent, ref ADTArenaSessionEndingEvent args)
    {
        RemComp<ADTArenaRtaComponent>(ent);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ADTArenaRtaComponent, ADTArenaRtaRuleComponent>();

        while (query.MoveNext(out var uid, out var state, out var rule))
        {
            var elapsed = now - state.Started;

            if (!rule.GlitchPlayed && elapsed >= state.IntroTime - TimeSpan.FromSeconds(GlitchLead))
            {
                rule.GlitchPlayed = true;
                _audio.PlayPvs(rule.GlitchSound, uid, AudioParams.Default.WithVolume(-6f));
            }

            if (!rule.CrashPlayed && elapsed >= state.IntroTime)
            {
                rule.CrashPlayed = true;
                _audio.PlayPvs(rule.CrashSound, uid);
            }

            if (elapsed >= state.IntroTime + state.ErrorTime)
                _shutdown.Add(uid);
        }

        foreach (var uid in _shutdown)
        {
            if (!TryComp<ADTArenaRtaRuleComponent>(uid, out var rule))
                continue;

            _audio.PlayPvs(rule.ShutdownSound, uid);

            if (TryComp<ADTOperatingSystemComponent>(uid, out var os) && os.Running)
                _os.PowerOff((uid, os));
            else
                RemComp<ADTArenaRtaComponent>(uid);
        }

        _shutdown.Clear();
    }
}
