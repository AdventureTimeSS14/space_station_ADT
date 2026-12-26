using System.Numerics;
using Content.Shared.ADT.MimicForm;
using Content.Shared.Movement.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Timing;

namespace Content.Client.ADT.MimicForm;

public sealed partial class ADTMimicFormSystem : EntitySystem
{
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private const int FrameSize = 64;

    private static readonly LayerInfo[] Layers =
    {
        new(ADTMimicFormLayers.BodyUnder, ADTMimicFormPhase.Body, false),
        new(ADTMimicFormLayers.BodyPose, ADTMimicFormPhase.Body, true),
        new(ADTMimicFormLayers.BodyOver, ADTMimicFormPhase.Body, false),
        new(ADTMimicFormLayers.TransformUnder, ADTMimicFormPhase.Transform, false),
        new(ADTMimicFormLayers.TransformPose, ADTMimicFormPhase.Transform, true),
        new(ADTMimicFormLayers.TransformOver, ADTMimicFormPhase.Transform, false),
        new(ADTMimicFormLayers.RevertUnder, ADTMimicFormPhase.Revert, false),
        new(ADTMimicFormLayers.RevertPose, ADTMimicFormPhase.Revert, true),
        new(ADTMimicFormLayers.RevertOver, ADTMimicFormPhase.Revert, false),
        new(ADTMimicFormLayers.WalkUnder, ADTMimicFormPhase.Walk, false),
        new(ADTMimicFormLayers.WalkPose, ADTMimicFormPhase.Walk, true),
        new(ADTMimicFormLayers.WalkOver, ADTMimicFormPhase.Walk, false),
    };

    private static readonly Direction[] SnapshotDirections =
    {
        Direction.South,
        Direction.North,
        Direction.East,
        Direction.West,
    };

    private SnapshotControl _snapshotControl = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTMimicFormComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ADTMimicFormComponent, AfterAutoHandleStateEvent>(OnAfterState);
        SubscribeLocalEvent<ADTMimicFormComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ADTMimicFormVisualsComponent, ComponentShutdown>(OnVisualsShutdown);

