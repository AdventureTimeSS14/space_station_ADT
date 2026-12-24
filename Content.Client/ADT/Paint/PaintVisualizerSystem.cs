using Robust.Client.GameObjects;
using static Robust.Client.GameObjects.SpriteComponent;
using Content.Client.ADT.Clothing;
using Content.Client.ADT.DisplacementMap;
using Content.Client.GhostTypes;
using Content.Client.Items.Systems;
using Content.Shared.Clothing;
using Content.Shared.Hands;
using Content.Shared.ADT.Paint;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.GameStates;

namespace Content.Client.ADT.Paint
{
    public sealed class PaintedVisualizerSystem : VisualizerSystem<ColorPaintedComponent>
    {
        /// <summary>
        /// Visualizer for Paint which applies a shader and colors the entity.
        /// </summary>

        [Dependency] private SharedAppearanceSystem _appearance = default!;
        [Dependency] private IPrototypeManager _protoMan = default!;

        [Dependency] private ItemSystem _item = default!;

        // Store the pre-paint color of each layer, not the color of the entire sprite.
        private readonly Dictionary<EntityUid, Dictionary<Layer, (Color Color, ShaderInstance Shader)>> _paintedLayers = new();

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
            // The appearance flag does not change when applying another color.
            if (TryComp(ent, out SpriteComponent? sprite))
                UpdatePaint(ent, ent.Comp, sprite);

            _item.VisualsChanged(ent);
        }

        internal void RefreshPaintAfterSpriteChange(EntityUid uid)
        {
            if (!TryComp(uid, out ColorPaintedComponent? paint) ||
                !TryComp(uid, out SpriteComponent? sprite))
                return;

            // Replacing sprite layers invalidates the saved colors of the old layers.
            if (_paintedLayers.TryGetValue(uid, out var originals))
            {
                var currentLayers = new HashSet<ISpriteLayer>(sprite.AllLayers);
                foreach (var layer in originals.Keys)
                {
                    if (!currentLayers.Contains(layer))
                        originals.Remove(layer);
                }
            }

            UpdatePaint(uid, paint, sprite);
            _item.VisualsChanged(uid);
        }

        private void UpdatePaint(EntityUid uid, ColorPaintedComponent component, SpriteComponent sprite)
        {
            if (!_appearance.TryGetData<bool>(uid, PaintVisuals.Painted, out var painted) || !painted)
                return;

            var shader = _protoMan.Index<ShaderPrototype>(component.ShaderName).Instance();
            if (!_paintedLayers.TryGetValue(uid, out var originals))
                _paintedLayers[uid] = originals = new();

            foreach (var spriteLayer in sprite.AllLayers)
            {
                if (spriteLayer is not Layer layer)
                    continue;

                if (originals.TryGetValue(layer, out var original) && layer.Shader == original.Shader &&
                    layer.ShaderPrototype == null)
                {
                    // Repainting must not overwrite the original color.
                    originals[layer] = (original.Color, shader);
                }
                else if (layer.Shader == null && layer.ShaderPrototype == null)
                {
                    originals[layer] = (layer.Color, shader);
                }
                else
                {
                    // Preserve existing shaders, including the optimized unshaded shader.
                    continue;
                }

                layer.Shader = shader;
                layer.Color = component.Color;
            }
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
                    !sprite.LayerMapTryGet(revealed, out var index) || sprite[index] is not Layer layer ||
                    layer.CopyToShaderParameters != null)
                    continue;

                string? shader = component.ShaderName;
                if (revealedLayers.Contains($"{revealed}-displacement"))
                {
                    // Keep displacement active while applying the normal greyscale paint effect.
                    // For other shaders, preserve the existing displacement shader and only tint the layer.
                    shader = (component.ShaderName, layer.ShaderPrototype?.Id) switch
                    {
                        ("Greyscale", "DisplacedDraw") => "ADTDisplacedGreyscale",
                        ("Greyscale", "DisplacedDrawUnshaded") => "ADTDisplacedGreyscaleUnshaded",
                        _ => null,
                    };
                }

                if (shader != null)
                    sprite.LayerSetShader(index, shader);

                sprite.LayerSetColor(index, component.Color);
            }
        }

        private void OnShutdown(EntityUid uid, ColorPaintedComponent component, ref ComponentShutdown args)
        {
            _paintedLayers.Remove(uid, out var originals);

            if (Terminating(uid))
                return;

            if (originals != null && TryComp(uid, out SpriteComponent? sprite))
            {
                foreach (var spriteLayer in sprite.AllLayers)
                {
                    if (spriteLayer is not Layer layer || !originals.TryGetValue(layer, out var original) ||
                        layer.Shader != original.Shader || layer.ShaderPrototype != null)
                        continue;

                    layer.Shader = null;
                    layer.Color = original.Color;
                }
            }

            _item.VisualsChanged(uid);
        }
    }
}
