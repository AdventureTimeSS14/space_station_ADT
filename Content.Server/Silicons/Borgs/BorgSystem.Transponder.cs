using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeviceNetwork;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.DeviceNetwork.Events;
using Content.Shared.Damage.Components;
using Content.Shared.Emag.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Interaction.Components; // ADT-Tweak
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.Popups;
using Content.Shared.Robotics;
using Content.Shared.Robotics.Components;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.ADT.Silicons.Borgs.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server.Silicons.Borgs;

/// <inheritdoc/>
public sealed partial class BorgSystem
{
    // ADT-Tweak start
    private static readonly ProtoId<NpcFactionPrototype> NanoTrasenFactionId = "NanoTrasen";
    private static readonly ProtoId<DeviceFrequencyPrototype> RoboticsConsoleFrequencyId = "RoboticsConsole";

    [Dependency] private NpcFactionSystem _npcFaction = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    private uint _roboticsConsoleFrequency;
    // ADT-Tweak end

    private void InitializeTransponder()
    {
        _roboticsConsoleFrequency = _prototypes.Index(RoboticsConsoleFrequencyId).Frequency; // ADT-Tweak
        SubscribeLocalEvent<BorgTransponderComponent, DeviceNetworkPacketEvent>(OnPacketReceived);
        SubscribeLocalEvent<BorgTransponderComponent, ComponentRemove>(OnTransponderRemoved); // ADT-Tweak
        SubscribeLocalEvent<ADTBorgFrozenComponent, ComponentShutdown>(OnBorgUnfrozen); // ADT-Tweak
    }

    public void UpdateTransponder(float frameTime)
    {
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<BorgTransponderComponent, BorgChassisComponent, DeviceNetworkComponent, MetaDataComponent>();
        while (query.MoveNext(out var uid, out var comp, out var chassis, out var device, out var meta))
        {
            if (comp.NextDisable is { } nextDisable && now >= nextDisable)
                DoDisable((uid, comp, chassis, meta));

            if (now < comp.NextBroadcast)
                continue;

            var chargeFraction = 0f;
            if (_powerCell.TryGetBatteryFromSlot(uid, out var battery))
                chargeFraction = _battery.GetChargeLevel(battery.Value.AsNullable());

            var hpPercent = CalcHP(uid);

            // ADT-Tweak start
            var hasBrain = CheckBrain(chassis.BrainEntity);
            var frozen = comp.FakeDisabled || HasComp<ADTBorgFrozenComponent>(uid);
            var canDisable = comp.NextDisable == null && (hasBrain || frozen);
            // ADT-Tweak end
            var data = new CyborgControlData(
                comp.Sprite,
                comp.Name,
                meta.EntityName,
                chargeFraction,
                hpPercent,
                CountOccupiedModuleSlots(uid), // ADT-Tweak
                hasBrain,
                canDisable,
                // ADT-Tweak start
                frozen,
                device.DeviceNetId,
                device.ReceiveFrequency ?? 0);
                // ADT-Tweak end

            var payload = new NetworkPayload()
            {
                [DeviceNetworkConstants.Command] = DeviceNetworkConstants.CmdUpdatedState,
                [RoboticsConsoleConstants.NET_CYBORG_DATA] = data
            };
            // ADT-Tweak start
            if (_npcFaction.IsMember(uid, NanoTrasenFactionId))
            {
                var consoles = EntityQueryEnumerator<RoboticsConsoleComponent, DeviceNetworkComponent>();
                while (consoles.MoveNext(out _, out _, out var consoleDevice))
                {
                    if (consoleDevice.DeviceNetId != (int) DeviceNetworkComponent.DeviceNetIdDefaults.Wireless
                        || consoleDevice.ReceiveFrequency != _roboticsConsoleFrequency
                        || string.IsNullOrEmpty(consoleDevice.Address))
                    {
                        continue;
                    }

                    _deviceNetwork.QueuePacket(
                        uid,
                        consoleDevice.Address,
                        payload,
                        _roboticsConsoleFrequency,
                        (int) DeviceNetworkComponent.DeviceNetIdDefaults.Wireless,
                        device);
                }
            }
            else
            {
                _deviceNetwork.QueuePacket(uid, null, payload, device: device);
            }
            // ADT-Tweak end

            comp.NextBroadcast = now + comp.BroadcastDelay;
        }
    }

    private void DoDisable(Entity<BorgTransponderComponent, BorgChassisComponent, MetaDataComponent> ent)
    {
        ent.Comp1.NextDisable = null;
        ent.Comp1.NextBroadcast = _timing.CurTime; // ADT-Tweak
        if (ent.Comp1.FakeDisabling)
        {
            ent.Comp1.FakeDisabled = true;
            ent.Comp1.FakeDisabling = false;
            return;
        }

        if (!CheckBrain(ent.Comp2.BrainEntity)) // ADT-Tweak
            return;

        var message = Loc.GetString(ent.Comp1.DisabledPopup, ("name", Name(ent, ent.Comp3)));
        _popup.PopupEntity(message, ent);
        EnsureComp<ADTBorgFrozenComponent>(ent); // ADT-Tweak
    }

