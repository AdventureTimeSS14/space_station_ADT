using System.Numerics;
using Robust.Shared.Maths;

namespace Content.Shared.ADT.Projectiles;

public static class ProjectileVelocityExtensions
{
    public static Vector2 KeepAim(this Vector2 userVelocity, Vector2 frameVelocity, Vector2 direction)
    {
        if (!direction.IsValid() || direction.IsLengthZero())
            return frameVelocity;

        var aim = direction.Normalized();
        var forwardSpeed = MathF.Max(0f, Vector2.Dot(userVelocity - frameVelocity, aim));

        return frameVelocity + aim * forwardSpeed;
    }
}
