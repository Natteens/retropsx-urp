# RetroPSX-URP

RetroPSX-URP is a PSX-style rendering toolkit for Unity 6 URP. It adds an aspect-aware pixel grid, low-precision material features, fog, volumetric lighting, color processing, and an optional CRT pass through a RenderGraph renderer feature.

It is intended for games, not cycle-accurate hardware emulation.

## Features

- Native, internal-height, fixed, and resolution-scale raster modes
- Full-viewport output at 16:9, ultrawide, and arbitrary camera sizes
- Integer screen-space vertex snapping and affine texture interpolation
- Vertex colors, vertex lighting, point sampling, RGB precision, and ordered dithering
- Opt-in RGB and luminance posterization, reusable palettes, and palette-aware dithering
- Distance color, distance modulation, and stepped distance fog
- Reduced-resolution volumetric fog with directional, point, and spot lights
- Optional projected volumetric patterns, CRT treatment, and debug views
- RenderGraph resources scoped to each camera

## Requirements

- Unity 6000.6 or newer
- Universal Render Pipeline 17.6.0 or newer

## Installation

Add the repository URL in Package Manager, or add it to `Packages/manifest.json`:

```json
"com.natteens.retropsxurp": "https://github.com/Natteens/retropsx-urp.git"
```

You can also embed the package or use a local package reference while developing it.

## Setup

Open **Window > Retro PSX Editor**. The **Setup** view checks the project and fixes each problem in one click: it creates or nests the pipeline profile, adds `RetroPSXRendererFeature` to the default Universal Renderer or points it at the selected profile, creates the `Atmosphere` layer and includes it in the volumetric light layers, and turns off Unity fog when RetroPSX fog would apply on top of it.

To set it up by hand:

1. Add `RetroPSXRendererFeature` to the Universal Renderer used by the camera.
2. Choose **Assets > Create > RetroPSX > Complete Pipeline Profile** and assign the new root profile to the feature.
3. Adjust the raster, geometry, color, lighting, fog, volumetric, display, texture, UI, and debug sub-profiles.

### Retro PSX Editor

- **Setup:** the project checklist above.
- **Effects:** the switches used most (pipeline, Scene View preview, fog mode, 3D fog, volumetrics, dither, palette, vertex precision, affine textures, CRT with Scanlines, Phosphor Mask, Curvature and Vignette, and the **Scanlines Only** and **Full CRT** presets) and a count of the Smoke Volumes in the open scenes.
- **Profiles:** every sub-profile, edited in place with its own Inspector.
- **Palettes:** every palette in the project with a swatch strip; **Use** maps the final image to it.
- **Create:** a Volumetric Light, Ground Mist, Smoke Plume, Smoke Emitter, or Smoke Disturber at the Scene View pivot, on the `Atmosphere` layer where it applies. Undo removes it.

Game code drives Retro PSX at runtime through `RetroPSXRuntime`: master switches (`CRT`, `Scanlines`, `PhosphorMask`, `Curvature`, `Vignette`, `Dither`, `Quantize`) and `RetroPSXRuntime.Profile`, an in-memory copy of the active pipeline profile whose every setting can be written. Saved profiles are never modified; `Reset()` goes back to them.

Edits made in the window or in any Inspector repaint the Scene and Game views at once, without moving the mouse, and restart the fog simulation so the change is visible immediately. **Animate Scene View** keeps the Scene View drawing every frame so fog and lights move while you edit.

Normal URP materials continue to render normally. Low-resolution presentation, final-image color processing, volumetrics, display effects, and frame-resource debug views do not require a RetroPSX shader.

Add the feature to every Renderer Data that should render RetroPSX. Scene View uses the URP asset's default renderer, so the usual setup is to make the RetroPSX-capable Renderer Data the default and let game cameras inherit it. Cameras that intentionally select another renderer need the feature there as well, using the same pipeline profile.

**Scene View Preview** defaults to **World Effects**. It keeps the editor viewport at native resolution while previewing integrated materials, fog, and volumetrics. **Off** leaves Scene View as ordinary URP, while **Full Pipeline** also previews the low-resolution presentation, final color treatment, and display pass.

Base game cameras targeting a RenderTexture run the same pipeline as screen cameras, including canonical resolve, presentation, and display effects. The target keeps its configured output size; the Raster profile controls the internal pixel grid. Alpha is preserved when URP enables alpha output. CRT filtering is alpha-aware on transparent targets, so invisible texels do not bleed into composited silhouette edges. For transparent inventory previews, use an RGBA target and a transparent camera clear color; if URP post-processing is enabled, also enable **Alpha Processing** on the URP asset.

