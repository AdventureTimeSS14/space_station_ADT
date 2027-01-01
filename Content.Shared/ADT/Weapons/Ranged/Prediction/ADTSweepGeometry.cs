using System.Numerics;
using Robust.Shared.Physics.Collision.Shapes;
using PhysicsTransform = Robust.Shared.Physics.Transform;

namespace Content.Shared.ADT.Weapons.Ranged.Prediction;

public static class ADTSweepGeometry
{
    private const float ParallelEpsilon = 0.000001f;

    public static bool TryEnter(
        IPhysShape shape,
        Vector2 origin,
        Vector2 direction,
        float length,
        float radius,
        out float distance,
        out Vector2 center)
    {
        switch (shape)
        {
            case PhysShapeCircle circle:
                center = circle.Position;
                return TryEnterCircle(origin - center, direction, length, circle.Radius + radius, out distance);
            case PolygonShape { VertexCount: > 2 } polygon:
                center = polygon.Centroid;
                return TryEnterPolygon(polygon, origin, direction, length, radius, out distance);
            default:
                var box = shape.ComputeAABB(PhysicsTransform.Empty, 0);
                center = box.Center;
                return TryEnterBox(box, origin, direction, length, radius, out distance);
        }
    }

    private static bool TryEnterCircle(Vector2 origin, Vector2 direction, float length, float radius, out float distance)
    {
        distance = 0f;

        var outside = origin.LengthSquared() - radius * radius;
        if (outside <= 0f)
            return true;

        var approach = Vector2.Dot(origin, direction);
        if (approach >= 0f)
            return false;

        var discriminant = approach * approach - outside;
        if (discriminant < 0f)
            return false;

        distance = -approach - MathF.Sqrt(discriminant);
        return distance <= length;
    }

    private static bool TryEnterPolygon(PolygonShape polygon, Vector2 origin, Vector2 direction, float length, float radius, out float distance)
    {
        distance = 0f;
        var exit = length;

        for (var i = 0; i < polygon.VertexCount; i++)
        {
            var normal = polygon.Normals[i];
            var numerator = Vector2.Dot(normal, polygon.Vertices[i] - origin) + radius;
            var denominator = Vector2.Dot(normal, direction);

            if (!Clip(numerator, denominator, ref distance, ref exit))
                return false;
        }

        return true;
    }

    public static bool TryEnterBox(Box2 box, Vector2 origin, Vector2 direction, float length, float radius, out float distance)
    {
        distance = 0f;
        var exit = length;

        return Clip(box.Right - origin.X + radius, direction.X, ref distance, ref exit)
               && Clip(origin.X - box.Left + radius, -direction.X, ref distance, ref exit)
               && Clip(box.Top - origin.Y + radius, direction.Y, ref distance, ref exit)
               && Clip(origin.Y - box.Bottom + radius, -direction.Y, ref distance, ref exit);
    }

    private static bool Clip(float numerator, float denominator, ref float enter, ref float exit)
    {
        if (MathF.Abs(denominator) < ParallelEpsilon)
            return numerator >= 0f;

        var time = numerator / denominator;
        if (denominator < 0f)
            enter = MathF.Max(enter, time);
        else
            exit = MathF.Min(exit, time);

        return enter <= exit;
    }
}