    private void OnPacketReceived(Entity<BorgTransponderComponent> ent, ref DeviceNetworkPacketEvent args)
    {
        var payload = args.Data;
        if (!payload.TryGetValue(DeviceNetworkConstants.Command, out string? command))
            return;

        if (command == RoboticsConsoleConstants.NET_DISABLE_COMMAND)
            Disable(ent);
        else if (command == RoboticsConsoleConstants.NET_ENABLE_COMMAND) // ADT-Tweak
            Unfreeze(ent);
        else if (command == RoboticsConsoleConstants.NET_DESTROY_COMMAND)
            Destroy(ent.Owner);
    }

    private void Disable(Entity<BorgTransponderComponent, BorgChassisComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp2) || !CheckBrain(ent.Comp2.BrainEntity) || ent.Comp1.NextDisable != null ||
            ent.Comp1.FakeDisabled || HasComp<ADTBorgFrozenComponent>(ent)) // ADT-Tweak
            return;

        // update ui immediately
        ent.Comp1.NextBroadcast = _timing.CurTime;

        if (CheckEmagged(ent, "disabled"))
            ent.Comp1.FakeDisabling = true;
        else
            _popup.PopupEntity(Loc.GetString(ent.Comp1.DisablingPopup), ent, ent); // ADT-Tweak

        ent.Comp1.NextDisable = _timing.CurTime + ent.Comp1.DisableDelay;
    }

    /// <summary>
    /// Makes a borg with <see cref="BorgTransponderComponent"/> explode
    /// </summary>
    /// <param name="ent">the entity of the borg</param>
    public void Destroy(Entity<BorgTransponderComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;

        // this is stealthy until someone realises you havent exploded
        if (CheckEmagged(ent, "destroyed"))
        {
            // prevent reappearing on the console a few seconds later
            RemComp<BorgTransponderComponent>(ent);
            return;
        }

        // ADT-Tweak start
        if (!_trigger.ActivateTimerTrigger(ent.Owner))
            return;

        EnsureComp<BlockMovementComponent>(ent);
        // ADT-Tweak end
        var message = Loc.GetString(ent.Comp.DestroyingPopup, ("name", Name(ent)));
        _popup.PopupEntity(message, ent);
    }

    private bool CheckEmagged(EntityUid uid, string name)
    {
        if (_emag.CheckFlag(uid, EmagType.Interaction))
        {
            _popup.PopupEntity(Loc.GetString($"borg-transponder-emagged-{name}-popup"), uid, uid, PopupType.LargeCaution);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Sets <see cref="BorgTransponderComponent.Sprite"/>.
    /// </summary>
    public void SetTransponderSprite(Entity<BorgTransponderComponent> ent, SpriteSpecifier sprite)
    {
        ent.Comp.Sprite = sprite;
    }

    /// <summary>
    /// Sets <see cref="BorgTransponderComponent.Name"/>.
    /// </summary>
    public void SetTransponderName(Entity<BorgTransponderComponent> ent, string name)
    {
        ent.Comp.Name = name;
    }

    /// <summary>
    /// Returns a ratio between 0 and 1, 1 when they have no damage and 0 whenever they are crit (or more damaged)
    /// </summary>
    private float CalcHP(EntityUid uid)
    {
        if (!TryComp<DamageableComponent>(uid, out var damageable))
            return 1;

        if (!_mobState.IsAlive(uid))
            return 0;

        if (!_mobThresholdSystem.TryGetThresholdForState(uid, MobState.Critical, out var threshold))
        {
            Log.Error($"Borg({ToPrettyString(uid)}), doesn't have critical threshold.");
            return 1;
        }

        return 1 - ((FixedPoint2)(_damageable.GetTotalDamage((uid, damageable)) / threshold)).Float();
    }

    /// <summary>
    /// Returns true if the borg has a brain
    /// </summary>
    private bool CheckBrain(EntityUid? brainEntity)
    {
        if (brainEntity == null)
            return false;

        // if the brainEntity.Value has the component MMIComponent then it is a MMI,
        // in that case it trys to get the "brain" of the MMI, if it is null the MMI is empty and so it returns false
        if (TryComp<MMIComponent>(brainEntity.Value, out var mmi) && _itemSlotsSystem.GetItemOrNull(brainEntity.Value, mmi.BrainSlotId) == null)
            return false;

        return true;
    }
}
