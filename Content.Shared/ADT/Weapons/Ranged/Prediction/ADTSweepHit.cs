using System.Numerics;
using Robust.Shared.Physics.Dynamics;

namespace Content.Shared.ADT.Weapons.Ranged.Prediction;

public readonly record struct ADTSweepHit(EntityUid Target, float Distance, Vector2 LocalPoint, Fixture Fixture);
