using Content.IntegrationTests.Tests.Interaction;
using Content.Shared._Lua.AmmoLoader;
using Content.Shared._Mono.AmmoLoader;
using Robust.Shared.Containers;

namespace Content.IntegrationTests.Tests.ADT.ShipWeapons;

public sealed class AmmoLoaderUiTest : InteractionTest
{
    [Test]
    public async Task QuickUnloadEjectsOnlyTheSelectedType()
    {
        var loader = await Spawn("AmmoLoader");
        var first = await Spawn("Magazine57mmSmart");
        var second = await Spawn("Magazine57mmSmart");
        var other = await Spawn("Magazine57mmHE");
        await Server.WaitAssertion(() =>
        {
            ToggleNeedPower(loader);
            var container = Comp<AmmoLoaderComponent>(loader).Container;
            var containers = SEntMan.System<SharedContainerSystem>();
            foreach (var item in new[] { first, second, other })
                Assert.That(containers.Insert(SEntMan.GetEntity(item), container), Is.True);
        });
        await RunUntilSynced();

        const AmmoLoaderUiKey key = AmmoLoaderUiKey.Key;
        await Server.WaitAssertion(() =>
            Assert.That(SUiSys.TryOpenUi(SEntMan.GetEntity(loader), key, SPlayer), Is.True));
        await RunUntilSynced();
        await Client.WaitAssertion(() => Assert.That(TryGetBui(key, out _, loader), Is.True));

        await SendBui(key, new AmmoLoaderEjectGroupMessage("Magazine57mmSmart"), loader);
        await Server.WaitAssertion(() =>
        {
            var stored = Comp<AmmoLoaderComponent>(loader).Container.ContainedEntities;
            Assert.That(stored, Is.EquivalentTo(new[] { SEntMan.GetEntity(other) }));
            Assert.That(SEntMan.EntityExists(SEntMan.GetEntity(first)), Is.True);
            Assert.That(SEntMan.EntityExists(SEntMan.GetEntity(second)), Is.True);
        });
        await CloseBui(key, loader);
    }
}
