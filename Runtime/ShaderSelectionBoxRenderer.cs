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
        [SerializeField] private UnityEngine.Shader shader;

        [Header("Defaults")]
        [SerializeField] private float worldY = 0f;
        [SerializeField] private float screenDistance = 10f;
        [SerializeField] private int renderQueue = (int)RenderQueue.Transparent;

        private const SelectionBoxFeature Features =
            SelectionBoxFeature.Screen | SelectionBoxFeature.WorldXZ |
            SelectionBoxFeature.Fill | SelectionBoxFeature.Stroke |
            SelectionBoxFeature.CornerRadius | SelectionBoxFeature.DashedStroke |
            SelectionBoxFeature.AnimatedDash | SelectionBoxFeature.ScreenPixelStroke |
            SelectionBoxFeature.WorldUnitStroke | SelectionBoxFeature.Layering;

        private Mesh _mesh;
        private Material _material;
        private MeshRenderer _renderer;
        private SelectionBoxSnapshot _snapshot;
        private SelectionBoxLayering _layering = SelectionBoxLayering.Default;
        private bool _visible;
        private Camera _cachedMainCamera;
        private Vector2 _renderedSize = Vector2.one;
        private float _pixelsPerUnit = 1f;

        public bool IsSupported => _material != null && _material.shader != null && _material.shader.isSupported;
        public bool IsVisible => _visible;
        public bool Supports(SelectionBoxFeature feature) => (Features & feature) == feature;

        private Camera Cam => targetCamera != null ? targetCamera : (_cachedMainCamera != null ? _cachedMainCamera : (_cachedMainCamera = Camera.main));

        private void Awake() { EnsureResources(); ApplyVisibility(); }
        private void OnEnable() { EnsureResources(); ApplyVisibility(); }
        private void OnDisable() => ApplyVisibility();

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
            if (_mesh != null) Destroy(_mesh);
        }

        public void ConfigureWorld(Camera worldCamera, float worldY = 0f)
        { targetCamera = worldCamera; _cachedMainCamera = null; this.worldY = worldY; }

        public void ConfigureScreenOverlay(Canvas canvas)
        {
            // Renders in world space. For pure screen overlay prefer the UGUI/UITK backends.
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay && canvas.worldCamera != null)
            { targetCamera = canvas.worldCamera; _cachedMainCamera = null; }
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

            EnsureResources();
            ApplyVisibility();
            if (!_visible) return;

            UpdateTransform();
            ApplyLayering();
            ApplyMaterial();
        }

        public void Dispose() { if (this != null) Destroy(gameObject); }

        private void EnsureResources()
        {
            if (shader == null) shader = UnityEngine.Shader.Find(SelectionBoxMaterial.ShaderName);
            if (shader == null) shader = UnityEngine.Shader.Find("Sprites/Default");

            if (_mesh == null)
            {
                _mesh = new Mesh { name = "SelectionBoxRect", hideFlags = HideFlags.HideAndDontSave };
                _mesh.SetVertices(new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f),
                });
                _mesh.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
                _mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
                _mesh.RecalculateBounds();
            }

            if (_renderer == null)
            {
                var go = new GameObject("Box");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = _mesh;
                _renderer = go.AddComponent<MeshRenderer>();
                _renderer.shadowCastingMode = ShadowCastingMode.Off;
                _renderer.receiveShadows = false;
                _renderer.lightProbeUsage = LightProbeUsage.Off;
                _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _material = new Material(shader) { name = "SelectionBox", hideFlags = HideFlags.HideAndDontSave, renderQueue = renderQueue };
                _material.SetFloat(SelectionBoxMaterial.ModeId, 2f); // single pass: fill + stroke
                _renderer.sharedMaterial = _material;
            }
        }

        private void ApplyVisibility() { if (_renderer != null) _renderer.enabled = _visible; }

        private void UpdateTransform()
        {
            var rect = _snapshot.Rect.Rect;
            float w = Mathf.Max(SelectionBoxRenderMath.MinSize, rect.width);
            float h = Mathf.Max(SelectionBoxRenderMath.MinSize, rect.height);
            var cam = Cam;

            if (_snapshot.Rect.Space == SelectionBoxSpace.WorldXZ)
            {
                // quad mesh (local XY) rotated +90° about X to lie flat on world XZ; localX->X localY->Z
                transform.position = new Vector3(rect.center.x, worldY + _layering.Outline.ZOffset, rect.center.y);
                transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                transform.localScale = new Vector3(w, h, 1f);
                _renderedSize = new Vector2(w, h);
                _pixelsPerUnit = cam != null ? SelectionBoxRenderMath.PixelsPerUnitOnXZ(cam, transform.position) : 1f;
            }
            else
            {
                if (cam == null) return;

                var bl = cam.ScreenToWorldPoint(new Vector3(rect.xMin, rect.yMin, screenDistance));
                var tl = cam.ScreenToWorldPoint(new Vector3(rect.xMin, rect.yMax, screenDistance));
                var tr = cam.ScreenToWorldPoint(new Vector3(rect.xMax, rect.yMax, screenDistance));
                var br = cam.ScreenToWorldPoint(new Vector3(rect.xMax, rect.yMin, screenDistance));

                var center = (bl + tr) * 0.5f;
                var right = br - bl;
                var up = tl - bl;
                float width = Mathf.Max(SelectionBoxRenderMath.MinSize, right.magnitude);
                float height = Mathf.Max(SelectionBoxRenderMath.MinSize, up.magnitude);

                transform.position = center;
                transform.rotation = Quaternion.LookRotation(cam.transform.forward, up.sqrMagnitude > 1e-6f ? up.normalized : cam.transform.up);
                transform.localScale = new Vector3(width, height, 1f);
                _renderedSize = new Vector2(width, height);
                _pixelsPerUnit = SelectionBoxRenderMath.PixelsPerUnitFacingCamera(cam, center, screenDistance);
            }
        }

        private void ApplyLayering()
        {
            if (_renderer == null) return;
            _renderer.sortingLayerID = _layering.Outline.SortingLayerId;
            _renderer.sortingOrder = _layering.Outline.SortingOrder;
        }

        private void ApplyMaterial()
        {
            if (_material == null) return;
            var resolved = SelectionBoxMaterial.Resolve(_snapshot.Style, _renderedSize, _pixelsPerUnit);
            SelectionBoxMaterial.Apply(_material, resolved, 2f);
        }
    }
}
