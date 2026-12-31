using System.Linq;
using System.Numerics;
using Content.Client.ADT.Silicons.StationAiOverhaul;
using Content.Server.Power.Components;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.ADT;

public sealed partial class StationAiOverhaulExtensionsTest
{
    [Test]
    public async Task ElectricalVisionReportsActualCableNetworks()
    {
        await Pair.CreateTestMap();
        EntityUid first = default;
        EntityUid middle = default;
        EntityUid last = default;
        await Server.WaitPost(() =>
        {
            Prepare();
            first = SSpawnAtPosition("CableHV", At(1));
            middle = SSpawnAtPosition("CableHV", At(2));
            last = SSpawnAtPosition("CableHV", At(3));
        });
        await Pair.RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Grant(AiProjectId.PowerVision);
            _extensions.UpdateSensors(_brain, _data, _projects);
            var readings = SComp<StationAiSensorDisplayComponent>(_brain).Cables;
            Assert.That(readings.Select(r => r.Cable), Is.EquivalentTo(new[]
            {
                SEntMan.GetNetEntity(first), SEntMan.GetNetEntity(middle), SEntMan.GetNetEntity(last),
            }));
            Assert.That(readings.Single(r => r.Cable == SEntMan.GetNetEntity(first)).Neighbors,
                Does.Contain(SEntMan.GetNetEntity(middle)));
            _extensions.UpdateSensors(_brain, _data, _projects);
            Assert.That(SComp<StationAiSensorDisplayComponent>(_brain).Cables, Is.SameAs(readings));
            SEntMan.DeleteEntity(middle);
        });
        await Pair.RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Grant(AiProjectId.PowerVision);
            _extensions.UpdateSensors(_brain, _data, _projects);
            var readings = SComp<StationAiSensorDisplayComponent>(_brain).Cables;
            Assert.That(readings.Count, Is.EqualTo(2));
            Assert.That(readings.All(r => r.Neighbors.Count == 0), Is.True);
        });
    }

    [Test]
    public async Task ElectricalVisionDoesNotExposeNeighborsOutsideItsRange()
    {
        await Pair.CreateTestMap();
        EntityUid edge = default;
        EntityUid outside = default;
        await Server.WaitPost(() =>
        {
            Prepare();
            var camera = SSpawnAtPosition("SurveillanceCameraGeneral", At(24));
            var power = SComp<ApcPowerReceiverComponent>(camera);
            power.NeedsPower = false;
            power.Powered = true;
            edge = SSpawnAtPosition("CableHV", At(24));
            outside = SSpawnAtPosition("CableHV", At(25));
        });
        await Pair.RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Grant(AiProjectId.PowerVision);
            _extensions.UpdateSensors(_brain, _data, _projects);
            var readings = SComp<StationAiSensorDisplayComponent>(_brain).Cables;
            Assert.That(readings.Select(r => r.Cable), Does.Contain(SEntMan.GetNetEntity(edge)));
            Assert.That(readings.Select(r => r.Cable), Does.Not.Contain(SEntMan.GetNetEntity(outside)));
            Assert.That(readings.SelectMany(r => r.Neighbors), Does.Not.Contain(SEntMan.GetNetEntity(outside)));
        });
    }

    [Test]
    public async Task BorgHighlightsStayInsideTheViewport()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var (borg, _) = Borg();
            var xform = SComp<TransformComponent>(borg);
            var position = SEntMan.System<SharedTransformSystem>().GetWorldPosition(xform);
            var bounds = new Box2Rotated(Box2.CenteredAround(position, new Vector2(10, 8)), Angle.FromDegrees(30), position);
            Assert.That(StationAiSensorDisplaySystem.OnScreen(xform.MapID, bounds, xform.MapID, position), Is.True);
            Assert.That(StationAiSensorDisplaySystem.OnScreen(xform.MapID, bounds, xform.MapID, position + new Vector2(30, 0)), Is.False);
            Assert.That(StationAiSensorDisplaySystem.OnScreen(MapId.Nullspace, bounds, xform.MapID, position), Is.False);
        });
    }
}
