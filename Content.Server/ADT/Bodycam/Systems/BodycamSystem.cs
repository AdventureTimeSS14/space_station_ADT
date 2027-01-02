using System.Numerics;
using Content.Server.ADT.Bodycam.Components;
using Content.Server.DeviceNetwork.Components;
using Content.Server.SurveillanceCamera;
using Content.Shared.ADT.Bodycam;
using Content.Shared.Access.Systems;
using Content.Shared.Clothing;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.Emp;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.StationAi;
using Content.Shared.SurveillanceCamera.Components;

namespace Content.Server.ADT.Bodycam.Systems;

public sealed partial class BodycamSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedIdCardSystem _idCards = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SurveillanceCameraSystem _cameras = default!;
    [Dependency] private SurveillanceCameraMapSystem _map = default!;

    private const float UpdateInterval = 0.25f;
    private float _elapsed;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BodycamComponent, ClothingGotEquippedEvent>(OnGotEquipped);
        SubscribeLocalEvent<BodycamComponent, ClothingGotUnequippedEvent>(OnGotUnequipped);
        SubscribeLocalEvent<BodycamComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<BodycamComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<BodycamComponent, SurveillanceCameraSetActiveAttemptEvent>(OnActivationAttempt);
    }

    public override void Update(float frameTime)
    {
        _elapsed += frameTime;
        if (_elapsed < UpdateInterval)
            return;

        _elapsed = 0;

        // MOD modules can add Bodycam to an already equipped helmet without an equip event.
        var query = EntityQueryEnumerator<BodycamComponent, SurveillanceCameraComponent>();
        while (query.MoveNext(out var uid, out _, out var camera))
            RefreshActive(uid, camera);
    }

    private void OnStartup(EntityUid uid, BodycamComponent component, ComponentStartup args)
    {
        _map.RemoveBodycamMarker(uid);
    }

    private void OnShutdown(EntityUid uid, BodycamComponent component, ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(uid) && TryComp<SurveillanceCameraComponent>(uid, out var camera) && camera.Active)
            _cameras.SetActive(uid, false, camera);
        _map.RemoveBodycamMarker(uid);
    }

    private void OnGotEquipped(EntityUid uid, BodycamComponent component, ref ClothingGotEquippedEvent args)
    {
        EnsureComp<StationAiVisionComponent>(args.Wearer);
        if (TryComp<SurveillanceCameraComponent>(uid, out var camera))
            RefreshActive(uid, camera);
    }

    private void OnGotUnequipped(EntityUid uid, BodycamComponent component, ref ClothingGotUnequippedEvent args)
    {
        RemComp<StationAiVisionComponent>(args.Wearer);
        if (TryComp<SurveillanceCameraComponent>(uid, out var camera) && camera.Active)
            _cameras.SetActive(uid, false, camera);
    }

    private void OnActivationAttempt(EntityUid uid, BodycamComponent component, ref SurveillanceCameraSetActiveAttemptEvent args)
    {
        if (!CanTransmit(uid, out _))
            args.Cancelled = true;
    }

    private void RefreshActive(EntityUid uid, SurveillanceCameraComponent camera)
    {
        var active = CanTransmit(uid, out _);
        if (active != camera.Active)
            _cameras.SetActive(uid, active, camera);
    }

    public bool CanTransmit(EntityUid uid, out EntityUid wearer)
    {
        wearer = default;
        if (TerminatingOrDeleted(uid)
            || HasComp<EmpDisabledComponent>(uid)
            || !_inventory.TryGetContainingSlot(uid, out var slot)
            || (slot.SlotFlags & (SlotFlags.NECK | SlotFlags.HEAD)) == 0)
            return false;

        wearer = Transform(uid).ParentUid;
        return !TerminatingOrDeleted(wearer);
    }

    private string GetContactName(EntityUid wearer)
    {
        if (!_inventory.TryGetSlotEntity(wearer, "id", out var idUid)
            || !_idCards.TryGetIdCard(idUid.Value, out var idCard))
            return Loc.GetString("adt-bodycam-no-id");

        var job = idCard.Comp.LocalizedJobTitle;
        var name = idCard.Comp.FullName;

        return Loc.GetString("adt-bodycam-contact-name",
            ("job", string.IsNullOrWhiteSpace(job) ? Loc.GetString("adt-bodycam-unknown-job") : job),
            ("name", string.IsNullOrWhiteSpace(name) ? Loc.GetString("adt-bodycam-unknown-name") : name));
    }

    /// <summary>
    /// Returns reachable cameras. Only discovery can add names to the monitor's list.
    /// Cameras on another grid can stream but have no marker on this map.
    /// </summary>
    public List<BodycamContact> GetContacts(
        EntityUid monitor,
        IReadOnlyDictionary<string, TimeSpan> seen,
        Dictionary<string, string> known,
        bool discovering,
        TimeSpan now,
        TimeSpan timeout)
    {
        var contacts = new List<BodycamContact>();
        if (seen.Count == 0)
            return contacts;

        var monitorTransform = Transform(monitor);
        var grid = monitorTransform.GridUid;
        var worldToGrid = grid is { } gridUid ? _transform.GetInvWorldMatrix(Transform(gridUid)) : default;
        var monitorPosition = _transform.GetWorldPosition(monitorTransform);
        var query = EntityQueryEnumerator<BodycamComponent, SurveillanceCameraComponent, DeviceNetworkComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var camera, out var device, out var xform))
        {
            if (!camera.Active
                || device.NetIdEnum != DeviceNetworkComponent.DeviceNetIdDefaults.Wireless
                || device.ReceiveFrequencyId != BodycamNetwork.Subnet
                || !seen.TryGetValue(device.Address, out var lastSeen)
                || now - lastSeen > timeout
                || xform.MapID != monitorTransform.MapID
                || !CanTransmit(uid, out var wearer)
                || !HasComp<EyeComponent>(uid)
                || !TryComp<WirelessNetworkComponent>(uid, out var wireless))
                continue;

            // Native connect/heartbeat replies go directly to the monitor.
            var worldPosition = _transform.GetWorldPosition(xform);
            if (Vector2.DistanceSquared(monitorPosition, worldPosition) > wireless.Range * wireless.Range)
                continue;

            if (!known.ContainsKey(device.Address))
            {
                if (!discovering)
                    continue;

                known.Add(device.Address, GetContactName(wearer));
            }

            Vector2? position = null;
            if (grid != null && xform.GridUid == grid)
            {
                var local = Vector2.Transform(worldPosition, worldToGrid);
                position = new Vector2(MathF.Round(local.X * 2f) / 2f, MathF.Round(local.Y * 2f) / 2f);
            }

            contacts.Add(new BodycamContact(GetNetEntity(uid), device.Address, position));
        }

        contacts.Sort((a, b) => string.CompareOrdinal(a.Address, b.Address));
        return contacts;
    }
}
