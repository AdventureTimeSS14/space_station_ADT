using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Client.ADT.Silicons.StationAiOverhaul;
using Content.Client.Silicons.StationAi;
using Content.Server.ADT.Silicons.StationAiOverhaul;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.StationAi;
using Robust.Client.Player;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.GameObjects;
using Robust.Shared.Graphics;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.ADT;

public sealed class StationAiOverhaulLabTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true };

    [Test]
    public async Task LabReplacesDeletedBorgAndKeepsTheAi()
    {
        await Server.WaitAssertion(() =>
        {
            var lab = SEntMan.System<StationAiLabSystem>();
            var player = ServerSession!;
            lab.Enter(player, true);
            var borg = player.AttachedEntity!.Value;
            Assert.That(SEntMan.HasComponent<BorgChassisComponent>(borg));
            lab.Enter(player, false);
            var ai = player.AttachedEntity!.Value;
            SEntMan.DeleteEntity(borg);

            lab.Enter(player, true);
            Assert.That(player.AttachedEntity, Is.Not.EqualTo(borg));
            Assert.That(SEntMan.HasComponent<BorgChassisComponent>(player.AttachedEntity));
            lab.Enter(player, false);
            Assert.That(player.AttachedEntity, Is.EqualTo(ai));
        });
    }

    [Test]
    public async Task SwitchingBetweenAiAndBorgKeepsTheCameraOverlay()
    {
        await Server.WaitPost(() => SEntMan.System<StationAiLabSystem>().Enter(ServerSession!, false));
        await Pair.RunTicksSync(45);
        await Client.WaitAssertion(() =>
        {
            var local = Client.ResolveDependency<IPlayerManager>().LocalEntity;
            Assert.That(CEntMan.HasComponent<StationAiHeldComponent>(local), Is.True);
            Assert.That(CEntMan.TryGetComponent(local, out StationAiSensorDisplayComponent? display), Is.True);
            Assert.That(display!.Atmosphere, Is.Not.Empty);
            Assert.That(Client.ResolveDependency<IOverlayManager>().GetOverlay<StationAiOverlay>().BorgMode, Is.False);
            AssertOutlinesPreserveSprites();
        });
        await Server.WaitPost(() => SEntMan.System<StationAiLabSystem>().Enter(ServerSession!, true));
        await Pair.RunTicksSync(15);
        await Client.WaitAssertion(() =>
        {
            var local = Client.ResolveDependency<IPlayerManager>().LocalEntity;
            Assert.That(CEntMan.HasComponent<BorgChassisComponent>(local), Is.True);
            Assert.That(CEntMan.TryGetComponent(local, out StationAiBorgProgramsComponent? programs), Is.True);
            Assert.That(programs!.Modifier(AiModifier.BorgVision), Is.GreaterThan(0));
            Assert.That(Client.ResolveDependency<IOverlayManager>().GetOverlay<StationAiOverlay>().BorgMode, Is.True);
            Assert.That(Client.ResolveDependency<IOverlayManager>().HasOverlay<StationAiReadingsOverlay>(), Is.False);
            AssertOutlinesPreserveSprites();
        });
        await Server.WaitPost(() => SEntMan.EnsureComponent<StationAiOverlayComponent>(ServerSession!.AttachedEntity!.Value));
        await Pair.RunTicksSync(10);
        await Client.WaitAssertion(() =>
            Assert.That(Client.ResolveDependency<IOverlayManager>().GetOverlay<StationAiOverlay>().BorgMode, Is.False));
        await Server.WaitPost(() => SEntMan.RemoveComponent<StationAiOverlayComponent>(ServerSession!.AttachedEntity!.Value));
        await Pair.RunTicksSync(10);
        await Client.WaitAssertion(() =>
            Assert.That(Client.ResolveDependency<IOverlayManager>().GetOverlay<StationAiOverlay>().BorgMode, Is.True));
        await Server.WaitPost(() => SEntMan.System<StationAiLabSystem>().Enter(ServerSession!, false));
        await Pair.RunTicksSync(15);
        await Client.WaitAssertion(() =>
        {
            var local = Client.ResolveDependency<IPlayerManager>().LocalEntity;
            Assert.That(CEntMan.HasComponent<StationAiHeldComponent>(local), Is.True);
            Assert.That(Client.ResolveDependency<IOverlayManager>().GetOverlay<StationAiOverlay>().BorgMode, Is.False);
            AssertOutlinesPreserveSprites();
        });
    }

    [Test]
    public async Task ThreatOutlineTakesPriorityOverBorgTelemetry()
    {
        await Server.WaitPost(() => SEntMan.System<StationAiLabSystem>().Enter(ServerSession!, false));
        await Pair.RunTicksSync(45);
        await Client.WaitAssertion(() => WithSensorViewport(AssertThreatOutlinePriority));
    }

    [Test]
    public async Task BorgOutlinesUseOnlyTheCurrentCameraGridAndNetwork()
    {
        await Server.WaitPost(() => SEntMan.System<StationAiLabSystem>().Enter(ServerSession!, false));
        await Pair.RunTicksSync(45);
        await Client.WaitAssertion(() => WithSensorViewport(() =>
        {
            var local = Client.ResolveDependency<IPlayerManager>().LocalEntity!.Value;
            var uid = CEntMan.GetComponent<TransformComponent>(local).GridUid!.Value;
            Entity<BroadphaseComponent, MapGridComponent> grid =
                (uid, CEntMan.GetComponent<BroadphaseComponent>(uid), CEntMan.GetComponent<MapGridComponent>(uid));
            var overlay = Client.ResolveDependency<IOverlayManager>().GetOverlay<StationAiOverlay>();
            var bounds = Client.ResolveDependency<IEyeManager>().GetWorldViewbounds();
            overlay.UpdateCameraView(grid, bounds, null);
            Assert.That(overlay.CameraTiles(uid, bounds.Center), Is.Not.Empty);
            Assert.That(overlay.CameraTiles(local, bounds.Center), Is.Null);
            Assert.That(overlay.CameraTiles(uid, bounds.TopRight * 2 - bounds.Center), Is.Null);
            AssertViewportOutlines();
            overlay.UpdateCameraView(grid, bounds, "AreaXenobio");
            Assert.That(overlay.CameraTiles(uid, bounds.Center), Is.Null);
            overlay.UpdateCameraView(grid, bounds, null);
            Assert.That(overlay.CameraTiles(uid, bounds.Center), Is.Not.Empty);
        }));
    }

    private void AssertOutlinesPreserveSprites() => WithSensorViewport(AssertViewportOutlines);

    private void WithSensorViewport(Action assertion)
    {
        CEntMan.System<EyeSystem>().FrameUpdate(0);
        var eyes = Client.ResolveDependency<IEyeManager>();
        var originalViewport = eyes.MainViewport;
        var viewport = new SensorViewport(eyes.CurrentEye);
        viewport.Measure(new Vector2(1280, 720));
        viewport.Arrange(UIBox2.FromDimensions(Vector2.Zero, new Vector2(1280, 720)));
        eyes.MainViewport = viewport;
        try
        {
            assertion();
        }
        finally
        {
            eyes.MainViewport = originalViewport;
        }
    }

    private void AssertThreatOutlinePriority()
    {
        var local = Client.ResolveDependency<IPlayerManager>().LocalEntity;
        var display = CEntMan.GetComponent<StationAiSensorDisplayComponent>(local!.Value);
        var sensors = CEntMan.System<StationAiSensorDisplaySystem>();
        var sprites = CEntMan.System<SpriteSystem>();
        sensors.FrameUpdate(0);
        SpriteComponent? targetSprite = null;
        var target = NetEntity.Invalid;
        var borgs = CEntMan.EntityQueryEnumerator<BorgChassisComponent, StationAiBorgProgramsComponent, SpriteComponent>();
        while (borgs.MoveNext(out var uid, out _, out _, out var sprite))
        {
            if (!sprites.HasPostShader(sprite, StationAiSensorDisplaySystem.OutlineId))
                continue;

            target = CEntMan.GetNetEntity(uid);
            targetSprite = sprite;
            break;
        }
        Assert.That(targetSprite, Is.Not.Null);
        var previousThreats = display.Threats;
        var previousTelemetry = display.BorgTelemetry;
        try
        {
            display.Threats = [target];
            display.BorgTelemetry = false;
            sensors.FrameUpdate(0);
            Assert.That(sprites.TryGetPostShader(targetSprite!, StationAiSensorDisplaySystem.OutlineId, out var threat), Is.True);
            var threatShader = threat.Shader;
            display.Threats = [];
            display.BorgTelemetry = true;
            sensors.FrameUpdate(0);
            Assert.That(sprites.TryGetPostShader(targetSprite!, StationAiSensorDisplaySystem.OutlineId, out var telemetry), Is.True);
            Assert.That(telemetry.Shader, Is.Not.SameAs(threatShader));
            display.Threats = [target];
            sensors.FrameUpdate(0);
            Assert.That(sprites.TryGetPostShader(targetSprite!, StationAiSensorDisplaySystem.OutlineId, out var combined), Is.True);
            Assert.That(combined.Shader, Is.SameAs(threatShader));
        }
        finally
        {
            display.Threats = previousThreats;
            display.BorgTelemetry = previousTelemetry;
            sensors.FrameUpdate(0);
        }
    }

    private void AssertViewportOutlines()
    {
        var sensors = CEntMan.System<StationAiSensorDisplaySystem>();
        var sprites = CEntMan.System<SpriteSystem>();
        sensors.FrameUpdate(0);
        var count = 0;
        var query = CEntMan.EntityQueryEnumerator<SpriteComponent>();
        while (query.MoveNext(out _, out var sprite))
        {
            if (!sprites.HasPostShader(sprite, StationAiSensorDisplaySystem.OutlineId))
                continue;
            Assert.That(sprite.Color, Is.EqualTo(Robust.Shared.Maths.Color.White));
            count++;
        }
        Assert.That(count, Is.GreaterThan(0));
    }

    private sealed class SensorViewport(IEye eye) : Control, IViewportControl
    {
        public MapCoordinates ScreenToMap(Vector2 point) => new(
            eye.Position.Position + (point - GlobalPixelPosition - PixelSize / 2f) * new Vector2(1, -1) / 32f,
            eye.Position.MapId);

        public MapCoordinates PixelToMap(Vector2 point) => ScreenToMap(point);

        public Vector2 WorldToScreen(Vector2 point) => Vector2.Transform(point, GetWorldToScreenMatrix());

        public Matrix3x2 GetWorldToScreenMatrix() => Matrix3x2.CreateTranslation(-eye.Position.Position) *
            Matrix3x2.CreateScale(32, -32) * Matrix3x2.CreateTranslation(GlobalPixelPosition + PixelSize / 2f);

        public Matrix3x2 GetLocalToScreenMatrix() => Matrix3x2.CreateTranslation(GlobalPixelPosition);
    }
}
