using Content.Client.ADT.Clothing;
using Content.Client.ADT.DisplacementMap;
using Content.Client.GhostTypes;
using Content.Client.Items.Systems;
using Content.Shared.ADT.Paint;
using Content.Shared.Clothing;
using Content.Shared.Hands;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using static Robust.Client.GameObjects.SpriteComponent;

namespace Content.Client.ADT.Paint
{
    public sealed class PaintedVisualizerSystem : VisualizerSystem<ColorPaintedComponent>
    {
        [Dependency] private ItemSystem _item = default!;

        private readonly Dictionary<EntityUid, Dictionary<Layer, PaintedLayer>> _paintedLayers = new();

        private readonly record struct PaintedLayer(
            Color OriginalColor,
            Color AppliedColor,
            ShaderInstance? AppliedShader);

        public override void Initialize()
        {
            base.Initialize();

            SubscribeLocalEvent<ColorPaintedComponent, AfterAutoHandleStateEvent>(OnAfterHandleState);
            SubscribeLocalEvent<ColorPaintedComponent, HeldVisualsUpdatedEvent>(OnHeldVisualsUpdated,
                after: [typeof(ADTOversizedSpriteSystem)]);
            SubscribeLocalEvent<ColorPaintedComponent, ComponentShutdown>(OnShutdown);
            SubscribeLocalEvent<ColorPaintedComponent, EquipmentVisualsUpdatedEvent>(OnEquipmentVisualsUpdated,
                after: [typeof(ADTOversizedSpriteSystem), typeof(GhostBodyVisualsSystem)]);
        }

        protected override void OnAppearanceChange(EntityUid uid, ColorPaintedComponent component, ref AppearanceChangeEvent args)
        {
            if (args.Sprite != null)
                UpdatePaint(uid, component, args.Sprite);
        }

        private void OnAfterHandleState(Entity<ColorPaintedComponent> ent, ref AfterAutoHandleStateEvent args)
        {
            // Repainting does not change the Painted flag.
            if (TryComp(ent, out SpriteComponent? sprite))
                UpdatePaint(ent, ent.Comp, sprite);

            _item.VisualsChanged(ent);
        }

        internal void RefreshPaintAfterSpriteChange(EntityUid uid)
        {
            if (!TryComp(uid, out ColorPaintedComponent? paint) ||
                !TryComp(uid, out SpriteComponent? sprite))
                return;

            UpdatePaint(uid, paint, sprite);
            _item.VisualsChanged(uid);
        }

        private void UpdatePaint(EntityUid uid, ColorPaintedComponent component, SpriteComponent sprite)
        {
            if (!AppearanceSystem.TryGetData<bool>(uid, PaintVisuals.Painted, out var painted) || !painted)
                return;

            var shader = ProtoMan.Index<ShaderPrototype>(component.ShaderName).Instance();
            if (!_paintedLayers.TryGetValue(uid, out var originals))
            {
                _paintedLayers[uid] = originals = new();
            }
            else
            {
                var currentLayers = new HashSet<Layer>(sprite.LayerData);
                foreach (var layer in originals.Keys)
                {
                    if (!currentLayers.Contains(layer))
                        originals.Remove(layer);
                }
            }

            foreach (var layer in sprite.LayerData)
            {
                if (layer.CopyToShaderParameters != null)
                    continue;

                var hasPaintColor = originals.TryGetValue(layer, out var original)
                    && layer.Color == original.AppliedColor;
                var canSetShader = layer.ShaderPrototype == null
                    && (layer.Shader == null || layer.Shader == original.AppliedShader);

                if (!canSetShader && !HasStandardLightingShader(layer))
                {
                    if (!hasPaintColor)
                        originals.Remove(layer);

                    continue;
                }

                if (canSetShader)
                    layer.Shader = shader;

                var originalColor = hasPaintColor ? original.OriginalColor : layer.Color;
                originals[layer] = new PaintedLayer(originalColor, component.Color, canSetShader ? shader : null);
                SpriteSystem.LayerSetColor(layer, component.Color);
            }
        }

        // Reflective sprites use both shaders on the same texture to control emission.
        private static bool HasStandardLightingShader(Layer layer)
        {
            return layer.ShaderPrototype == SpriteSystem.UnshadedId || layer.ShaderPrototype?.Id == "shaded";
        }

        private void OnHeldVisualsUpdated(EntityUid uid, ColorPaintedComponent component, HeldVisualsUpdatedEvent args)
        {
            PaintRevealedLayers(args.User, component, args.RevealedLayers);
        }

        private void OnEquipmentVisualsUpdated(EntityUid uid, ColorPaintedComponent component, EquipmentVisualsUpdatedEvent args)
        {
            PaintRevealedLayers(args.Equipee, component, args.RevealedLayers);
        }

        private void PaintRevealedLayers(EntityUid wearer, ColorPaintedComponent component, HashSet<string> revealedLayers)
        {
            if (component.LifeStage >= ComponentLifeStage.Stopping ||
                revealedLayers.Count == 0 || !TryComp(wearer, out SpriteComponent? sprite))
                return;

            foreach (var revealed in revealedLayers)
            {
                if (DisplacementMapHelper.IsDisplacementKey(revealed) ||
                    !SpriteSystem.LayerMapTryGet((wearer, sprite), revealed, out var index, false))
                    continue;

                var layer = sprite.LayerData[index];
                if (layer.CopyToShaderParameters != null)
                    continue;

                string? shader = component.ShaderName;
                if (revealedLayers.Contains($"{revealed}-displacement"))
                {
                    shader = (component.ShaderName, layer.ShaderPrototype?.Id) switch
                    {
                        ("Greyscale", "DisplacedDraw") => "ADTDisplacedGreyscale",
                        ("Greyscale", "DisplacedDrawUnshaded") => "ADTDisplacedGreyscaleUnshaded",
                        _ => null,
                    };
                }
                else if (HasStandardLightingShader(layer))
                {
                    shader = null;
                }

                if (shader != null)
                    sprite.LayerSetShader(index, shader);

                SpriteSystem.LayerSetColor(layer, component.Color);
            }
        }

        private void OnShutdown(EntityUid uid, ColorPaintedComponent component, ref ComponentShutdown args)
        {
            _paintedLayers.Remove(uid, out var originals);

            if (Terminating(uid))
                return;

            if (originals != null && TryComp(uid, out SpriteComponent? sprite))
            {
                foreach (var layer in sprite.LayerData)
                {
                    if (!originals.TryGetValue(layer, out var original))
                        continue;

                    if (original.AppliedShader != null && layer.ShaderPrototype == null &&
                        layer.Shader == original.AppliedShader)
                        layer.Shader = null;

                    if (layer.Color == original.AppliedColor)
                        SpriteSystem.LayerSetColor(layer, original.OriginalColor);
                }
            }

            _item.VisualsChanged(uid);
        }
    }
}
