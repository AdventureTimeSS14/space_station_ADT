using Content.Shared.Atmos;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Clumsy.Components;
using Content.Shared.Fluids;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Components;
using Content.Shared.NameModifier.EntitySystems;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Random.Helpers;
using Content.Shared.StatusEffectNew;
using Content.Shared.Temperature;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.FlamingDrinks;

public abstract class SharedADTFlamingDrinkSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private NameModifierSystem _nameModifier = default!;
    [Dependency] private ReactiveSystem _reactive = default!;
    [Dependency] private SharedPointLightSystem _light = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedPuddleSystem _puddle = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTFlamingDrinkComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<ADTFlamingDrinkComponent, UseInHandEvent>(OnUseInHand, before: [typeof(IngestionSystem)]);
        SubscribeLocalEvent<ADTFlamingDrinkComponent, AfterInteractEvent>(OnAfterInteract, before: [typeof(IngestionSystem)]);
        SubscribeLocalEvent<ADTFlamingDrinkComponent, SolutionChangedEvent>(OnSolutionChanged);
        SubscribeLocalEvent<ADTFlamingDrinkComponent, TileFireEvent>(OnTileFire);
        SubscribeLocalEvent<ADTFlamingDrinkComponent, IsHotEvent>(OnIsHot);
        SubscribeLocalEvent<ADTFlamingDrinkComponent, RefreshNameModifiersEvent>(OnRefreshName);
    }

    private void OnInteractUsing(Entity<ADTFlamingDrinkComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.Lit)
            return;

        var isHot = new IsHotEvent();
        RaiseLocalEvent(args.Used, isHot);

        if (isHot.IsHot)
            args.Handled = TryLight(ent);
    }

    private void OnUseInHand(Entity<ADTFlamingDrinkComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !ent.Comp.Lit)
            return;

        args.Handled = true;

        if (TryClumsySpill(ent, args.User))
            return;

        SetLit(ent, false);
        _popup.PopupEntity(
            Loc.GetString("adt-flaming-drink-cover-self"),
            Loc.GetString("adt-flaming-drink-cover-others", ("user", Identity.Entity(args.User, EntityManager))),
            args.User,
            args.User);
    }

    private void OnAfterInteract(Entity<ADTFlamingDrinkComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || !ent.Comp.Lit || !HasComp<MobStateComponent>(args.Target))
            return;

        args.Handled = TryClumsySpill(ent, args.User);
    }

    private void OnSolutionChanged(Entity<ADTFlamingDrinkComponent> ent, ref SolutionChangedEvent args)
    {
        if (_timing.ApplyingState || !ent.Comp.Lit || CanBurn(ent))
            return;

        SetLit(ent, false);
        _popup.PopupEntity(Loc.GetString("adt-flaming-drink-out"), ent);
    }

    private void OnTileFire(Entity<ADTFlamingDrinkComponent> ent, ref TileFireEvent args)
    {
        TryLight(ent);
    }

    private void OnIsHot(Entity<ADTFlamingDrinkComponent> ent, ref IsHotEvent args)
    {
        args.IsHot |= ent.Comp.Lit;
    }

    private void OnRefreshName(Entity<ADTFlamingDrinkComponent> ent, ref RefreshNameModifiersEvent args)
    {
        if (ent.Comp.Lit)
            args.AddModifier("adt-flaming-drink-name");
    }

    public bool TryLight(Entity<ADTFlamingDrinkComponent> ent)
    {
        if (ent.Comp.Lit || !CanBurn(ent))
            return false;

        SetLit(ent, true);
        _popup.PopupEntity(Loc.GetString("adt-flaming-drink-lit"), ent);
        return true;
    }

    private bool CanBurn(Entity<ADTFlamingDrinkComponent> ent)
    {
        if (!_solution.TryGetSolution(ent.Owner, ent.Comp.Solution, out _, out var solution) || solution.Volume < ent.Comp.MinVolume)
            return false;

        return GetAlcohol(ent.Comp, solution) >= solution.Volume.Float() * ent.Comp.MinStrength;
    }

    private float GetAlcohol(ADTFlamingDrinkComponent drink, Solution solution)
    {
        var alcohol = 0f;
        foreach (var (reagent, quantity) in solution.Contents)
        {
            if (reagent.Prototype == drink.Alcohol)
            {
                alcohol += quantity.Float();
                continue;
            }

            if (!ProtoMan.TryIndex(reagent.Prototype, out var proto) || proto.Metabolisms is not { } metabolisms)
                continue;

            if (!metabolisms.Metabolisms.TryGetValue(drink.AlcoholStage, out var stage) || stage.Metabolites is not { } metabolites)
                continue;

            if (metabolites.TryGetValue(drink.Alcohol, out var ratio))
                alcohol += quantity.Float() * ratio.Float();
        }

        return alcohol;
    }

    private bool TryClumsySpill(Entity<ADTFlamingDrinkComponent> ent, EntityUid user)
    {
        if (!_statusEffects.HasEffectComp<ClumsyGunStatusEffectComponent>(user))
            return false;

        if (!SharedRandomExtensions.PredictedProb(_timing, ent.Comp.ClumsySpillChance, GetNetEntity(ent), GetNetEntity(user)))
            return false;

        SetLit(ent, false);
        _popup.PopupEntity(
            Loc.GetString("adt-flaming-drink-spill-self"),
            Loc.GetString("adt-flaming-drink-spill-others", ("user", Identity.Entity(user, EntityManager))),
            user,
            user,
            PopupType.MediumCaution);

        if (_net.IsClient || !_solution.TryGetSolution(ent.Owner, ent.Comp.Solution, out var soln, out var solution))
            return true;

        var spilled = _solution.SplitSolution(soln.Value, solution.Volume);
        _reactive.DoEntityReaction(user, spilled, ReactionMethod.Touch);
        _puddle.TrySpillAt(user, spilled, out _);
        IgniteUser(ent, user);
        return true;
    }

    private void SetLit(Entity<ADTFlamingDrinkComponent> ent, bool lit)
    {
        ent.Comp.Lit = lit;
        Dirty(ent);
        UpdateFlame(ent);

        if (_net.IsClient)
            return;

        _nameModifier.RefreshNameModifiers(ent.Owner);

        var light = _light.EnsureLight(ent);
        _light.SetColor(ent, ent.Comp.LightColor, light);
        _light.SetRadius(ent, ent.Comp.LightRadius, light);
        _light.SetEnergy(ent, ent.Comp.LightEnergy, light);
        _light.SetCastShadows(ent, false, light);
        _light.SetEnabled(ent, lit, light);
    }

    protected virtual void UpdateFlame(Entity<ADTFlamingDrinkComponent> ent)
    {
    }

    protected virtual void IgniteUser(Entity<ADTFlamingDrinkComponent> ent, EntityUid user)
    {
    }
}