        _snapshotControl = new SnapshotControl(this);
        _ui.RootControl.AddChild(_snapshotControl);
        _snapshotControl.SetPositionFirst();
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _ui.RootControl.RemoveChild(_snapshotControl);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<ADTMimicFormVisualsComponent, ADTMimicFormComponent, SpriteMovementComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var visuals, out var form, out var movement, out var sprite))
        {
            if (visuals.TransformEnd is { } end && curTime >= end)
            {
                visuals.TransformEnd = null;
                ShowPhase((uid, visuals, sprite), ADTMimicFormPhase.Body);
            }

            UpdateWalk((uid, visuals, sprite), form, movement.IsMoving);
        }
    }

    private void OnStartup(Entity<ADTMimicFormComponent> ent, ref ComponentStartup args)
    {
        Refresh(ent);
    }

    private void OnAfterState(Entity<ADTMimicFormComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (ent.Comp.Running)
            Refresh(ent);
    }

    private void OnShutdown(Entity<ADTMimicFormComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent))
            RemComp<ADTMimicFormVisualsComponent>(ent);
    }

    private void OnVisualsShutdown(Entity<ADTMimicFormVisualsComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent) && TryComp<SpriteComponent>(ent, out var sprite))
        {
            foreach (var layer in Layers)
            {
                if (!layer.Pose)
                    continue;

                _sprite.LayerSetVisible((ent.Owner, sprite), layer.Key, false);
                sprite.LayerSetShader(layer.Key, null, null);
            }

            _sprite.LayerSetVisible((ent.Owner, sprite), ADTMimicFormLayers.Source, false);
            _sprite.LayerSetTexture((ent.Owner, sprite), ADTMimicFormLayers.Source, null);
        }

        ent.Comp.Snapshot?.Dispose();
        ent.Comp.Snapshot = null;
        ent.Comp.Shader?.Dispose();
        ent.Comp.Shader = null;
    }

    private void Refresh(Entity<ADTMimicFormComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var visuals = EnsureComp<ADTMimicFormVisualsComponent>(ent);
        visuals.SnapshotEnd = _timing.RealTime + visuals.SnapshotDuration;

        if (visuals.PlayedPhaseStart == ent.Comp.PhaseStart)
            return;

        visuals.PlayedPhaseStart = ent.Comp.PhaseStart;
        visuals.TransformEnd = null;

        var phase = ent.Comp.Phase;
        if (phase == ADTMimicFormPhase.Transform)
        {
            if (_timing.CurTime > ent.Comp.PhaseStart + ent.Comp.MaxStartDelay)
                phase = ADTMimicFormPhase.Body;
            else
                visuals.TransformEnd = _timing.CurTime + ent.Comp.TransformDuration;
        }

        ShowPhase((ent.Owner, visuals, sprite), phase);
    }

    private void UpdateWalk(
        Entity<ADTMimicFormVisualsComponent, SpriteComponent> ent,
        ADTMimicFormComponent form,
        bool moving)
    {
        var visuals = ent.Comp1;
        if (visuals.Phase != ADTMimicFormPhase.Body && visuals.Phase != ADTMimicFormPhase.Walk)
            return;

        if (moving)
        {
            visuals.WalkEnd = null;

            if (visuals.Phase == ADTMimicFormPhase.Body)
                ShowPhase(ent, ADTMimicFormPhase.Walk, visuals.WalkStart ?? form.WalkFrame);

            return;
        }

        if (visuals.Phase == ADTMimicFormPhase.Body)
            return;

        if (visuals.WalkEnd is { } end)
        {
            if (_timing.RealTime >= end)
                ShowPhase(ent, ADTMimicFormPhase.Body);

            return;
        }

        Entity<SpriteComponent?> sprite = (ent.Owner, ent.Comp2);
        if (!_sprite.LayerMapTryGet(sprite, ADTMimicFormLayers.WalkUnder, out var index, true))
            return;

        var step = form.WalkCycle / 2f;
        var time = ent.Comp2[index].AnimationTime % form.WalkCycle;
        var passed = time % step;
        var finished = passed < form.WalkFrame;
        var steps = (int) (time / step) + (finished ? 0 : 1);

        visuals.WalkStart = steps % 2 * step + form.WalkFrame;

        if (finished)
        {
            ShowPhase(ent, ADTMimicFormPhase.Body);
            return;
        }

        visuals.WalkEnd = _timing.RealTime + TimeSpan.FromSeconds(step - passed);
    }

    private void ShowPhase(
        Entity<ADTMimicFormVisualsComponent, SpriteComponent> ent,
        ADTMimicFormPhase phase,
        float startTime = 0f)
    {
        ent.Comp1.Phase = phase;
        ent.Comp1.WalkEnd = null;

        Entity<SpriteComponent?> sprite = (ent.Owner, ent.Comp2);

        foreach (var layer in Layers)
        {
            var active = layer.Phase == phase;
            _sprite.LayerSetVisible(sprite, layer.Key, active && (!layer.Pose || ent.Comp1.Shader != null));

            if (!active || phase == ADTMimicFormPhase.Body)
                continue;

            _sprite.LayerSetAutoAnimated(sprite, layer.Key, true);
            _sprite.LayerSetAnimationTime(sprite, layer.Key, 0f);
            _sprite.LayerSetAnimationTime(sprite, layer.Key, startTime);
        }
    }

    private void DrawSnapshots(DrawingHandleScreen handle)
    {
        var realTime = _timing.RealTime;
        var query = EntityQueryEnumerator<ADTMimicFormVisualsComponent, ADTMimicFormComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var visuals, out var form, out var sprite))
        {
            if (visuals.Snapshot != null && realTime > visuals.SnapshotEnd)
                continue;

            if (form.Source is not { } source || !TryComp<SpriteComponent>(source, out var sourceSprite))
                continue;

            if (visuals.Snapshot == null)
            {
                visuals.Snapshot = _clyde.CreateRenderTarget(
                    new Vector2i(FrameSize * 2, FrameSize * 2),
                    new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba8Srgb),
                    name: "adt-mimic-form");
                visuals.SnapshotEnd = realTime + visuals.SnapshotDuration;
            }

            DrawSnapshot(handle, visuals.Snapshot, (source, sourceSprite));

            if (sprite.Scale != sourceSprite.Scale)
                _sprite.SetScale((uid, sprite), sourceSprite.Scale);

            if (visuals.Shader == null)
                ApplyShader((uid, visuals, sprite), visuals.Snapshot);
        }
    }

    private void DrawSnapshot(DrawingHandleScreen handle, IRenderTexture target, Entity<SpriteComponent> source)
    {
        var sprite = source.Comp;
        var matrix = sprite.LocalMatrix;
        sprite.LocalMatrix = Matrix3x2.Identity;

        try
        {
            handle.RenderInRenderTarget(target, () =>
            {
                for (var i = 0; i < SnapshotDirections.Length; i++)
                {
                    var position = new Vector2(i % 2 + 0.5f, i / 2 + 0.5f) * FrameSize;
                    handle.DrawEntity(source.Owner,
                        position,
                        Vector2.One,
                        Angle.Zero,
                        Angle.Zero,
                        SnapshotDirections[i],
                        sprite);
                }
            }, Color.Transparent);
        }
        finally
        {
            sprite.LocalMatrix = matrix;
        }
    }

    private void ApplyShader(Entity<ADTMimicFormVisualsComponent, SpriteComponent> ent, IRenderTexture snapshot)
    {
        var shader = ProtoMan.Index(ent.Comp1.PoseShader).InstanceUnique();
        shader.SetParameter("mimicSource", snapshot.Texture);
        ent.Comp1.Shader = shader;

        Entity<SpriteComponent?> sprite = (ent.Owner, ent.Comp2);
        foreach (var layer in Layers)
        {
            if (!layer.Pose)
                continue;

            ent.Comp2.LayerSetShader(layer.Key, shader, ent.Comp1.PoseShader.Id);
            _sprite.LayerSetVisible(sprite, layer.Key, layer.Phase == ent.Comp1.Phase);
        }

        _sprite.LayerSetTexture(sprite, ADTMimicFormLayers.Source, snapshot.Texture);
        _sprite.LayerSetVisible(sprite, ADTMimicFormLayers.Source, true);
    }

    private sealed class SnapshotControl : Control
    {
        private readonly ADTMimicFormSystem _system;

        public SnapshotControl(ADTMimicFormSystem system)
        {
            _system = system;
        }

        protected override void Draw(DrawingHandleScreen handle)
        {
            base.Draw(handle);

            _system.DrawSnapshots(handle);
        }
    }

    private readonly record struct LayerInfo(ADTMimicFormLayers Key, ADTMimicFormPhase Phase, bool Pose);
}
