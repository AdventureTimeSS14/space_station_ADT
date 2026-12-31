using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client._Mono.FireControl.UI;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server._Mono.FireControl;
using Content.Shared._Mono.FireControl;
using Robust.Client.UserInterface;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests.ADT.ShipWeapons;

public sealed class GunneryConsoleUiTest : InteractionTest
{
    // LuaM Start
    private const FireControlConsoleUiKey Key = FireControlConsoleUiKey.Key;

    private async Task<(NetEntity Console, NetCoordinates GunPos)> OpenConsole()
    {
        var grid = MapData.Grid;
        var gunPos = SEntMan.GetNetCoordinates(new EntityCoordinates(grid, new Vector2(0.5f, 1.5f)));
        var serverPos = SEntMan.GetNetCoordinates(new EntityCoordinates(grid, new Vector2(1.5f, 1.5f)));
        await SetTile(Plating, gunPos, grid);
        await SetTile(Plating, serverPos, grid);
        var server = await Spawn("GunneryServerHigh", serverPos);
        var console = await SpawnTarget("ComputerGunneryConsole");
        await Server.WaitPost(() =>
        {
            ToggleNeedPower(server);
            ToggleNeedPower(console);
        });
        await RunUntilSynced();

        // LuaM: Firing through the server alone misses UI access checks on the console.
        await Activate(console);
        await RunUntilSynced();
        await Client.WaitAssertion(() => Assert.That(TryGetBui(Key, out _, console), Is.True));
        return (console, gunPos);
    }

    private async Task CheckList(NetEntity console, params NetEntity[] expected)
    {
        await RunSeconds(1);
        await Client.WaitAssertion(() =>
        {
            Assert.That(TryGetBui(Key, out _, console), Is.True);
            Assert.That(CUiSys.TryGetUiState<FireControlConsoleBoundInterfaceState>(
                CEntMan.GetEntity(console), Key, out var state), Is.True);
            Assert.That(state.Connected, Is.True);
            Assert.That(state.FireControllables.Select(entry => entry.NetEntity), Is.EquivalentTo(expected));
        });
    }

    [Test]
    public async Task OpenConsoleTracksWeaponMounts()
    {
        var (console, gunPos) = await OpenConsole();
        await CheckList(console);
        var gun = await Spawn("WeaponTurretAK570", gunPos);
        await CheckList(console, gun);

        await Server.WaitPost(() => Transform.Unanchor(ToServer(gun)));
        await CheckList(console);
        await Server.WaitAssertion(() =>
            Assert.That(Transform.AnchorEntity((ToServer(gun), null, null), SEntMan.GetCoordinates(gunPos)), Is.True));
        await CheckList(console, gun);
        await Server.WaitPost(() => SDeleteNow(ToServer(gun)));
        await CheckList(console);
        await CloseBui(Key, console);
    }

    [Test]
    public async Task PlayerCanFireFromConsole()
    {
        var (console, gunPos) = await OpenConsole();
        var gun = await Spawn("WeaponTurretAK570", gunPos);

        var target = SEntMan.GetNetCoordinates(new EntityCoordinates(MapData.Grid, new Vector2(0.5f, 80f)));
        await SendBui(Key, new FireControlConsoleFireMessage([gun], target), console);
        await Server.WaitAssertion(() =>
            Assert.That(Comp<FireControllableComponent>(gun).LastShot, Is.GreaterThan(TimeSpan.Zero)));
        await CloseBui(Key, console);
    }

    [Test]
    public async Task RadarFiresOnlyWithSelectedWeapon()
    {
        var (console, gunPos) = await OpenConsole();
        var gun = await Spawn("WeaponTurretAK570", gunPos);
        await CheckList(console, gun);

        var window = GetWindow<FireControlWindow>();
        var radar = window.Radar;
        var button = window.WeaponsList[gun];

        // Aim above the ship. Clicking the centre would target the console itself.
        async Task ClickRadar()
        {
            var position = new Vector2(320f, 260f);
            var pixel = position * radar.UIScale;
            var screen = new ScreenCoordinates(radar.GlobalPixelPosition + pixel, radar.Window?.Id ?? default);
            foreach (var state in new[] { BoundKeyState.Down, BoundKeyState.Up })
            {
                await Client.DoGuiEvent(radar, new GUIBoundKeyEventArgs(
                    EngineKeyFunctions.UIClick, state, screen, default, position, pixel));
                await RunTicks(1);
            }
            await RunUntilSynced();
        }

        Assert.That(button.Pressed, Is.False);
        await ClickRadar();
        await Server.WaitAssertion(() =>
            Assert.That(Comp<FireControllableComponent>(gun).LastShot, Is.EqualTo(TimeSpan.Zero)));

        await ClickControl(button);
        Assert.That(button.Pressed, Is.True);

        // The release callback updates the cursor and must not request another shot.
        var pressed = new List<bool>();
        await Client.WaitPost(() => radar.OnRadarClick += _ => pressed.Add(radar.IsMouseDown()));
        await ClickRadar();
        await Client.WaitAssertion(() =>
        {
            Assert.That(pressed, Is.EqualTo(new[] { true, false }));
            Assert.That(radar.IsMouseDown(), Is.False);
        });
        await Server.WaitAssertion(() =>
            Assert.That(Comp<FireControllableComponent>(gun).LastShot, Is.GreaterThan(TimeSpan.Zero)));
        await CloseBui(Key, console);
    }
    // LuaM End
}
