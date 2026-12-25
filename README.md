# MUD.Modules.Box.Renderer.Shader

Single-pass quad + material backend for `IBoxRenderer` / `BoxSnapshot`. Fill and inside-stroke are composited in one fragment shader draw (`MUD/SelectionBox/Rect`).

![Shader Renderer Demo](Documentation~/screenshot.png)

## Requirements

- Unity **2022.3 LTS** or newer.
- [`com.mud.modules.box.core`](https://github.com/MUDV587/com.mud.modules.box.core) 0.2.0
- URP is recommended (the main subshader targets `UniversalPipeline`; a minimal built-in fallback pass exists without dash/corner support).

## Installation

### Package Manager (Git URL)

1. Open **Window > Package Manager**.
2. Click **+**.
3. Choose **Add package from git URL...**.
4. Enter:

```text
https://github.com/MUDV587/com.mud.modules.box.renderer.shader.git#v0.1.1
```

### manifest.json

Add this entry to `Packages/manifest.json`:

```json
"com.mud.modules.box.renderer.shader": "https://github.com/MUDV587/com.mud.modules.box.renderer.shader.git#v0.1.1"
```

## Usage

Add `ShaderSelectionBoxRenderer` to a GameObject, assign a `MeshRenderer` (`boxRenderer`) and a material using the `MUD/SelectionBox/Rect` shader (`boxMaterial`), then pass the component to a driver:

```csharp
using MUD.Modules.Box.Renderer.Shader;
using MUD.Modules.SelectionBox;

var renderer = gameObject.AddComponent<ShaderSelectionBoxRenderer>();
driver.SetRenderer(renderer); // SelectionBoxDriver from com.mud.modules.selectionbox.core
```

Assign `targetCamera` (falls back to `Camera.main`), `worldY` and `screenDistance` as needed. Each renderer creates its own runtime material instance from `boxMaterial`, so several boxes can share the same material asset.

## Supported features

| Feature | Supported | Notes |
|---|---|---|
| `Screen` | Yes | The rect is projected to a camera-facing quad at `screenDistance`; exact for orthographic, perspective and rotated cameras. |
| `WorldXZ` | Yes | Drawn flat on the XZ plane at `worldY + Outline.ZOffset`. |
| `Fill` | Yes | Full rect. |
| `Stroke` | Yes | Inside stroke composited in the shader. |
| `ScreenPixelStroke` / `WorldUnitStroke` | Yes | Converted with pixels-per-unit at the rect center. |
| `CornerRadius` | Yes | Rounded corners for fill and stroke. |
| `DashedStroke` (`Dashed`, `Custom`) | Yes | Procedural dash ring; dash/gap follow `StrokeSpace` and `DashScale`. |
| `Dotted` | Yes | Dash length = stroke width, gap = 1.5 × stroke width (same as ALINE/LineRenderer). |
| `DashShape` | Yes | `Basic` (flat) and `Rounded` (round caps). |
| `StrokeOffset` | Yes | Fill edge offset from the stroke's inner edge. |
| `AnimatedDash` | Yes | CPU-advanced via `BoxRenderMath.AdvanceDash`: `DeltaTime`, `UnscaledDeltaTime` or `Manual`; negative speed reverses. Phase comes from a shared clock, so all boxes animate in sync. |
| `Layering` | Partial | `Outline` sorting layer/order apply. `WorldXZ`: `Outline.ZOffset` shifts the whole box along Y (fill ZOffset is not separate). `Screen`: `ZOffset` and sorting do not apply. |

## Notes and limits

- Requires a camera (`targetCamera`, falling back to `Camera.main`), a `MeshRenderer` and a material using the `MUD/SelectionBox/Rect` shader (URP; a minimal built-in fallback pass exists but has no dash/corner support).
- Stroke width and dash lengths use pixels-per-unit at the rect center; on a strongly tilted `WorldXZ` plane screen-pixel thickness varies slightly across a large rect.
- Visibility: `Apply` sets visibility from `snapshot.IsVisible`. `SetVisible(false)` hides until the next `Apply`; `SetVisible(true)` cannot show a hidden snapshot.
- Each renderer creates a runtime material instance from `boxMaterial`, so several boxes can share the same material asset.
- Dash animation is advanced in `Update` and re-applied to the material each frame.

## Sample

`RenderShaderDemo` (in `Samples~/RenderShaderDemo`) is a renderer-only demo: hidden by default, left-drag creates up to eight recycled boxes, and the panel toggles `Space`, fill/stroke, colors, line modes, dash controls, caps, corner radius, stroke offset, orders and dash animation on an orthographic camera.

## License

MIT. See [LICENSE](./LICENSE).
