using UnityEngine;
using UnityEngine.Rendering;

namespace MUD.Modules.SelectionBox.Render.Shader
{
    /// <summary>
    /// Single-pass shader renderer. One shared 4-vertex quad + one material + one draw call per box.
    /// Fill and inside-stroke are composited in the fragment shader. Renders in world space;
    /// <see cref="SelectionBoxSpace.Screen"/> rects are projected to a world quad at <see cref="screenDistance"/>,
    /// <see cref="SelectionBoxSpace.WorldXZ"/> rects are laid flat on the XZ ground plane at <see cref="worldY"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("MUD/SelectionBox/Shader Selection Box Renderer")]
    public sealed class ShaderSelectionBoxRenderer : MonoBehaviour, ISelectionBoxRenderer, IWorldRectCapable, IScreenOverlayCapable, ISpriteLayeredCapable, IStyleCapable, IDashAnimatedCapable
    {
        [Header("References")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private MeshRenderer boxRenderer;
        [SerializeField] private Material boxMaterial;

        [Header("Defaults")]
        [SerializeField] private float worldY = 0f;
        [SerializeField] private float screenDistance = 10f;

        private const SelectionBoxFeature Features =
            SelectionBoxFeature.Screen | SelectionBoxFeature.WorldXZ |
            SelectionBoxFeature.Fill | SelectionBoxFeature.Stroke |
            SelectionBoxFeature.CornerRadius | SelectionBoxFeature.DashedStroke |
            SelectionBoxFeature.AnimatedDash | SelectionBoxFeature.ScreenPixelStroke |
            SelectionBoxFeature.WorldUnitStroke | SelectionBoxFeature.Layering | SelectionBoxFeature.DashShape | SelectionBoxFeature.StrokeOffset;

        private SelectionBoxSnapshot _snapshot;
        private SelectionBoxLayering _layering = SelectionBoxLayering.Default;
        private bool _visible;
        private Vector2 _renderedSize = Vector2.one;
        private float _pixelsPerUnit = 1f;

        public bool IsSupported => boxMaterial != null && boxMaterial.shader != null && boxMaterial.shader.isSupported;
        public bool IsVisible => _visible;
        public bool Supports(SelectionBoxFeature feature) => (Features & feature) == feature;

        public void ConfigureWorld(Camera worldCamera, float worldY = 0f)
        { targetCamera = worldCamera; this.worldY = worldY; }

        public void ConfigureScreenOverlay(Canvas canvas)
        {
            // Renders in world space. For pure screen overlay prefer the UGUI/UITK backends.
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay && canvas.worldCamera != null)
                targetCamera = canvas.worldCamera;
        }

        public void SetLayering(SelectionBoxLayering layering) { _layering = layering; ApplyLayering(); }
        public void SetStyle(SelectionBoxStyle style) { _snapshot.Style = style; ApplyMaterial(); }

        public void SetDashAnimation(bool enabled, float speed, float direction, DashTimeSource timeSource)
        {
            var s = _snapshot.Style;
            s.DashAnimated = enabled; s.DashSpeed = speed;
            s.DashDirection = direction == 0f ? 1f : direction; s.DashTimeSource = timeSource;
            _snapshot.Style = s;
            ApplyMaterial();
        }

        public void SetVisible(bool visible) { _visible = visible; ApplyVisibility(); }

        public void Apply(in SelectionBoxSnapshot snapshot)
        {
            _snapshot = snapshot;
            _visible = snapshot.IsVisible;
            _layering = snapshot.Layering;

            ApplyVisibility();
            if (!_visible) return;

            UpdateTransform();
            ApplyLayering();
            ApplyMaterial();
        }

        public void Dispose() { if (this != null) Destroy(gameObject); }

        private void ApplyVisibility() => boxRenderer.enabled = _visible;

        private void UpdateTransform()
        {
            var rect = _snapshot.Rect.Rect;
            float w = Mathf.Max(SelectionBoxRenderMath.MinSize, rect.width);
            float h = Mathf.Max(SelectionBoxRenderMath.MinSize, rect.height);
            var cam = targetCamera;
            var boxTransform = boxRenderer.transform;

            if (_snapshot.Rect.Space == SelectionBoxSpace.WorldXZ)
            {
                // quad mesh (local XY) rotated +90° about X to lie flat on world XZ; localX->X localY->Z
                boxTransform.position = new Vector3(rect.center.x, worldY + _layering.Outline.ZOffset, rect.center.y);
                boxTransform.rotation = Quaternion.Euler(90f, 0f, 0f);
                boxTransform.localScale = new Vector3(w, h, 1f);
                _renderedSize = new Vector2(w, h);
                _pixelsPerUnit = SelectionBoxRenderMath.PixelsPerUnitOnXZ(cam, boxTransform.position);
            }
            else
            {
                var bl = cam.ScreenToWorldPoint(new Vector3(rect.xMin, rect.yMin, screenDistance));
                var tl = cam.ScreenToWorldPoint(new Vector3(rect.xMin, rect.yMax, screenDistance));
                var tr = cam.ScreenToWorldPoint(new Vector3(rect.xMax, rect.yMax, screenDistance));
                var br = cam.ScreenToWorldPoint(new Vector3(rect.xMax, rect.yMin, screenDistance));

                var center = (bl + tr) * 0.5f;
                var right = br - bl;
                var up = tl - bl;
                float width = Mathf.Max(SelectionBoxRenderMath.MinSize, right.magnitude);
                float height = Mathf.Max(SelectionBoxRenderMath.MinSize, up.magnitude);

                boxTransform.position = center;
                boxTransform.rotation = Quaternion.LookRotation(cam.transform.forward, up.sqrMagnitude > 1e-6f ? up.normalized : cam.transform.up);
                boxTransform.localScale = new Vector3(width, height, 1f);
                _renderedSize = new Vector2(width, height);
                _pixelsPerUnit = SelectionBoxRenderMath.PixelsPerUnitFacingCamera(cam, center, screenDistance);
            }
        }

        private void ApplyLayering()
        {
            boxRenderer.sortingLayerID = _layering.Outline.SortingLayerId;
            boxRenderer.sortingOrder = _layering.Outline.SortingOrder;
        }

        private void ApplyMaterial()
        {
            var resolved = SelectionBoxMaterial.Resolve(_snapshot.Style, _renderedSize, _pixelsPerUnit);
            SelectionBoxMaterial.Apply(boxMaterial, resolved, 2f);
        }
    }
}


