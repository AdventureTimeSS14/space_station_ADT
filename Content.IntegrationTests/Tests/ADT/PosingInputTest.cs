using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Pair;
using Content.Shared.ADT.Posing;
using Content.Shared.Gravity;
using Content.Shared.Input;
using Content.Shared.Mind;
using Content.Shared.Movement.Components;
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

        Vector2 serverBasePos = default;
        Vector2 clientBasePos = default;
        await server.WaitPost(() => serverBasePos = server.EntMan.GetComponent<TransformComponent>(mob).LocalPosition);
        await client.WaitPost(() => clientBasePos = client.EntMan.GetComponent<TransformComponent>(client.PlayerMan.LocalEntity!.Value).LocalPosition);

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

            var xform = server.EntMan.GetComponent<TransformComponent>(mob);
            Assert.That(xform.LocalPosition.Y - serverBasePos.Y, Is.EqualTo(comp.CurrentOffset.Y).Within(0.01f),
                "server transform did not follow pose offset");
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

            var xform = client.EntMan.GetComponent<TransformComponent>(local);
            Assert.That(xform.LocalPosition.Y - clientBasePos.Y, Is.EqualTo(comp.CurrentOffset.Y).Within(0.01f),
                "client transform did not follow pose offset");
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

            var xform = client.EntMan.GetComponent<TransformComponent>(local);
            Assert.That(xform.LocalPosition.X - clientBasePos.X, Is.EqualTo(comp.CurrentOffset.X).Within(0.01f),
                "client transform did not follow pose offset X");
            Assert.That(xform.LocalPosition.Y - clientBasePos.Y, Is.EqualTo(comp.CurrentOffset.Y).Within(0.01f),
                "client transform did not follow pose offset Y");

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
            var xform = client.EntMan.GetComponent<TransformComponent>(local);
            var rotationVisuals = client.EntMan.GetComponent<RotationVisualsComponent>(local);
            var expectedRotation = rotationVisuals.VerticalRotation + comp.CurrentAngle;

            Assert.That(sprite.Offset.X, Is.EqualTo(0f).Within(0.001f), "animation reset pose offset X");
            Assert.That(sprite.Offset.Y, Is.EqualTo(0f).Within(0.001f), "animation reset pose offset Y");
            Assert.That(xform.LocalPosition.X - clientBasePos.X, Is.EqualTo(comp.CurrentOffset.X).Within(0.01f),
                "animation reset pose position X");
            Assert.That(xform.LocalPosition.Y - clientBasePos.Y, Is.EqualTo(comp.CurrentOffset.Y).Within(0.01f),
                "animation reset pose position Y");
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

            var xform = server.EntMan.GetComponent<TransformComponent>(mob);
            Assert.That(xform.LocalPosition.X, Is.EqualTo(serverBasePos.X).Within(0.01f), "stun did not reset server pose position X");
            Assert.That(xform.LocalPosition.Y, Is.EqualTo(serverBasePos.Y).Within(0.01f), "stun did not reset server pose position Y");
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

            var xform = client.EntMan.GetComponent<TransformComponent>(local);
            Assert.That(xform.LocalPosition.X, Is.EqualTo(clientBasePos.X).Within(0.01f), "stun did not reset client pose position X");
            Assert.That(xform.LocalPosition.Y, Is.EqualTo(clientBasePos.Y).Within(0.01f), "stun did not reset client pose position Y");
        });

        await Send(ContentKeyFunctions.PosingShift, BoundKeyState.Up);
        await pair.CleanReturnAsync();
    }
}
