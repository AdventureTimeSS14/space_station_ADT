using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.Explosion.EntitySystems;
using Content.Shared.ADT.Body.Bones;
using Content.Shared.Body;
using Content.Shared.Damage;
using Content.Shared.Explosion;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.ADT.Surgery;

public sealed class ExplosionDismemberTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [Test]
    public async Task BeforeExplodeDetachesLimb()
    {
        var before = 0;

        await Server.WaitAssertion(() =>
        {
            var bones = PrepareBones();
            before = CountLimbs(bones);
            Assert.That(before, Is.EqualTo(4));

            var damage = new DamageSpecifier
            {
                DamageDict =
                {
                    ["Blunt"] = 200,
                },
            };

            var ev = new BeforeExplodeEvent(damage, "Default", new List<EntityUid>());
            SEntMan.EventBus.RaiseLocalEvent(SPlayer, ref ev);

            Assert.That(CountLimbs(bones), Is.LessThan(before));
        });
    }

    [Test]
    public async Task ExplosionDetachesLimb()
    {
        var before = 0;

        await Server.WaitAssertion(() =>
        {
            var bones = PrepareBones();
            before = CountLimbs(bones);

            var coords = SEntMan.System<SharedTransformSystem>().GetMapCoordinates(SPlayer);
            SEntMan.System<ExplosionSystem>().QueueExplosion(coords, "Default", 200f, 5f, 40f, null, canCreateVacuum: false);
        });

        await RunTicks(30);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(SPlayer), Is.True);
            Assert.That(CountLimbs(SEntMan.GetComponent<ADTBonesComponent>(SPlayer)), Is.LessThan(before));
        });
    }

    private ADTBonesComponent PrepareBones()
    {
        var bones = SEntMan.GetComponent<ADTBonesComponent>(SPlayer);
        bones.ExplosionDismemberHeavy = 0f;
        bones.ExplosionDismemberDevastating = 0f;
        return bones;
    }

    private int CountLimbs(ADTBonesComponent bones)
    {
        return SEntMan.System<BodySystem>()
            .EnumerateOrgans<OrganComponent>(SPlayer)
            .Count(o => o.Comp1.Category is { } category && bones.ExplosionDismemberZones.Contains(category));
    }
}
