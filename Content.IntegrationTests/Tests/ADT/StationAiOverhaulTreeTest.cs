using System;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Research.Prototypes;

namespace Content.IntegrationTests.Tests.ADT;

[TestFixture]
public sealed class StationAiOverhaulTreeTest : GameTest
{
    [Test]
    public async Task HardwareBranchFitsBelowAlternativeResearch()
    {
        await Server.WaitAssertion(() =>
        {
            var all = SProtoMan.EnumeratePrototypes<TechnologyPrototype>().ToArray();
            var anchor = all.Single(t => t.ID == "AlternativeResearch");
            var root = all.Single(t => t.ID == "ADTStationAiSystems");
            var branch = all.Where(t => t.ID.StartsWith("ADTStationAi", StringComparison.Ordinal)).ToArray();
            var science = all.Where(t => t.Discipline == anchor.Discipline).ToArray();

            Assert.That(branch, Has.Length.EqualTo(15));
            Assert.That(root.RequiredTech.Select(id => id.Id), Is.EqualTo(new[] { anchor.ID }));
            Assert.That(root.Position.X, Is.EqualTo(anchor.Position.X));
            Assert.That(root.Position.Y, Is.GreaterThan(anchor.Position.Y));

            foreach (var tech in branch)
            {
                Assert.That(tech.Discipline, Is.EqualTo(anchor.Discipline), tech.ID);
                Assert.That(tech.Position.Y, Is.GreaterThanOrEqualTo(root.Position.Y), tech.ID);
                Assert.That(science.Count(t => t.Position == tech.Position), Is.EqualTo(1), tech.ID);
                var parents = tech.RequiredTech.Select(id => SProtoMan.Index(id))
                    .Where(t => t.Discipline == anchor.Discipline).ToArray();
                Assert.That(parents, Is.Not.Empty, tech.ID);
                foreach (var parent in parents)
                {
                    var from = parent.Position;
                    var to = tech.Position;
                    Assert.That(to.Y, Is.InRange(from.Y, from.Y + 2), tech.ID);
                    Assert.That(Math.Abs(to.X - from.X), Is.AtMost(2), tech.ID);

                    foreach (var other in science)
                    {
                        if (other == tech || other == parent)
                            continue;
                        var p = other.Position;
                        var vertical = p.X == from.X && p.Y >= from.Y && p.Y <= to.Y;
                        var horizontal = p.Y == to.Y && p.X >= Math.Min(from.X, to.X) && p.X <= Math.Max(from.X, to.X);
                        Assert.That(vertical || horizontal, Is.False, $"{parent.ID} -> {tech.ID} crosses {other.ID}");
                    }
                }
            }
        });
    }
}
