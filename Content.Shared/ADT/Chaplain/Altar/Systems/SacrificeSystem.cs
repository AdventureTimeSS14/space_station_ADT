// todo needs to be completely refactore

/// Updated Sacrifice System with guaranteed priority handling
using Content.Shared.ADT.Chaplain.Components;
using Content.Shared.ADT.Chaplain.Systems;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Coordinates.Helpers;
using Content.Shared.Interaction;
using Content.Shared.Storage;
using Content.Shared.Tag;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Materials;
using Content.Shared.Tools.Systems;
using System.Collections.Generic;
using Robust.Shared.GameObjects;
using Content.Shared.FixedPoint;
using System;
using Robust.Shared.Serialization.Manager.Attributes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom.Prototype;
using Robust.Shared.GameStates;
using Robust.Shared.Utility;
using System.Linq;

namespace Content.ADT.Shared.Chaplain.Sacrifice;

public sealed class SacrificeSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private INetManager _netManager = default!;
    [Dependency] private TagSystem _tagSystem = default!;
    [Dependency] private SharedChaplainSystem _chaplain = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private SharedToolSystem _toolSystem = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    private const string HolyWater = "Holywater";
    private const string BaseAltar = "AltarConvert";
    private const int HolyWaterCost = 5;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SacrificeComponent, InteractUsingEvent>(OnInteractUsing);
    }

    private void OnInteractUsing(EntityUid altar, SacrificeComponent component, InteractUsingEvent args)
    {
        if (args.Handled || _netManager.IsClient)
            return;

        if (IsConstructionTool(args.Used))
            return;

        if (TryHolyWaterConvert(altar, args.Used, args.User))
        {
            args.Handled = true;
            return;
        }

        if (!HasComp<ChaplainComponent>(args.User))
        {
            _popup.PopupEntity(Loc.GetString("altar-only-chaplain-altar-use"), args.User, args.User);
            return;
        }

        if (!TryComp<ChaplainComponent>(args.User, out var chaplainComp))
            return;

        var sacrificeOption = FindBestSacrificeOption(args.Used, component);
        if (sacrificeOption == null)
            return;

        if (TryComp<StackComponent>(args.Used, out var stack))
        {
            ProcessStackSacrifice(altar, args, sacrificeOption.Value, stack, chaplainComp);
        }
        else
        {
            ProcessSingleSacrifice(altar, args, sacrificeOption.Value, chaplainComp);
        }

        args.Handled = true;
    }

    /// <summary>
    /// ЛКМ контейнером с 5 унциями святой воді конвертирует алтарь назад в базовый
    /// </summary>
    private bool TryHolyWaterConvert(EntityUid altar, EntityUid used, EntityUid user)
    {
        if (!TryComp<ChaplainComponent>(user, out var chaplain)
            || !_solution.TryGetDrainableSolution(used, out var soln, out var solution)
            || solution.GetTotalPrototypeQuantity(HolyWater) < HolyWaterCost)
            return false;

        _solution.RemoveReagent(soln.Value, HolyWater, HolyWaterCost);

        var xform = Transform(altar);
        var newAltar = Spawn(BaseAltar, xform.Coordinates);
        Transform(newAltar).LocalRotation = xform.LocalRotation;

        _audio.PlayPvs(chaplain.HolyWaterSoundPath, newAltar);
        _popup.PopupEntity(Loc.GetString("altar-holy-water-convert"), newAltar, user);
        QueueDel(altar);
        return true;
    }

    private bool IsConstructionTool(EntityUid item)
    {
        return _toolSystem.HasQuality(item, "Wrenching");
    }

    private SacrificeOption? FindBestSacrificeOption(EntityUid item, SacrificeComponent component)
    {
        if (TryComp<StackComponent>(item, out var stack))
        {
            return FindBestStackSacrifice(item, stack.Count, component);
        }
        return FindBestSingleSacrifice(item, component);
    }

    private SacrificeOption? FindBestStackSacrifice(EntityUid item, int stackCount, SacrificeComponent component)
    {
        const int threshold = 1500;
        var majorGroup = new List<TransformationData>();
        var minorGroup = new List<TransformationData>();

        foreach (var transform in component.PossibleTransformations)
        {
            if (!MeetsRequirements(item, transform))
                continue;

            if (stackCount < transform.RequiredAmount)
                continue;

            if (transform.RequiredAmount >= threshold)
                majorGroup.Add(transform);
            else
                minorGroup.Add(transform);
        }

        List<TransformationData> applicable = majorGroup.Count > 0 ? majorGroup : minorGroup;
        if (applicable.Count == 0)
            return null;

        var bestTransform = applicable
            .OrderByDescending(t => t.Priority)
            .ThenByDescending(t => t.RequiredAmount)
            .First();

        int times = stackCount / bestTransform.RequiredAmount;
        return new SacrificeOption(bestTransform, times);
    }

    private SacrificeOption? FindBestSingleSacrifice(EntityUid item, SacrificeComponent component)
    {
        return component.PossibleTransformations
            .Where(t => MeetsRequirements(item, t))
            .OrderByDescending(t => t.Priority)
            .Select(t => (SacrificeOption?) new SacrificeOption(t, 1))
            .FirstOrDefault();
    }

    private bool MeetsRequirements(EntityUid item, TransformationData transform)
    {
        if (!string.IsNullOrEmpty(transform.RequiredTag) &&
            _tagSystem.HasTag(item, transform.RequiredTag))
        {
            return true;
        }

        if (!string.IsNullOrEmpty(transform.RequiredProto))
        {
            var meta = MetaData(item);
            if (meta.EntityPrototype?.ID == transform.RequiredProto)
            {
                return true;
            }
        }

        return false;
    }

    private void ProcessStackSacrifice(EntityUid altar, InteractUsingEvent args, SacrificeOption option, StackComponent stack, ChaplainComponent chaplainComp)
    {
        var transform = option.Transformation;
        FixedPoint2 totalCost = transform.PowerCost * option.Times;

        if (chaplainComp.Faith < totalCost)
        {
            _popup.PopupEntity(Loc.GetString("chaplain-not-enough-power"), args.User, args.User);
            return;
        }

        int itemsToRemove = transform.RequiredAmount * option.Times;
        if (stack.Count < itemsToRemove)
        {
            _popup.PopupEntity(Loc.GetString("chaplain-not-enough-items"), args.User, args.User);
            return;
        }

        // Исправление: частичное уменьшение стака
        _stack.SetCount(args.Used, stack.Count - itemsToRemove, stack);

        // Удаляем только если стак пуст
        if (stack.Count == 0)
        {
            QueueDel(args.Used);
        }

        _chaplain.ChangeFaith((args.User, chaplainComp), -totalCost);

        for (int i = 0; i < option.Times; i++)
        {
            ExecuteTransformation(altar, args, transform);
        }
    }

    private void ProcessSingleSacrifice(EntityUid altar, InteractUsingEvent args, SacrificeOption option, ChaplainComponent chaplainComp)
    {
        var transform = option.Transformation;

        if (chaplainComp.Faith < transform.PowerCost)
        {
            _popup.PopupEntity(Loc.GetString("chaplain-not-enough-power"), args.User, args.User);
            return;
        }

        _chaplain.ChangeFaith((args.User, chaplainComp), -transform.PowerCost);

        QueueDel(args.Used);
        ExecuteTransformation(altar, args, transform);
    }

    private void ExecuteTransformation(EntityUid altar, InteractUsingEvent args, TransformationData transform)
    {
        if (!string.IsNullOrEmpty(transform.EffectProto))
        {
            Spawn(transform.EffectProto, Transform(altar).Coordinates);
        }

        if (transform.SoundPath is not null)
        {
            _audio.PlayPvs(transform.SoundPath, altar, AudioParams.Default.WithVolume(-4f));
        }

        if (!string.IsNullOrEmpty(transform.ResultProto))
        {
            Spawn(transform.ResultProto, Transform(altar).Coordinates);
        }
    }

    private readonly struct SacrificeOption
    {
        public readonly TransformationData Transformation;
        public readonly int Times;

        public SacrificeOption(TransformationData transformation, int times)
        {
            Transformation = transformation;
            Times = times;
        }
    }
}
