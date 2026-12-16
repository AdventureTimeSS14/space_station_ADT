using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Pair;
using Content.Shared.ADT.Posing;
using Content.Shared.Gravity;
using Content.Shared.Input;
using Content.Shared.Mind;
using Content.Shared.Movement.Components;
using Content.Shared.Physics;
using Content.Shared.Players;
using Content.Shared.Rotation;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Client.Input;
using Robust.Client.Timing;
using Robust.Shared.Animations;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Collision.Shapes;

namespace Content.IntegrationTests.Tests.ADT;

[TestFixture]
public sealed class PosingInputTest
{
    [Test]
    public async Task HoldShiftAndMoveShiftsSpriteOffset()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Fresh = true });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();

        EntityUid mob = default;
        await server.WaitPost(() =>
        {
            var gravity = server.EntMan.EnsureComponent<GravityComponent>(map.Grid.Owner);
            gravity.Enabled = true;
            gravity.Inherent = true;
            server.EntMan.Dirty(map.Grid.Owner, gravity);

            var session = server.PlayerMan.Sessions.First();
            server.EntMan.System<SharedMindSystem>().WipeMind(session.ContentData()?.Mind);
            mob = server.EntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            server.PlayerMan.SetAttachedEntity(session, mob);
        });
        await pair.RunTicksSync(10);

        var cTiming = (IClientGameTiming) client.Timing;
        var inputMan = client.ResolveDependency<IInputManager>();
        var inputSys = client.EntMan.System<InputSystem>();

        async Task Send(BoundKeyFunction func, BoundKeyState state)
        {
            await client.WaitPost(() =>
            {
                var msg = new ClientFullInputCmdMessage(cTiming.CurTick, cTiming.TickFraction,
                    inputMan.NetworkBindMap.KeyFunctionID(func))
                {
                    State = state,
                    Coordinates = EntityCoordinates.Invalid,
                    ScreenCoordinates = default,
                    Uid = EntityUid.Invalid,
                };
                inputSys.HandleInputCommand(client.Session!, func, msg);
            });
            await pair.RunTicksSync(2);
        }

        await Send(ContentKeyFunctions.PosingShift, BoundKeyState.Down);
        await server.WaitPost(() =>
        {
            var comp = server.EntMan.GetComponent<PosingComponent>(mob);
            Assert.That(comp.Shifting, Is.True, "server not shifting after PosingShift down");
        });
        await Send(ContentKeyFunctions.PosingOffsetUp, BoundKeyState.Down);
        await pair.RunTicksSync(5);

        await server.WaitPost(() =>
        {
            var comp = server.EntMan.GetComponent<PosingComponent>(mob);
            Assert.That(comp.CurrentOffset.Y, Is.GreaterThan(0f),
                $"offset={comp.CurrentOffset} buttons={comp.HeldPosingButtons}");

            var fixtures = server.EntMan.GetComponent<FixturesComponent>(mob);
            Assert.That(fixtures.Fixtures.ContainsKey("posing_hitbox"), Is.True, "server did not create posing hitbox");
            var hitbox = fixtures.Fixtures["posing_hitbox"];
            Assert.That(hitbox.CollisionLayer & (int) CollisionGroup.BulletImpassable, Is.Not.Zero);
            Assert.That(hitbox.Shape, Is.InstanceOf<PhysShapeCircle>());
            var circle = (PhysShapeCircle) hitbox.Shape;
            Assert.That(circle.Position.Y, Is.EqualTo(comp.CurrentOffset.Y).Within(0.01f),
                "posing hitbox did not follow offset");
            Assert.That(fixtures.Fixtures["fix1"].CollisionLayer & (int) CollisionGroup.BulletImpassable, Is.Zero,
                "original fixture still has bullet layer");
        });

        await Send(ContentKeyFunctions.PosingTiltLeft, BoundKeyState.Down);

        await server.WaitPost(() =>
        {
            var comp = server.EntMan.GetComponent<PosingComponent>(mob);
            Assert.That(comp.CurrentAngle.Degrees, Is.GreaterThan(0f),
                $"angle={comp.CurrentAngle.Degrees} tiltLeft={comp.TiltLeftHeld}");
        });
        await client.WaitPost(() =>
        {
            var local = client.PlayerMan.LocalEntity!.Value;
            var comp = client.EntMan.GetComponent<PosingComponent>(local);
            Assert.That(comp.CurrentOffset.Y, Is.GreaterThan(0f));
            Assert.That(comp.CurrentAngle.Degrees, Is.GreaterThan(0f));
        });

        await Send(ContentKeyFunctions.PosingOffsetUp, BoundKeyState.Up);
        await Send(ContentKeyFunctions.PosingTiltLeft, BoundKeyState.Up);
        await pair.RunTicksSync(2);

        var offsetYBefore = 0f;
        var angleBefore = 0d;
        await server.WaitPost(() =>
        {
            var comp = server.EntMan.GetComponent<PosingComponent>(mob);
            offsetYBefore = comp.CurrentOffset.Y;
            angleBefore = comp.CurrentAngle.Degrees;
            Assert.That(comp.Shifting, Is.True);

            server.EntMan.EnsureComponent<KnockedDownComponent>(mob);
            Assert.That(server.EntMan.System<StandingStateSystem>().IsDown(mob), Is.True);
        });
        await pair.RunTicksSync(10);

        await server.WaitPost(() =>
        {
            var comp = server.EntMan.GetComponent<PosingComponent>(mob);
            Assert.That(comp.Shifting, Is.True, "falling down reset shift");
            Assert.That(comp.CurrentOffset.Y, Is.EqualTo(offsetYBefore).Within(0.001f));
            Assert.That(comp.CurrentAngle.Degrees, Is.EqualTo(angleBefore).Within(0.01f));
        });
        await client.WaitPost(() =>
        {
            var local = client.PlayerMan.LocalEntity!.Value;
            var comp = client.EntMan.GetComponent<PosingComponent>(local);
            Assert.That(comp.Shifting, Is.True, "client falling down reset shift");
            Assert.That(comp.CurrentOffset.Y, Is.EqualTo(offsetYBefore).Within(0.001f));
            Assert.That(comp.CurrentAngle.Degrees, Is.EqualTo(angleBefore).Within(0.01f));
        });

        await Send(ContentKeyFunctions.PosingOffsetRight, BoundKeyState.Down);
        await Send(ContentKeyFunctions.PosingOffsetRight, BoundKeyState.Up);
        await Send(ContentKeyFunctions.PosingTiltRight, BoundKeyState.Down);
        await Send(ContentKeyFunctions.PosingTiltRight, BoundKeyState.Up);
        await pair.RunTicksSync(3);

        await server.WaitPost(() =>
        {
            var comp = server.EntMan.GetComponent<PosingComponent>(mob);
            Assert.That(comp.CurrentOffset.X, Is.GreaterThan(0f));
            Assert.That(comp.CurrentAngle.Degrees, Is.LessThan(angleBefore));
        });
        await client.WaitPost(() =>
        {
            var local = client.PlayerMan.LocalEntity!.Value;
            var comp = client.EntMan.GetComponent<PosingComponent>(local);
            Assert.That(comp.CurrentOffset.X, Is.GreaterThan(0f));
            Assert.That(comp.CurrentAngle.Degrees, Is.LessThan(angleBefore));

            var sprite = client.EntMan.GetComponent<SpriteComponent>(local);
            var rotationVisuals = client.EntMan.GetComponent<RotationVisualsComponent>(local);
            var expectedRotation = rotationVisuals.HorizontalRotation + comp.CurrentAngle;
            Assert.That(sprite.Rotation.Degrees, Is.EqualTo(expectedRotation.Degrees).Within(0.01f),
                $"lying rotation was not combined with pose tilt: {sprite.Rotation.Degrees} vs {expectedRotation.Degrees}");
        });

        await server.WaitPost(() =>
        {
            server.EntMan.RemoveComponent<KnockedDownComponent>(mob);
            Assert.That(server.EntMan.System<StandingStateSystem>().IsDown(mob), Is.False);
        });
        await pair.RunTicksSync(10);

        await server.WaitPost(() =>
        {
            var comp = server.EntMan.GetComponent<PosingComponent>(mob);
            Assert.That(comp.Shifting, Is.True, "standing up reset shift");
            Assert.That(comp.CurrentOffset.X, Is.GreaterThan(0f));
            Assert.That(comp.CurrentAngle.Degrees, Is.LessThan(angleBefore));
        });
        await client.WaitPost(() =>
        {
            var local = client.PlayerMan.LocalEntity!.Value;
            var comp = client.EntMan.GetComponent<PosingComponent>(local);
            var sprite = client.EntMan.GetComponent<SpriteComponent>(local);
            var rotationVisuals = client.EntMan.GetComponent<RotationVisualsComponent>(local);
            var expectedRotation = rotationVisuals.VerticalRotation + comp.CurrentAngle;
            Assert.That(sprite.Rotation.Degrees, Is.EqualTo(expectedRotation.Degrees).Within(0.01f),
                $"standing rotation was not combined with pose tilt: {sprite.Rotation.Degrees} vs {expectedRotation.Degrees}");
        });

        await client.WaitPost(() =>
        {
            var local = client.PlayerMan.LocalEntity!.Value;
            var anim = new Animation
            {
                Length = TimeSpan.FromMilliseconds(100),
                AnimationTracks =
                {
                    new AnimationTrackComponentProperty
                    {
                        ComponentType = typeof(SpriteComponent),
                        Property = nameof(SpriteComponent.Offset),
                        InterpolationMode = AnimationInterpolationMode.Linear,
                        KeyFrames =
                        {
                            new AnimationTrackProperty.KeyFrame(Vector2.Zero, 0f),
                            new AnimationTrackProperty.KeyFrame(new Vector2(0f, 0.2f), 0.05f),
                            new AnimationTrackProperty.KeyFrame(Vector2.Zero, 0.05f),
                        }
                    },
                    new AnimationTrackComponentProperty
                    {
                        ComponentType = typeof(SpriteComponent),
                        Property = nameof(SpriteComponent.Rotation),
                        InterpolationMode = AnimationInterpolationMode.Linear,
                        KeyFrames =
                        {
                            new AnimationTrackProperty.KeyFrame(Angle.Zero, 0f),
                            new AnimationTrackProperty.KeyFrame(Angle.FromDegrees(45f), 0.05f),
                            new AnimationTrackProperty.KeyFrame(Angle.Zero, 0.05f),
                        }
                    }
                }
            };
            client.EntMan.System<AnimationPlayerSystem>().Play(local, anim, "pose-test-anim");
        });
        await pair.RunTicksSync(10);

        await client.WaitPost(() =>
        {
            var local = client.PlayerMan.LocalEntity!.Value;
            var comp = client.EntMan.GetComponent<PosingComponent>(local);
            var sprite = client.EntMan.GetComponent<SpriteComponent>(local);
            var rotationVisuals = client.EntMan.GetComponent<RotationVisualsComponent>(local);
            var expectedOffset = comp.DefaultOffset + comp.CurrentOffset;
            var expectedRotation = rotationVisuals.VerticalRotation + comp.CurrentAngle;

            Assert.That(sprite.Offset.X, Is.EqualTo(expectedOffset.X).Within(0.001f), "animation reset pose offset X");
            Assert.That(sprite.Offset.Y, Is.EqualTo(expectedOffset.Y).Within(0.001f), "animation reset pose offset Y");
            Assert.That(sprite.Rotation.Degrees, Is.EqualTo(expectedRotation.Degrees).Within(0.01f),
                "animation reset pose tilt");
        });

        await server.WaitPost(() =>
        {
            server.EntMan.EnsureComponent<StunnedComponent>(mob);
        });
        await pair.RunTicksSync(4);

        await server.WaitPost(() =>
        {
            var comp = server.EntMan.GetComponent<PosingComponent>(mob);
            Assert.That(comp.Shifting, Is.False, "stun did not reset shift");
            Assert.That(comp.CurrentOffset, Is.EqualTo(Vector2.Zero));
            Assert.That(comp.CurrentAngle, Is.EqualTo(Angle.Zero));

            var fixtures = server.EntMan.GetComponent<FixturesComponent>(mob);
            Assert.That(fixtures.Fixtures.ContainsKey("posing_hitbox"), Is.False, "stun did not remove posing hitbox");
            Assert.That(fixtures.Fixtures["fix1"].CollisionLayer & (int) CollisionGroup.BulletImpassable, Is.Not.Zero,
                "stun did not restore bullet layer");
        });
        await client.WaitPost(() =>
        {
            var local = client.PlayerMan.LocalEntity!.Value;
            var comp = client.EntMan.GetComponent<PosingComponent>(local);
            Assert.That(comp.Shifting, Is.False, "client stun did not reset shift");
            Assert.That(comp.CurrentOffset, Is.EqualTo(Vector2.Zero));
            Assert.That(comp.CurrentAngle, Is.EqualTo(Angle.Zero));

            var sprite = client.EntMan.GetComponent<SpriteComponent>(local);
            Assert.That(sprite.Offset.X, Is.EqualTo(0f).Within(0.001f), "stun did not reset sprite offset X");
            Assert.That(sprite.Offset.Y, Is.EqualTo(0f).Within(0.001f), "stun did not reset sprite offset Y");
        });

        await Send(ContentKeyFunctions.PosingShift, BoundKeyState.Up);
        await pair.CleanReturnAsync();
    }
}
