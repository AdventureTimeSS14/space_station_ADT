using System.Linq;
using Content.Client.ADT.SpawnMenu;
using Content.Client.ADT.SpawnMenu.UI;
using Content.Client.UserInterface.Controls;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.ADT.DeliveryPortal;
using Content.Shared.ADT.Droppods.Components;
using Content.Shared.ADT.SpawnMenu;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.ADT.SpawnMenu;

public sealed class ADTSpawnDeliveryTest : InteractionTest
{
    private static readonly EntProtoId[] Blocked = ["Chair", "AdminInstantEffectSmoke3", "ADTEffectRain", "Smoke"];
    private static readonly EntProtoId[] Allowed = ["ChairOfficeLight", "SmokeGrenade"];

    [Test]
    public async Task PanelFiltersCargoAndLimitsDuplicates()
    {
        await Client.WaitAssertion(() =>
        {
            using var panel = new ADTSpawnDeliveryPanel();
            foreach (var id in Blocked)
                panel.AddItem(CProtoMan.Index(id));

            foreach (var id in Allowed)
                panel.AddItem(CProtoMan.Index(id));

            Assert.That(panel.GetCargo(), Is.EqualTo(Allowed));

            panel.ClearCargo();
            var wrench = CProtoMan.Index<EntityPrototype>(Wrench);
            for (var i = 0; i < ADTSpawnDeliveryRules.MaxItems; i++)
                panel.AddItem(wrench);

            panel.AddItem(CProtoMan.Index<EntityPrototype>(Screw));
            Assert.That(panel.GetCargo(), Is.EqualTo(Enumerable.Repeat<EntProtoId>(Wrench, 15)));
        });
    }

    [Test]
    public async Task RepeatedClicksKeepCursorAndCargo()
    {
        var controller = UiMan.GetUIController<ADTEntitySpawningUIController>();
        await Client.WaitPost(controller.ToggleWindow);
        await RunTicks(2);
        var window = GetWindow<ADTEntitySpawnWindow>();
        var panel = window.Delivery;
        var viewport = UiMan.ActiveScreen!.GetWidget<MainViewport>()!.Viewport;
        await ClickControl(window.DeliveryButton);
        await Client.WaitPost(() => panel.AddItem(CProtoMan.Index<EntityPrototype>(Wrench)));
        await ClickControl(panel.TargetButton);
        var cursor = viewport.CustomCursorShape;
        Assert.That(cursor, Is.Not.Null);

        Task Deliver() => Client.WaitPost(() =>
            controller.DeliverAt(CEntMan.System<SharedTransformSystem>().ToMapCoordinates(TargetCoords)));

        await Deliver();
        await Deliver();
        await Client.WaitPost(() => panel.AddItem(CProtoMan.Index<EntityPrototype>(Screw)));
        await Deliver();
        await RunSeconds(0.25f);
        await Server.WaitAssertion(() => Assert.That(OnMap<DroppodComponent>(), Has.Length.EqualTo(3)));
        await ClickControl(GetControlFromField<Button>("PortalButton", panel));
        await Deliver();
        await RunSeconds(0.25f);
        await Server.WaitAssertion(() => Assert.That(OnMap<ADTDeliveryPortalComponent>(), Is.Empty));
        Assert.That(panel.TargetButton.Pressed, Is.True);
        Assert.That(viewport.CustomCursorShape, Is.SameAs(cursor));
        Assert.That(panel.GetCargo(), Is.EqualTo(new EntProtoId[] { Wrench, Screw }));

        await RunSeconds(2.75f);
        await Deliver();
        await RunSeconds(0.25f);
        await Server.WaitAssertion(() => Assert.That(OnMap<ADTDeliveryPortalComponent>(), Has.Length.EqualTo(1)));
        Assert.That(viewport.CustomCursorShape, Is.SameAs(cursor));
        await Client.WaitPost(controller.CloseWindow);
    }

    [Test]
    public async Task ServerRejectsInvalidCargoAndSharesCooldownAcrossModes()
    {
        Task Send(ADTSpawnDeliveryKind kind, params EntProtoId[] items) => Client.WaitPost(() =>
            CEntMan.EntityNetManager.SendSystemNetworkMessage(new ADTSpawnDeliveryRequest(TargetCoords, kind, items)));

        var full = Enumerable.Repeat<EntProtoId>(Wrench, ADTSpawnDeliveryRules.MaxItems).ToArray();
        await Send(ADTSpawnDeliveryKind.Portal, [.. full, Screw]);
        foreach (var id in Blocked)
            await Send(ADTSpawnDeliveryKind.Portal, Wrench, id);

        await Send(ADTSpawnDeliveryKind.Droppod, full);
        await RunSeconds(0.25f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(OnMap<ADTDeliveryPortalComponent>(), Is.Empty);
            Assert.That(OnMap<DroppodComponent>().Single().Prototypes, Is.EqualTo(full));
        });

        await RunSeconds(1f);
        await Send(ADTSpawnDeliveryKind.Droppod, Screw);
        await Send(ADTSpawnDeliveryKind.Droppod, Wrench);
        await RunSeconds(0.25f);
        await Server.WaitAssertion(() => Assert.That(OnMap<DroppodComponent>(), Has.Length.EqualTo(3)));

        await RunSeconds(1f);
        await Send(ADTSpawnDeliveryKind.Portal, Screw, Wrench);
        await RunSeconds(0.25f);
        await Server.WaitAssertion(() => Assert.That(OnMap<ADTDeliveryPortalComponent>(), Is.Empty));

        await RunSeconds(0.5f);
        await Send(ADTSpawnDeliveryKind.Portal, Screw, Wrench);
        await RunSeconds(0.25f);
        await Server.WaitAssertion(() => Assert.That(OnMap<ADTDeliveryPortalComponent>(), Has.Length.EqualTo(1)));
    }

    private T[] OnMap<T>() where T : Component => SEntMan.EntityQuery<T, TransformComponent>()
        .Where(pair => pair.Item2.MapID == MapId)
        .Select(pair => pair.Item1)
        .ToArray();
}