## Profiles

The root pipeline profile holds its raster, geometry, color, lighting, fog, volumetrics, display, texture, UI, and debug sub-profiles as sub-assets of a single file, so one asset moves, duplicates, and versions as a unit. Profiles own configuration only; per-camera textures are transient RenderGraph resources.

The profile command creates one asset with neutral defaults. The package does not ship artistic preset assets.

Profiles made by older versions link separate files. The pipeline Inspector and the **Setup** view offer **Nest Sub-Profiles…**: it copies every linked sub-profile into the pipeline asset with its values and relinks it, then offers to move the old files to the trash. Files that another pipeline profile still uses are kept.

### Artistic color

In the Color profile, **Material Precision** controls the existing PSX material shader quantization. **Final Image Precision** optionally applies the legacy channel bits to the whole frame. **Posterization** and **Palette Mapping** are independent, opt-in final-image effects that also work on ordinary URP materials.

- **RGB** quantizes each sRGB channel to 2–64 levels at full strength. Four levels give up to 64 RGB combinations.
- **Luminance** quantizes brightness into the chosen number of bands and retains hue as far as the display gamut allows.
- **Palette Mapping** assigns reusable sRGB swatches. At 100% strength, visible pixels leaving the stage use only palette colors. Partial strength blends with the incoming color. Dither distributes pixels between two palette entries on the internal pixel grid.

Create a palette from **Assets > Create > RetroPSX > Profiles > Palette**, then assign it under **Palette Mapping**. Edit swatches or hex values directly, or preview an import before replacing or appending colors. PNG import scans unique RGB values from left to right and top to bottom, skipping fully transparent pixels. HEX import accepts one `RRGGBB` or `#RRGGBB` per line. Imports keep the first occurrence of each color and report palettes above the 64-color limit.

Dither patterns are ordered thresholds tiled on the internal pixel grid: Bayer 4×4 repeats every 4×4 internal pixels. **Blue Noise** uses the built-in 64×64 blue-noise texture unless you assign your own; **Custom** needs a threshold texture (red channel, sRGB off, Point filtering) and is skipped without one. Final Image Precision tiles texture patterns the same way. Only the last active artistic stage dithers: while Palette Mapping runs, Posterize dither is kept but not applied. Partial strength mixes with the incoming color, HDR values included, so effects fade in continuously from 0.

The palette **Create** menu offers example palettes (Olive, Indigo, Rust, Green, Grayscale). For an olive look, try **RGB555** material precision, **Luminance** at six levels, and a full-strength palette of `101413 242D2B 414C43 68745D A5A184 D6CBB0` with **Bayer 4×4** at 0.65 dither strength.

Final-image precision, posterization, and palette mapping run in that order after atmosphere and before presentation, CRT, Native UI, and URP post-processing. Those later stages can change the displayed colors. **Full Pipeline** previews artistic color in Scene View. RGBA targets keep their alpha, and fully transparent texels skip artistic processing.

## Materials

`RetroPSX/Lit` is URP Lit with optional PS1 vertex jitter and color grading (exposure, saturation, HDR tint, posterize): everything URP Lit does, lighting included, plus the wobble. `RetroPSX/Unlit` is the ready-made unlit shader for affine textures, vertex precision, vertex color modulation, material dithering, or material fog with minimal setup.

Custom shaders can include the public material library and opt into individual helpers:

```hlsl
#include "Packages/com.natteens.retropsxurp/Runtime/Shaders/Includes/RetroPSXMaterial.hlsl"

positionCS = RetroPSX_ApplyVertexPrecision(positionCS, positionWS, _GeometryStrength);
float2 uv = RetroPSX_GetAffineUV(perspectiveUV, affineUV, _AffineStrength);
color = RetroPSX_ApplyColorPrecision(color, ditherMode, ditherStrength, pixel);
color = RetroPSX_ApplyFog(color, RetroPSX_GetFogFactor(positionWS), _FogStrength);
```

These functions also have `_float` entry points for Shader Graph Custom Function nodes in File mode. Shader Graph is not a package dependency.

Material color processing and final-image color processing are separate. Final-image processing is off by default, so integrated materials are not quantized twice unless both paths are deliberately enabled.

## UI Toolkit

Screen-space UI Toolkit panels remain normal, native-resolution Unity UI. World-space panels can be marked with `RetroPSXUI`:

- **Native** (the default) is drawn after RetroPSX presentation, so text and controls stay sharp and skip final RGB processing, dithering, and CRT. It still depth-tests against opaque world geometry.
- **Retro** stays in the ordinary world render and is deliberately included in the RetroPSX raster and display treatment.

