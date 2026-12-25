using UnityEngine;

namespace MUD.Modules.Box.Renderer.Shader
{
    /// <summary>
    /// Single-pass shader renderer. One shared 4-vertex quad + one material + one draw call per box.
    /// Fill and inside-stroke are composited in the fragment shader. Renders in world space;
    /// <see cref="BoxSpace.Screen"/> rects are projected to a camera-facing quad at <see cref="screenDistance"/>,
    /// <see cref="BoxSpace.WorldXZ"/> rects are laid flat on the XZ ground plane at <see cref="worldY"/>.
    /// Dash animation is advanced on the CPU (same rules as the ALINE/LineRenderer backends).
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("MUD/SelectionBox/Shader Selection Box Renderer")]
    public sealed class ShaderSelectionBoxRenderer : MonoBehaviour, IBoxRenderer, IWorldRectCapable, IScreenOverlayCapable, ISpriteLayeredCapable, IStyleCapable, IDashAnimatedCapable
    {
        [Header("References")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private MeshRenderer boxRenderer;
        [SerializeField] private Material boxMaterial;

        [Header("Defaults")]
        [SerializeField] private float worldY = 0f;
        [SerializeField] private float screenDistance = 10f;

        private const BoxFeature Features =
            BoxFeature.Screen | BoxFeature.WorldXZ |
            BoxFeature.Fill | BoxFeature.Stroke |
            BoxFeature.CornerRadius | BoxFeature.DashedStroke |
            BoxFeature.AnimatedDash | BoxFeature.ScreenPixelStroke |
            BoxFeature.WorldUnitStroke | BoxFeature.Layering | BoxFeature.DashShape | BoxFeature.StrokeOffset;

        private BoxSnapshot _snapshot;
        private BoxLayering _layering = BoxLayering.Default;
        private bool _visible;
        private float _animOffset;
        private Vector2 _renderedSize = Vector2.one;
        private float _pixelsPerUnit = 1f;
        private Material _runtimeMaterial;
        private Material _baseSharedMaterial;
        private bool _baseCaptured;
        private BoxMaterial.Resolved _lastResolved;
        private bool _materialApplied;

        private bool IsCurrentlyVisible => _visible && _snapshot.IsVisible;
        private Material ActiveMaterial => _runtimeMaterial != null ? _runtimeMaterial : boxMaterial;

        public bool IsSupported => ResolveCamera() != null && boxRenderer != null && ActiveMaterial != null
            && ActiveMaterial.shader != null && ActiveMaterial.shader.isSupported;

        private Camera ResolveCamera()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            return targetCamera;
        }
        public bool IsVisible => IsCurrentlyVisible;
        public bool Supports(BoxFeature feature) => (Features & feature) == feature;

        private void OnEnable()
        {
            ApplyVisibility();
            if (!IsCurrentlyVisible || !IsSupported) return;
            UpdateTransform();
            ApplyLayering();
            ApplyMaterial();
        }

        private void OnDisable() => Cleanup();
        private void OnDestroy() => Cleanup();

        private void Update()
        {
            if (!IsCurrentlyVisible) return;
            BoxRenderMath.AdvanceDash(ref _animOffset, _snapshot.Style);
        }

        private void LateUpdate()
        {
            if (!IsCurrentlyVisible) return;
            ApplyVisibility();
            if (!IsSupported) return;
            UpdateTransform();
            ApplyLayering();
            ApplyMaterial();
        }

        public void ConfigureWorld(Camera worldCamera, float worldY = 0f)
        { targetCamera = worldCamera; this.worldY = worldY; }

        public void ConfigureScreenOverlay(Canvas canvas)
        {
            // Renders in world space. For pure screen overlay prefer the UGUI/UIToolkit backends.
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay && canvas.worldCamera != null)
                targetCamera = canvas.worldCamera;
        }

        public void SetLayering(BoxLayering layering) { _layering = layering; ApplyLayering(); }
        public void SetStyle(BoxStyle style) { _snapshot.Style = style; if (IsCurrentlyVisible) ApplyMaterial(); }

        public void SetDashAnimation(bool enabled, float speed, float direction, DashTimeSource timeSource)
        {
            var s = _snapshot.Style;
            s.DashAnimated = enabled; s.DashSpeed = speed;
            s.DashDirection = direction == 0f ? 1f : direction; s.DashTimeSource = timeSource;
            _snapshot.Style = s;
            if (IsCurrentlyVisible) ApplyMaterial();
        }

        public void SetVisible(bool visible) { _visible = visible; ApplyVisibility(); }

        public void Apply(in BoxSnapshot snapshot)
        {
            _snapshot = snapshot;
            _visible = snapshot.IsVisible;
            _layering = snapshot.Layering;

            ApplyVisibility();
            if (!IsCurrentlyVisible || !IsSupported) return;

            UpdateTransform();
            ApplyLayering();
            ApplyMaterial();
        }

        public void Dispose()
        {
            _visible = false;
            Cleanup();
        }

        private void Cleanup()
        {
            if (boxRenderer != null)
            {
                boxRenderer.enabled = false;
                if (_baseCaptured) boxRenderer.sharedMaterial = _baseSharedMaterial;
            }
            DestroyRuntimeMaterial();
        }

        private void DestroyRuntimeMaterial()
        {
            if (_runtimeMaterial == null) return;
            if (Application.isPlaying) Destroy(_runtimeMaterial); else DestroyImmediate(_runtimeMaterial);
            _runtimeMaterial = null;
            _materialApplied = false;
        }

        private void ApplyVisibility()
        {
            if (boxRenderer != null) boxRenderer.enabled = IsCurrentlyVisible && IsSupported;
        }

        private void UpdateTransform()
        {
            var rect = _snapshot.Rect.Rect;
            float w = Mathf.Max(BoxRenderMath.MinSize, rect.width);
            float h = Mathf.Max(BoxRenderMath.MinSize, rect.height);
            var cam = ResolveCamera();
            if (cam == null) return;
            var boxTransform = boxRenderer.transform;

            if (_snapshot.Rect.Space == BoxSpace.WorldXZ)
            {
                // quad mesh (local XY) rotated +90° about X to lie flat on world XZ; localX->X localY->Z
                boxTransform.position = new Vector3(rect.center.x, worldY + _layering.Outline.ZOffset, rect.center.y);
                boxTransform.rotation = Quaternion.Euler(90f, 0f, 0f);
                boxTransform.localScale = new Vector3(w, h, 1f);
                _renderedSize = new Vector2(w, h);
                _pixelsPerUnit = BoxRenderMath.PixelsPerUnitOnXZ(cam, boxTransform.position);
            }
            else
            {
                float dist = Mathf.Max(0.01f, screenDistance);
                var quad = BoxQuad.FromScreenRect(cam, rect, dist);

                boxTransform.position = quad.Center;
                boxTransform.rotation = quad.FacingRotation(cam);
                boxTransform.localScale = new Vector3(quad.Width, quad.Height, 1f);
                _renderedSize = new Vector2(quad.Width, quad.Height);
                _pixelsPerUnit = BoxRenderMath.PixelsPerUnitFacingCamera(cam, quad.Center, dist);
            }
        }

        private void ApplyLayering()
        {
            if (boxRenderer == null) return;
            boxRenderer.sortingLayerID = _layering.Outline.SortingLayerId;
            boxRenderer.sortingOrder = _layering.Outline.SortingOrder;
        }

        private void ApplyMaterial()
        {
            if (boxRenderer == null) return;
            if (!_baseCaptured)
            {
                _baseCaptured = true;
                _baseSharedMaterial = boxRenderer.sharedMaterial;
            }
            if (boxMaterial == null) return;
            // Each renderer owns a runtime material instance so several boxes can share one material asset.
            if (_runtimeMaterial == null)
            {
                _runtimeMaterial = new Material(boxMaterial) { name = boxMaterial.name + " (Instance)", hideFlags = HideFlags.HideAndDontSave };
                boxRenderer.sharedMaterial = _runtimeMaterial;
            }
            var resolved = BoxMaterial.Resolve(_snapshot.Style, _renderedSize, _pixelsPerUnit, _animOffset, _snapshot.Rect.Space == BoxSpace.Screen);
            if (_materialApplied && resolved.Equals(_lastResolved)) return;
            BoxMaterial.Apply(_runtimeMaterial, resolved, 2f);
            _lastResolved = resolved;
            _materialApplied = true;
        }
    }
}
