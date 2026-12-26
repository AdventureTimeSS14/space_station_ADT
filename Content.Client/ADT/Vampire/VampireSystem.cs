// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Client.Administration.Managers;
using Content.Client.Alerts;
using Content.Client.Ghost;
using Content.Shared.Administration;
using Content.Shared.ADT.Vampire;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.StatusIcon;
using Content.Shared.StatusIcon.Components;
using Robust.Client.GameObjects;
using Robust.Client.Player;

namespace Content.Client.ADT.Vampire;

public sealed partial class VampireSystem : SharedVampireSystem
{
    [Dependency] private GhostSystem _ghost = default!;
    [Dependency] private IClientAdminManager _admin = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VampireComponent, GetStatusIconsEvent>(GetVampireIcons);
        SubscribeLocalEvent<ThrallComponent, GetStatusIconsEvent>(GetThrallIcons);
        SubscribeLocalEvent<VampireComponent, UpdateAlertSpriteEvent>(OnUpdateAlert);

        SubscribeLocalEvent<VampireDiablerieComponent, ComponentStartup>(OnDiablerieStartup);
        SubscribeLocalEvent<VampireDiablerieComponent, ComponentShutdown>(OnDiablerieShutdown);
        SubscribeLocalEvent<VampireDiablerieComponent, AfterAutoHandleStateEvent>(OnDiablerieStateUpdated);
    }

    private void GetVampireIcons(Entity<VampireComponent> ent, ref GetStatusIconsEvent args)
    {
        if (HasComp<Content.Shared.Antag.ShowAntagIconsComponent>(_playerManager.LocalEntity))
        {
            ShowIcon(ProtoMan.Index(ent.Comp.StatusIcon), ref args);
            return;
        }

        if (_admin.HasFlag(AdminFlags.Admin) && _ghost is { IsGhost: true })
        {
            ShowIcon(ProtoMan.Index(ent.Comp.StatusIcon), ref args);
            return;
        }

        if (!HasComp<ThrallOwnerComponent>(ent))
            return;

        var localPlayer = _playerManager.LocalEntity;
        if (localPlayer == ent.Owner)
        {
            ShowIcon(ProtoMan.Index(ent.Comp.StatusIcon), ref args);
            return;
        }

        if (TryComp<ThrallComponent>(localPlayer, out var thrall) && thrall.VampireOwner == ent.Owner)
        {
            ShowIcon(ProtoMan.Index(ent.Comp.StatusIcon), ref args);
            return;
        }
    }

    private void GetThrallIcons(Entity<ThrallComponent> ent, ref GetStatusIconsEvent args)
    {
        if (HasComp<VampireComponent>(ent))
            return;

        if (HasComp<Content.Shared.Antag.ShowAntagIconsComponent>(_playerManager.LocalEntity))
        {
            ShowIcon(ProtoMan.Index(ent.Comp.StatusIcon), ref args);
            return;
        }

        if (_admin.HasFlag(AdminFlags.Admin) && _ghost is { IsGhost: true })
        {
            ShowIcon(ProtoMan.Index(ent.Comp.StatusIcon), ref args);
            return;
        }

        var localPlayer = _playerManager.LocalEntity;
        if (localPlayer == ent.Owner)
        {
            ShowIcon(ProtoMan.Index(ent.Comp.StatusIcon), ref args);
            return;
        }

        if (ent.Comp.VampireOwner == localPlayer)
        {
            ShowIcon(ProtoMan.Index(ent.Comp.StatusIcon), ref args);
            return;
        }

        if (TryComp<ThrallComponent>(localPlayer, out var localThrall)
            && localThrall.VampireOwner == ent.Comp.VampireOwner)
        {
            ShowIcon(ProtoMan.Index(ent.Comp.StatusIcon), ref args);
            return;
        }
    }

    private void ShowIcon(StatusIconPrototype icon, ref GetStatusIconsEvent args)
        => args.StatusIcons.Add(icon);

    private void OnUpdateAlert(Entity<VampireComponent> ent, ref UpdateAlertSpriteEvent args)
    {
        var view = args.SpriteViewEnt.Owner;

        if (args.Alert.ID == ent.Comp.BloodAlert)
        {
            SetCounterDigits(view, ent.Comp.Blood.Int());
            return;
        }

        if (args.Alert.ID == ent.Comp.VitaeAlert)
        {
            SetCounterDigits(view, ent.Comp.Vitae.Int());
            return;
        }

        if (args.Alert.ID != ent.Comp.VictimsAlert)
            return;

        var victims = Math.Clamp(ent.Comp.UniqueVictims, 0, 9);
        var required = Math.Clamp(ent.Comp.RequiredVictims, 0, 9);
        _sprite.LayerSetRsiState(view, VampireVisualLayers.Digit1, victims.ToString());
        _sprite.LayerSetRsiState(view, VampireVisualLayers.Digit2, required.ToString());
    }

    private void SetCounterDigits(EntityUid view, int value)
    {
        var clamped = Math.Clamp(value, 0, 9999);
        _sprite.LayerSetRsiState(view, VampireVisualLayers.Digit1, (clamped / 1000 % 10).ToString());
        _sprite.LayerSetRsiState(view, VampireVisualLayers.Digit2, (clamped / 100 % 10).ToString());
        _sprite.LayerSetRsiState(view, VampireVisualLayers.Digit3, (clamped / 10 % 10).ToString());
        _sprite.LayerSetRsiState(view, VampireVisualLayers.Digit4, (clamped % 10).ToString());
    }

    private void OnDiablerieStartup(Entity<VampireDiablerieComponent> ent, ref ComponentStartup args)
        => UpdateDiablerieAura(ent);

    private void OnDiablerieShutdown(Entity<VampireDiablerieComponent> ent, ref ComponentShutdown args)
        => RemoveDiablerieAura(ent);

    private void OnDiablerieStateUpdated(Entity<VampireDiablerieComponent> ent, ref AfterAutoHandleStateEvent args)
        => UpdateDiablerieAura(ent);

    private void UpdateDiablerieAura(Entity<VampireDiablerieComponent> ent)
    {
        if (!HasComp<SpriteComponent>(ent))
            return;

        if (_admin.HasFlag(AdminFlags.Admin) && _ghost is { IsGhost: true })
        {
            AddOrUpdateAuraLayer(ent);
            return;
        }

        var localPlayer = _playerManager.LocalEntity;
        var isLocalPlayer = localPlayer == ent.Owner;
        var isExaminerVampire = localPlayer != null && HasComp<VampireComponent>(localPlayer);
        var level = ent.Comp.DiablerieLevel;

        var canSeeAura = level >= 1 && isExaminerVampire || level >= 3;

        if (isLocalPlayer && level >= 1)
            canSeeAura = true;

        if (!canSeeAura)
        {
            RemoveDiablerieAura(ent);
            return;
        }

        AddOrUpdateAuraLayer(ent);
    }

    private void AddOrUpdateAuraLayer(Entity<VampireDiablerieComponent> ent)
    {
        if (!_sprite.LayerMapTryGet(ent.Owner, DiablerieKey.Aura, out var layer, true))
        {
            var layerData = new PrototypeLayerData
            {
                RsiPath = "/Textures/ADT/Vampire/Interface/Misc/vampire_aura.rsi",
                State = "diablerie_aura"
            };

            layer = _sprite.AddLayer(ent.Owner, layerData, null);
            _sprite.LayerMapSet(ent.Owner, DiablerieKey.Aura, layer);
        }

        _sprite.LayerSetVisible(ent.Owner, layer, true);
    }

    private void RemoveDiablerieAura(Entity<VampireDiablerieComponent> ent)
    {
        if (!HasComp<SpriteComponent>(ent))
            return;

        if (_sprite.LayerMapTryGet(ent.Owner, DiablerieKey.Aura, out var layer, true))
            _sprite.RemoveLayer(ent.Owner, layer);
    }

    private enum DiablerieKey
    {
        Aura
    }
}
