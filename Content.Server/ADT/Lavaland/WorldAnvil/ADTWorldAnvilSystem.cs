using Content.Shared.ADT.Lavaland.WorldAnvil;
using Content.Shared.ADT.Mining.Components;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;

namespace Content.Server.ADT.Lavaland.WorldAnvil;

public sealed class ADTWorldAnvilSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPointLightSystem _light = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private const float PartRange = 1.5f;

    private readonly HashSet<EntityUid> _nearby = new();
    private readonly List<(EntityUid Uid, ADTWorldAnvilPart Part)> _parts = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTWorldAnvilComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ADTWorldAnvilComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<ADTWorldAnvilComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<ADTWorldAnvilComponent, ADTWorldAnvilForgeDoAfterEvent>(OnForgeDoAfter);
    }

    private void OnMapInit(Entity<ADTWorldAnvilComponent> anvil, ref MapInitEvent args)
    {
        UpdateVisuals(anvil);
    }

    private void OnExamined(Entity<ADTWorldAnvilComponent> anvil, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("adt-world-anvil-examine-charges", ("charges", anvil.Comp.Charges)));
    }

    private void OnInteractUsing(Entity<ADTWorldAnvilComponent> anvil, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (TryAddFuel(anvil, args.Used, args.User))
        {
            args.Handled = true;
            return;
        }

        args.Handled = TryStartForging(anvil, args.Used, args.User);
    }

    private bool TryAddFuel(Entity<ADTWorldAnvilComponent> anvil, EntityUid used, EntityUid user)
    {
        foreach (var fuel in anvil.Comp.Fuels)
        {
            if (!_whitelist.IsValid(fuel.Whitelist, used))
                continue;

            if (IsBusy(anvil, user))
                return true;

            anvil.Comp.Charges += GetFuelCharges(used, fuel.Charges);
            QueueDel(used);
            UpdateVisuals(anvil);

            _popup.PopupEntity(
                Loc.GetString("adt-world-anvil-heated", ("charges", anvil.Comp.Charges)),
                anvil,
                user);

            return true;
        }

        return false;
    }

    private int GetFuelCharges(EntityUid used, int fallback)
    {
        if (!TryComp<ADTGibtoniteOreComponent>(used, out var gibtonite))
            return fallback;

        return gibtonite.Quality switch
        {
            ADTGibtoniteQuality.High => 3,
            ADTGibtoniteQuality.Medium => 2,
            _ => 1,
        };
    }

    private bool TryStartForging(Entity<ADTWorldAnvilComponent> anvil, EntityUid used, EntityUid user)
    {
        for (var i = 0; i < anvil.Comp.Recipes.Count; i++)
        {
            var recipe = anvil.Comp.Recipes[i];

            if (!_whitelist.IsValid(recipe.Whitelist, used))
                continue;

            if (IsBusy(anvil, user))
                return true;

            if (anvil.Comp.Charges <= 0 || anvil.Comp.Charges < recipe.Cost)
            {
                _popup.PopupEntity(GetColdMessage(anvil, recipe), anvil, user);
                return true;
            }

            if (!TryFindParts(anvil, recipe, used, out var missing))
            {
                _popup.PopupEntity(Loc.GetString(missing), anvil, user);
                return true;
            }

            var doAfter = new DoAfterArgs(EntityManager,
                user,
                recipe.Delay,
                new ADTWorldAnvilForgeDoAfterEvent(i),
                anvil,
                target: anvil)
            {
                BreakOnMove = true,
            };

            if (!_doAfter.TryStartDoAfter(doAfter))
                return true;

            _hands.TryDrop(user, used, Transform(anvil).Coordinates);

            anvil.Comp.Forging = used;
            _audio.PlayPvs(recipe.StartSound ?? anvil.Comp.ForgeStartSound, anvil);

            return true;
        }

        return false;
    }

    private void OnForgeDoAfter(Entity<ADTWorldAnvilComponent> anvil, ref ADTWorldAnvilForgeDoAfterEvent args)
    {
        var forging = anvil.Comp.Forging;
        anvil.Comp.Forging = null;

        if (args.Handled || args.Cancelled)
            return;

        if (forging is not { } used || TerminatingOrDeleted(used))
            return;

        if (args.RecipeIndex < 0 || args.RecipeIndex >= anvil.Comp.Recipes.Count)
            return;

        if (!_transform.GetMapCoordinates(anvil.Owner).InRange(_transform.GetMapCoordinates(used), 1f))
        {
            _popup.PopupEntity(Loc.GetString("adt-world-anvil-workpiece-gone"), anvil, args.User);
            return;
        }

        var recipe = anvil.Comp.Recipes[args.RecipeIndex];

        if (anvil.Comp.Charges < recipe.Cost)
        {
            _popup.PopupEntity(GetColdMessage(anvil, recipe), anvil, args.User);
            return;
        }

        if (!TryFindParts(anvil, recipe, used, out var missing))
        {
            _popup.PopupEntity(Loc.GetString(missing), anvil, args.User);
            return;
        }

        anvil.Comp.Charges -= recipe.Cost;
        QueueDel(used);
        ConsumeParts();
        Spawn(recipe.Result, Transform(anvil).Coordinates);

        _audio.PlayPvs(anvil.Comp.ForgeEndSound, anvil);
        _popup.PopupEntity(Loc.GetString(recipe.Message), anvil, args.User);

        UpdateVisuals(anvil);

        if (anvil.Comp.Charges <= 0)
            _popup.PopupEntity(Loc.GetString("adt-world-anvil-cooled"), anvil);

        args.Handled = true;
    }

    private string GetColdMessage(Entity<ADTWorldAnvilComponent> anvil, ADTWorldAnvilRecipe recipe)
    {
        return recipe.Cost > 1
            ? Loc.GetString("adt-world-anvil-too-cold-cost", ("cost", recipe.Cost), ("charges", anvil.Comp.Charges))
            : Loc.GetString("adt-world-anvil-too-cold");
    }

    private bool TryFindParts(Entity<ADTWorldAnvilComponent> anvil, ADTWorldAnvilRecipe recipe, EntityUid used, out LocId missing)
    {
        missing = default;
        _parts.Clear();

        if (recipe.Parts.Count == 0)
            return true;

        _nearby.Clear();
        _lookup.GetEntitiesInRange(Transform(anvil).Coordinates, PartRange, _nearby, LookupFlags.Uncontained);
        _nearby.Remove(used);

        foreach (var part in recipe.Parts)
        {
            EntityUid? found = null;

            foreach (var candidate in _nearby)
            {
                if (!_whitelist.IsValid(part.Whitelist, candidate))
                    continue;

                found = candidate;
                break;
            }

            if (found is not { } uid)
            {
                missing = part.MissingMessage;
                return false;
            }

            _nearby.Remove(uid);
            _parts.Add((uid, part));
        }

        return true;
    }

    private void ConsumeParts()
    {
        foreach (var (uid, part) in _parts)
        {
            foreach (var id in part.EmptyContainers)
            {
                if (_container.TryGetContainer(uid, id, out var container))
                    _container.EmptyContainer(container, true);
            }

            QueueDel(uid);
        }

        _parts.Clear();
    }

    private bool IsBusy(Entity<ADTWorldAnvilComponent> anvil, EntityUid user)
    {
        if (anvil.Comp.Forging is not { } forging || TerminatingOrDeleted(forging))
        {
            anvil.Comp.Forging = null;
            return false;
        }

        _popup.PopupEntity(Loc.GetString("adt-world-anvil-busy"), anvil, user);
        return true;
    }

    private void UpdateVisuals(Entity<ADTWorldAnvilComponent> anvil)
    {
        var heated = anvil.Comp.Charges > 0;

        _appearance.SetData(anvil, ADTWorldAnvilVisuals.Heated, heated);

        if (_light.TryGetLight(anvil, out var light))
            _light.SetEnabled(anvil, heated, light);
    }
}
