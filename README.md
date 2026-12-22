# MUD.Modules.SelectionBox.Renderer.Shader

Single-pass quad + material renderer. Fill and inside-stroke are composited in one fragment shader draw.

![Demo](Documentation~/screenshot.png)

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
| `AnimatedDash` | Yes | CPU-advanced via `SelectionBoxRenderMath.AdvanceDash`: `DeltaTime`, `UnscaledDeltaTime` or `Manual`; negative speed reverses. Phase comes from a shared clock, so all boxes animate in sync. |
| `Layering` | Partial | `Outline` sorting layer/order apply. `WorldXZ`: `Outline.ZOffset` shifts the whole box along Y (fill ZOffset is not separate). `Screen`: `ZOffset` and sorting do not apply. |

## Notes and limits

- Requires `targetCamera`, a `MeshRenderer` and a material using the `MUD/SelectionBox/Rect` shader (URP; a minimal built-in fallback pass exists but has no dash/corner support).
- Stroke width and dash lengths use pixels-per-unit at the rect center; on a strongly tilted `WorldXZ` plane screen-pixel thickness varies slightly across a large rect.
- Visibility: `Apply` sets visibility from `snapshot.IsVisible`. `SetVisible(false)` hides until the next `Apply`; `SetVisible(true)` cannot show a hidden snapshot.
- Each renderer creates a runtime material instance from `boxMaterial`, so several boxes can share the same material asset.
- Dash animation is advanced in `Update` and re-applied to the material each frame.

## Sample

`RenderShaderDemo` toggles spaces, fill/stroke, line modes, corner radius, stroke offset, dash shape, orders and dash animation on an orthographic camera.