For Native world-space UI, choose a free project layer in `RetroUIProfile`, exclude it from the Universal Renderer prepass, opaque, and transparent layer masks, and do not put ordinary scene renderers on that layer. The package leaves this unconfigured instead of claiming a user layer. `RetroPSXUI` temporarily applies the chosen layer in Native mode and restores the object's original layer in Retro mode or when disabled. The runtime marker does not depend on a specific UI Toolkit renderer type. The development path was validated with `PanelRenderer`.

## Volumetrics & 3D Fog

`RetroPSXAtmospherePass` runs in HDR at `BeforeRenderingPostProcessing`, after opaques, transparents and transparent-queue decals, and before the canonical resolve, so decals receive fog and quantization and dithering happen once on the final composed frame. Ray offsets are static (no temporal cycling), so the atmosphere never flickers without TAA:

- **3D Fog (`RetroFogSimulation` + `RetroPSXFog3D.compute`):** a stateless `64×32×64` density field around the camera with height falloff, a wind-driven swell and rolling banks. It has no holes and no history, fades in cleanly near the camera, and can be quantized into clean `Density Bands`, off by default.
- **Smoke (`RetroSmokeVolume`, `RetroSmokeEmitter`, `RetroSmokeDisturber`):** compute fluid volumes. `Ground Mist` runs a `64²`/`128²` layer and `Plume` a `32³`/`48³` grid with buoyancy and vorticity confinement; both use semi-Lagrangian advection, a 16-iteration warm-started Jacobi pressure solve and a soft ambient refill, ticked at 30 Hz. Disturbers (sphere, box, or capsule) push the smoke around a body instead of erasing it, so a passing player never leaves a hole. `RetroSmokeDisturber.Burst(speed, radius)` blows the smoke outward from the base of the body, such as on a landing. Volumes are culled by distance and frustum: full rate nearby, reduced far away or off screen, frozen while time is paused, and released when very far. They are marched in 8–24 steps sharing the resolve's Bayer 4×4 matrix, lit by the sun, its shadows and local volumetric lights, and exposed to Shader Graph through the `RetroPSX.Smoke.*` nodes.
- **Unified `RetroVolumetricLight`:** single component supporting `Raymarch`, `MeshCone`, and `Hybrid` modes, automatically reading `Color`, `Intensity`, `Range`, and `SpotAngle` from the attached `Light`. A `Color Gradient` colors and fades the beam from source to tip (by default a warm core fading to a cool, transparent end) in every mode. **Mesh Cone** is the classic PS1/PS2 beam: a defined faceted cone with smooth edges, clipped by scene depth (core, edge, depth, camera and view-angle fades, dust, flicker, blink). **Raymarch** is a soft, shadowed shaft scattered through the fog. **Hybrid** puts a narrow Mesh Cone core (`Hybrid Core Width`) inside a raymarched halo. Every collected light also lights the fog.
- **God Rays & Local Light Culling:** Burst-compiled `RetroLightCullJob` performs frustum culling, layer filtering (`LightLayers`), and relevance sorting into structured `GraphicsBuffer`s with `0 B` GC per frame.

This is a modern extension rather than an original PlayStation GPU feature.

## Test scene / development

The package-development project keeps its technical scene at `Assets/RetroPSXTest/RetroPSXTestScene.unity`. It is outside the package and is not installed as a UPM sample.

## Notes and limitations

- Geometry snapping, affine UVs, vertex lighting, and material fog require a RetroPSX-integrated shader; they cannot be added safely to an arbitrary surface shader after it renders.
- Transparent URP materials keep their own queues, blending, depth writes, and shader semantics. Volumetric composition uses opaque camera depth, so exact fog ordering through arbitrary transparent surfaces is approximate.
- Camera overlay stacks are skipped. Apply the feature to the base camera.
- Exact low-resolution triangle coverage requires the URP render scale or camera target to match the intended raster size. The canonical resolve still provides the final pixel grid for any URP shader.
- Stretch presentation is the default and fills the viewport. Aspect Fit and Integer Fit are optional presentation choices that may show the configured border color.

See [Documentation~/index.md](Documentation~/index.md) for the pass order, compatibility matrix, and shader integration details.

## References

- [PSX-SPX GPU documentation](https://psx-spx.consoledev.net/graphicsprocessingunitgpu/)
- [PSX-style rendering in Godot 4](https://calinp.eu/blog/psx-type-rendering/)
- [Unity URP RenderGraph documentation](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/render-graph.html)

## License

[MIT](LICENSE.md)
