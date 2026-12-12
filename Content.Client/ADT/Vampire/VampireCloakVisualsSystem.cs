using System.Numerics;
using Content.Client.Graphics;
using Content.Client.Interactable.Components;
using Content.Shared.ADT.Vampire.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Client.ADT.Vampire;

public sealed class VampireCloakVisualsSystem : EntitySystem
{
    private const string ShaderId = "vampire-cloak";
    private static readonly ProtoId<ShaderPrototype> Shader = "ADTVampireCloakShader";
    private static readonly TimeSpan ActivateTime = TimeSpan.FromSeconds(0.9);
    private static readonly TimeSpan DeactivateTime = TimeSpan.FromSeconds(0.7);
    private static readonly TimeSpan HistoryStep = TimeSpan.FromSeconds(0.1);
    private static readonly TimeSpan HistoryLength = TimeSpan.FromSeconds(0.8);
    private const int HistorySamples = 8;
    private const float DeactivateFrom = 0.77f;
    private const float ConcealRate = 3f;
    private const float VelocityRate = 10f;

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private readonly Vector2[] _history = new Vector2[HistorySamples];

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VampireCloakComponent, ComponentStartup>(OnCloakStartup);
        SubscribeLocalEvent<VampireCloakComponent, ComponentShutdown>(OnCloakShutdown);
        SubscribeLocalEvent<VampireCloakVisualsComponent, ComponentShutdown>(OnVisualsShutdown);
        SubscribeLocalEvent<VampireCloakVisualsComponent, BeforePostShaderRenderEvent>(OnShaderRender);
    }

    private void OnCloakStartup(Entity<VampireCloakComponent> ent, ref ComponentStartup args)
    {
        var visuals = EnsureComp<VampireCloakVisualsComponent>(ent);
        visuals.Disengaging = false;
        visuals.TransitionStart = _timing.RealTime;

        if (visuals.Shader != null || !TryComp<SpriteComponent>(ent, out var sprite))
            return;

        visuals.Shader = _proto.Index(Shader).InstanceUnique();
        visuals.Seed = _random.NextFloat();
        visuals.Conceal = ent.Comp.InDarkness ? 1f : 0f;
        visuals.LastRender = _timing.RealTime;
        visuals.History.Clear();

        _sprite.SetPostShader((ent.Owner, sprite), new SpriteComponent.PostShaderArgs(ShaderId, visuals.Shader)
        {
            GetScreenTexture = true,
            RaiseShaderEvent = true,
            Before = ContentPostShaderIds.BeforeOutlines,
        });

        visuals.HadOutline = RemCompDeferred<InteractionOutlineComponent>(ent);
    }

    private void OnCloakShutdown(Entity<VampireCloakComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent) || !TryComp<VampireCloakVisualsComponent>(ent, out var visuals))
            return;

        visuals.Disengaging = true;
        visuals.TransitionStart = _timing.RealTime;
    }

    private void OnVisualsShutdown(Entity<VampireCloakVisualsComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        if (TryComp<SpriteComponent>(ent, out var sprite))
            _sprite.RemovePostShader((ent.Owner, sprite), ShaderId);

        if (ent.Comp.HadOutline)
            EnsureComp<InteractionOutlineComponent>(ent);
    }

    private void OnShaderRender(Entity<VampireCloakVisualsComponent> ent, ref BeforePostShaderRenderEvent args)
    {
        if (args.Id != ShaderId)
            return;

        var visuals = ent.Comp;
        var now = _timing.RealTime;
        var engage = GetEngage(visuals, now);
        if (visuals.Disengaging && engage <= 0f)
            RemCompDeferred<VampireCloakVisualsComponent>(ent);

        var world = _transform.GetWorldPosition(ent.Owner);
        RecordHistory(visuals, now, world);

        var viewport = args.Viewport;
        var height = viewport.Size.Y;
        var screenNow = viewport.WorldToLocal(world);
        var origin = new Vector2(screenNow.X, height - screenNow.Y);
        var texel = (viewport.WorldToLocal(world + new Vector2(1f / EyeManager.PixelsPerMeter, 0f)) - screenNow).Length();

        for (var i = 0; i < HistorySamples; i++)
        {
            var past = viewport.WorldToLocal(SampleHistory(visuals, now - HistoryStep * i, world));
            _history[i] = new Vector2(past.X - screenNow.X, screenNow.Y - past.Y);
        }

        var dt = (float) Math.Clamp((now - visuals.LastRender).TotalSeconds, 0, 0.25);
        visuals.LastRender = now;

        var rawVelocity = -_history[1] / (float) HistoryStep.TotalSeconds;
        visuals.Velocity = Vector2.Lerp(visuals.Velocity, rawVelocity, 1f - MathF.Exp(-dt * VelocityRate));

        if (TryComp<VampireCloakComponent>(ent, out var cloak))
        {
            var target = cloak.InDarkness ? 1f : 0f;
            visuals.Conceal += (target - visuals.Conceal) * (1f - MathF.Exp(-dt * ConcealRate));
        }

        args.Shader.SetParameter("origin", origin);
        args.Shader.SetParameter("history", _history);
        args.Shader.SetParameter("velocity", visuals.Velocity);
        args.Shader.SetParameter("conceal", visuals.Conceal);
        args.Shader.SetParameter("engage", engage);
        args.Shader.SetParameter("ally", IsAlly(ent) ? 1f : 0f);
        args.Shader.SetParameter("seed", visuals.Seed);
        args.Shader.SetParameter("texel", texel);
    }

    private static float GetEngage(VampireCloakVisualsComponent visuals, TimeSpan now)
    {
        var elapsed = (now - visuals.TransitionStart).TotalSeconds;
        if (!visuals.Disengaging)
            return (float) Math.Clamp(elapsed / ActivateTime.TotalSeconds, 0, 1);

        return DeactivateFrom * (1f - (float) Math.Clamp(elapsed / DeactivateTime.TotalSeconds, 0, 1));
    }

    private static void RecordHistory(VampireCloakVisualsComponent visuals, TimeSpan now, Vector2 position)
    {
        var history = visuals.History;
        if (history.Count > 0 && history[history.Count - 1].Time == now)
            return;

        history.Add((now, position));
        while (history.Count > 2 && history[1].Time < now - HistoryLength)
        {
            history.RemoveAt(0);
        }
    }

    private static Vector2 SampleHistory(VampireCloakVisualsComponent visuals, TimeSpan time, Vector2 fallback)
    {
        var history = visuals.History;
        if (history.Count == 0)
            return fallback;

        if (time <= history[0].Time)
            return history[0].Position;

        for (var i = history.Count - 1; i >= 0; i--)
        {
            if (history[i].Time > time)
                continue;

            if (i == history.Count - 1)
                return history[i].Position;

            var (startTime, start) = history[i];
            var (endTime, end) = history[i + 1];
            var span = (endTime - startTime).TotalSeconds;
            var t = span <= 0 ? 1f : (float) ((time - startTime).TotalSeconds / span);
            return Vector2.Lerp(start, end, t);
        }

        return history[0].Position;
    }

    private bool IsAlly(EntityUid uid)
    {
        if (_player.LocalEntity is not { } local)
            return false;

        if (local == uid || HasComp<VampireComponent>(local))
            return true;

        return TryComp<ThrallComponent>(local, out var thrall) && thrall.VampireOwner == uid;
    }
}
