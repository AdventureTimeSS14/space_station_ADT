using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.ADT.Body;
using Content.Server.ADT.Body.Rejection;
using Content.Server.ADT.Novakid;
using Content.Shared.ADT.Body.OrganHealth;
using Content.Shared.ADT.NightVision;
using Content.Shared.ADT.Surgery.Events;
using Content.Shared.ADT.Surgery.Prototypes;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Metabolism;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.ADT.Surgery;

[TestFixture]
public sealed class SurgerySpeciesOrgansTest : GameTest
{
    [SidedDependency(Side.Server)] private BodySystem _body = default!;
    [SidedDependency(Side.Server)] private IPrototypeManager _prototype = default!;
    [SidedDependency(Side.Server)] private OrganHealthSystem _organHealth = default!;
    [SidedDependency(Side.Server)] private HeartPulseSystem _pulse = default!;

    [Test]
    [RunOnSide(Side.Server)]
    [TestCase("MobHuman", "RemoveBrain", "RemoveHeart")]
    [TestCase("MobSlimePerson", null, "RemoveHeart,RemoveCore")]
    [TestCase("MobDrask", "RemoveBrain,RemoveHeart", null)]
    public void CoreOrgansAreRemovedFromTheRightCavity(string species, string head, string chest)
    {
        var patient = SSpawn(species);

        Assert.That(AvailableRemovals(patient, "SurgeryHeadOrgans", "SkullOpen"), Is.EquivalentTo(Split(head)));
        Assert.That(AvailableRemovals(patient, "SurgeryChestOrgans", "ChestOpen"), Is.EquivalentTo(Split(chest)));
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void NovakidLeaksAndThenStartsToBurst()
    {
        var patient = SSpawn("MobNovakid");
        var surgeon = SSpawn("MobHuman");
        var step = new SurgeryStepFinishedEvent(surgeon, false);

        SEntMan.EventBus.RaiseLocalEvent(patient, ref step);
        Assert.That(SComp<ADTUnstableShellComponent>(patient).Leaking, Is.True);
        Assert.That(SComp<ADTUnstableShellComponent>(patient).BurstAt, Is.Null);

        var closed = new SurgeryClosedEvent();
        SEntMan.EventBus.RaiseLocalEvent(patient, ref closed);
        Assert.That(SComp<ADTUnstableShellComponent>(patient).Leaking, Is.False);

        SEntMan.EventBus.RaiseLocalEvent(patient, ref step);
        SEntMan.EventBus.RaiseLocalEvent(patient, ref step);
        Assert.That(SComp<ADTUnstableShellComponent>(patient).BurstAt, Is.Not.Null);
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void OnlyForeignOrgansAreRejected()
    {
        var patient = SSpawn("MobHuman");
        Assert.That(_organHealth.TryGetOrgan(patient, "Liver", out var native), Is.True);
        Assert.That(SEntMan.HasComponent<ADTOrganRejectionComponent>(native.Owner), Is.False);

        Assert.That(_body.TryRemoveOrgan(native.Owner), Is.True);
        Assert.That(_body.TryInsertOrgan(patient, native.Owner), Is.True);
        Assert.That(SEntMan.HasComponent<ADTOrganRejectionComponent>(native.Owner), Is.False);

        Assert.That(_body.TryRemoveOrgan(native.Owner), Is.True);
        var foreign = SSpawn("OrganReptilianLiver");
        Assert.That(_body.TryInsertOrgan(patient, foreign), Is.True);
        Assert.That(SEntMan.HasComponent<ADTOrganRejectionComponent>(foreign), Is.True);

        Assert.That(_body.TryRemoveOrgan(foreign), Is.True);
        Assert.That(SEntMan.HasComponent<ADTOrganRejectionComponent>(foreign), Is.False);
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void NightVisionMovesWithTheEyes()
    {
        var donor = SSpawn("MobTajaran");
        var patient = SSpawn("MobHuman");
        Assert.That(SEntMan.HasComponent<NightVisionComponent>(donor), Is.True);

        Assert.That(_organHealth.TryGetOrgan(donor, "Eyes", out var eyes), Is.True);
        Assert.That(_body.TryRemoveOrgan(eyes.Owner), Is.True);
        Assert.That(SEntMan.HasComponent<NightVisionComponent>(donor), Is.False);

        Assert.That(_organHealth.TryGetOrgan(patient, "Eyes", out var oldEyes), Is.True);
        Assert.That(_body.TryRemoveOrgan(oldEyes.Owner), Is.True);
        Assert.That(_body.TryInsertOrgan(patient, eyes.Owner), Is.True);
        Assert.That(SEntMan.HasComponent<NightVisionComponent>(patient), Is.True);
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void DraskHeartsWorkTogether()
    {
        var patient = SSpawn("MobDrask");
        var cluster = SComp<ADTHeartClusterComponent>(patient);

        Assert.That(cluster.Working, Is.EqualTo(3));
        Assert.That(CountActiveHearts(patient), Is.EqualTo(1));
        Assert.That(_organHealth.HasRoom(patient, "Heart"), Is.False);

        Assert.That(_organHealth.ChangeDamage(patient, "Heart", 9f), Is.True);
        Assert.That(_organHealth.TryGetOrgan(patient, "Heart", out var best), Is.True);
        Assert.That(_organHealth.TryGetWorstOrgan(patient, "Heart", out var worst), Is.True);
        Assert.That(best.Comp.Damage, Is.EqualTo(3f).Within(0.01f));
        Assert.That(worst.Comp.Damage, Is.EqualTo(3f).Within(0.01f));

        Assert.That(_body.TryRemoveOrgan(best.Owner), Is.True);
        Assert.That(cluster.Working, Is.EqualTo(2));
        Assert.That(cluster.SpeedModifier, Is.LessThan(1f));
        Assert.That(CountActiveHearts(patient), Is.EqualTo(1));
        Assert.That(SEntMan.HasComponent<ADTIdleMetabolizerComponent>(best.Owner), Is.False);
        Assert.That(_organHealth.HasRoom(patient, "Heart"), Is.True);

        Assert.That(_body.TryInsertOrgan(patient, best.Owner), Is.True);
        Assert.That(cluster.Working, Is.EqualTo(3));
        Assert.That(cluster.SpeedModifier, Is.EqualTo(1f));
    }

    [Test]
    [RunOnSide(Side.Server)]
    [TestCase("MobHuman", true)]
    [TestCase("MobIPC", false)]
    [TestCase("MobNovakid", false)]
    public void OnlyLivingBodiesHavePulse(string species, bool expected)
    {
        var patient = SSpawn(species);
        Assert.That(_pulse.GetPulse(patient) != null, Is.EqualTo(expected));
    }

    [Test]
    [RunOnSide(Side.Server)]
    [TestCase("MobIPC")]
    [TestCase("MobNovakid")]
    public void ClosedBodiesRefuseOrgans(string species)
    {
        var patient = SSpawn(species);
        Assert.That(_body.TryInsertOrgan(patient, SSpawn("OrganHumanHeart")), Is.False);
        Assert.That(_body.TryInsertOrgan(patient, SSpawn("OrganHumanLungs")), Is.False);
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void IpcAcceptsOnlyRoboticBrain()
    {
        var patient = SSpawn("MobIPC");
        Assert.That(_organHealth.TryGetOrgan(patient, "Brain", out var brain), Is.True);
        Assert.That(_body.TryRemoveOrgan(brain.Owner), Is.True);
        Assert.That(_body.TryInsertOrgan(patient, SSpawn("OrganHumanBrain")), Is.False);
        Assert.That(_body.TryInsertOrgan(patient, brain.Owner), Is.True);
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void NovakidHasNoOrgansButKeepsMetabolism()
    {
        var patient = SSpawn("MobNovakid");
        Assert.That(_body.EnumerateOrgans<OrganHealthComponent>(patient), Is.Empty);
        Assert.That(_body.EnumerateOrgans<LungComponent>(patient).Count(), Is.EqualTo(1));
        Assert.That(_body.EnumerateOrgans<StomachComponent>(patient).Count(), Is.EqualTo(1));
        Assert.That(SComp<OrganFunctionsComponent>(patient).NaturalDetox, Is.True);

        var limits = new Dictionary<string, int>();
        foreach (var organ in _body.EnumerateOrgans<MetabolizerComponent>(patient))
        {
            foreach (var stage in organ.Comp2.Stages)
            {
                limits.Add(stage.Id, organ.Comp2.MaxReagentsProcessable);
            }
        }

        Assert.That(limits, Is.EquivalentTo(new Dictionary<string, int>
        {
            { "Respiration", 3 },
            { "Digestion", 3 },
            { "Bloodstream", 2 },
            { "Metabolites", 1 },
        }));
    }

    [Test]
    [RunOnSide(Side.Server)]
    [TestCase("MobHuman", false)]
    [TestCase("MobNovakid", false)]
    [TestCase("MobIPC", true)]
    [TestCase("MobSkeletonPerson", true)]
    public void StethoscopeHearsOnlyThoseWhoBreathe(string species, bool silent)
    {
        var patient = SSpawn(species);
        Assert.That(_body.EnumerateOrgans<LungComponent>(patient).Any(), Is.EqualTo(!silent));
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void HealedOrganIsNoLongerRotten()
    {
        var patient = SSpawn("MobHuman");
        Assert.That(_organHealth.TryGetOrgan(patient, "Liver", out var liver), Is.True);

        _organHealth.Rot(liver.Owner, liver.Comp.MaxDamage / 2f);
        Assert.That(liver.Comp.Rotten, Is.False);

        _organHealth.Rot(liver.Owner, liver.Comp.MaxDamage);
        Assert.That(liver.Comp.Rotten, Is.True);

        _organHealth.SetDamage(liver.Owner, 0f);
        Assert.That(liver.Comp.Rotten, Is.False);
    }

    private int CountActiveHearts(EntityUid patient)
    {
        return _body.EnumerateOrgans<MetabolizerComponent>(patient)
            .Count(organ => organ.Comp1.Category == "Heart" && !SEntMan.HasComponent<ADTIdleMetabolizerComponent>(organ.Owner));
    }

    private static string[] Split(string value)
    {
        return value?.Split(',') ?? [];
    }

    private string[] AvailableRemovals(EntityUid patient, string graphId, string nodeName)
    {
        var wanted = new[] { "RemoveBrain", "RemoveCore", "RemoveHeart" };
        var node = _prototype.Index<SurgeryGraphPrototype>(graphId).Nodes.First(node => node.Name == nodeName);
        var edges = node.Edges.Concat(node.Packages.SelectMany(id => _prototype.Index(id).Edges));

        return edges
            .Where(edge => wanted.Contains(edge.Id))
            .Where(edge => edge.Conditions.All(condition => condition.CheckWithInvert(patient, SEntMan)))
            .Select(edge => edge.Id)
            .ToArray();
    }
}
