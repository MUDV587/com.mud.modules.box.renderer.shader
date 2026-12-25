using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using MUD.Modules.SelectionBox;
using MUD.Modules.Pointer.Input.Legacy;
using MUD.Modules.Box.Renderer.Shader;

using MUD.Modules.Box;
namespace MUD.Modules.SelectionBox.Samples.RenderShader {
    [DisallowMultipleComponent]
    public sealed class ShaderFeatureDemo : MonoBehaviour {
        static Color Panel2=>ShaderDemoTheme.PanelSubtle; static Color TextMain=>ShaderDemoTheme.Text; static Color Accent=>ShaderDemoTheme.Accent;

        static readonly Color[] Swatches =
        {
            new Color(0.27f, 0.65f, 0.35f), new Color(0.20f, 0.70f, 1.00f), new Color(0.90f, 0.30f, 0.30f),
            new Color(0.95f, 0.75f, 0.20f), new Color(0.95f, 0.95f, 0.95f), new Color(0.10f, 0.12f, 0.14f),
        };

        [Serializable] public sealed class Row {
            public string key;
            public Button[] options;
            public Button minus, plus;
            public TMP_Text value;
            public Slider slider;
        }

        [Tooltip("状态文本（面板底部），显示渲染器、空间、输入模式与最近事件。")]
        [SerializeField] TMP_Text stats;
        [Tooltip("参数面板的行列表（场景中静态搭建，键名对应 BindRow 分支）。")]
        [SerializeField] Row[] rows;
        [Tooltip("选区驱动组件（Main Camera 上），负责输入源、控制器与实时预览渲染器。")]
        [SerializeField] SelectionBoxDriver driver;
        [Tooltip("拖拽过程中的实时预览渲染器（Gameplay/SelectionBoxLive）。")]
        [SerializeField] ShaderSelectionBoxRenderer liveRenderer;
        [Tooltip("已确认选区的 8 个渲染器（Gameplay/SelectionBoxes/Anchor_0..7），按槽位循环复用。")]
        [SerializeField] ShaderSelectionBoxRenderer[] anchoredRenderers;

        [Tooltip("相机引用（Main Camera），用于屏幕↔世界投影、输入换算与相机复位。")]
        [SerializeField] Camera targetCamera;

        [Tooltip("选区坐标空间：Screen（屏幕像素）或 WorldXZ（y=0 世界平面）。")]
        [SerializeField] BoxSpace space = BoxSpace.Screen;
        [Tooltip("切回 Screen 空间时恢复的默认选区矩形（屏幕像素）。")]
        [SerializeField] float x = 420f, y = 240f, w = 520f, h = 320f;
        [Tooltip("描边宽度、虚线线长/间隔、动画速度、圆角半径与描边内缩偏移（单位随空间变化）。")]
        [SerializeField] float strokeW = 2f, strokeOffset = 0f, dash = 8f, gap = 4f, speed = 24f, cornerRadius = 0f;
        [Tooltip("填充颜色（alpha 为 0 时关闭填充）。")]
        [SerializeField] Color fillColor = new Color(0.27f, 0.65f, 0.35f, 0.12f);
        [Tooltip("描边颜色（alpha 为 0 时关闭描边）。")]
        [SerializeField] Color strokeColor = new Color(0.16f, 0.49f, 0.23f, 1f);
        [Tooltip("填充 / 描边 / 虚线动画开关。")]
        [SerializeField] bool fillOn = true, strokeOn = true, anim = false;
        [Tooltip("线型（0 实线、1 虚线、2 点线）、虚线端点形状（0 Basic / 1 Rounded，或 DashShape 枚举）、填充/描边排序层。")]
        [SerializeField] int line = 0, fillOrder = -1, outlineOrder = 1;
        [Tooltip("虚线端点形状（Basic / Rounded）。")]
        [SerializeField] DashShape dashShape = DashShape.Basic;

        int _anchorIndex;
        string _lastEvent = "none";
        BoxRectData[] _anchorRects;
        BoxStyle _style;
        BoxLayering _layering;

        float PosStep => space == BoxSpace.Screen ? 10f : 0.2f;
        float StrokeStep => space == BoxSpace.Screen ? 0.5f : 0.01f;
        float DashStep => space == BoxSpace.Screen ? 1f : 0.05f;
        float CornerStep => space == BoxSpace.Screen ? 1f : 0.05f;
        float OffsetStep => space == BoxSpace.Screen ? 1f : 0.01f;
        float SpeedStep => space == BoxSpace.Screen ? 1f : 0.1f;

        void Awake()
        {
            if (!ValidateReferences())
            {
                enabled = false;
                return;
            }
            _anchorRects = new BoxRectData[anchoredRenderers.Length];
            for (int i = 0; i < _anchorRects.Length; i++) _anchorRects[i] = BoxRectData.Hidden;
            foreach (var row in rows) BindRow(row);
        }

        void OnEnable()
        {
            if (_anchorRects == null) return; // Awake 校验失败，错误已输出。
            if (driver != null)
            {
                driver.SetInputSource(new LegacySelectionBoxInputSource());
                driver.SetRenderer(liveRenderer);
                driver.Controller.Confirmed += OnAreaConfirmed;
            }
            ClearAnchors();
            _lastEvent = "none";
            Apply();
        }

        void OnDisable()
        {
            if (driver == null) return;
            driver.Controller.Confirmed -= OnAreaConfirmed;
            driver.Controller.Reset();
            liveRenderer?.SetVisible(false);
        }

        bool ValidateReferences()
        {
            bool ok = true;
            if (targetCamera == null) { Debug.LogError($"[{nameof(ShaderFeatureDemo)}] targetCamera is not assigned (Main Camera).", this); ok = false; }
            if (driver == null) { Debug.LogError($"[{nameof(ShaderFeatureDemo)}] driver is not assigned (Main Camera).", this); ok = false; }
            if (liveRenderer == null) { Debug.LogError($"[{nameof(ShaderFeatureDemo)}] liveRenderer is not assigned (Gameplay/SelectionBoxLive).", this); ok = false; }
            if (anchoredRenderers == null || anchoredRenderers.Length == 0) { Debug.LogError($"[{nameof(ShaderFeatureDemo)}] anchoredRenderers is empty (Gameplay/SelectionBoxes).", this); ok = false; }
            else foreach (var r in anchoredRenderers) if (r == null) { Debug.LogError($"[{nameof(ShaderFeatureDemo)}] anchoredRenderers contains an empty slot.", this); ok = false; }
            if (rows == null || rows.Length == 0) { Debug.LogError($"[{nameof(ShaderFeatureDemo)}] rows is empty; the control panel is not wired.", this); ok = false; }
            else foreach (var row in rows) if (row == null || string.IsNullOrEmpty(row.key)) { Debug.LogError($"[{nameof(ShaderFeatureDemo)}] rows contains an empty entry.", this); ok = false; }
            if (stats == null) { Debug.LogError($"[{nameof(ShaderFeatureDemo)}] stats is not assigned.", this); ok = false; }
            return ok;
        }

        void Update()
        {
            if (driver == null) return;
            // Do not start a drag from the control panel.
            bool overPanel = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            driver.enabled = !overPanel || driver.Controller.IsDragging;
        }

        void BindRow(Row row)
        {
            switch (row.key)
            {
                case "Space":
                    row.options[0].onClick.AddListener(() => SetSpace(BoxSpace.Screen));
                    row.options[1].onClick.AddListener(() => SetSpace(BoxSpace.WorldXZ));
                    break;
                case "Fill":
                    row.options[0].onClick.AddListener(() => { fillOn = false; Apply(); });
                    row.options[1].onClick.AddListener(() => { fillOn = true; Apply(); });
                    break;
                case "Stroke":
                    row.options[0].onClick.AddListener(() => { strokeOn = false; Apply(); });
                    row.options[1].onClick.AddListener(() => { strokeOn = true; Apply(); });
                    break;
                case "Style":
                    for (int i = 0; i < row.options.Length; i++) { int v = i; row.options[i].onClick.AddListener(() => { line = v; Apply(); }); }
                    break;
                case "Caps":
                    row.options[0].onClick.AddListener(() => { dashShape = DashShape.Basic; Apply(); });
                    row.options[1].onClick.AddListener(() => { dashShape = DashShape.Rounded; Apply(); });
                    break;
                case "Radius": BindNumeric(row, () => cornerRadius, v => cornerRadius = Mathf.Max(0f, v), () => CornerStep); break;
                case "Offset": BindNumeric(row, () => strokeOffset, v => strokeOffset = v, () => OffsetStep); break;
                case "Animate":
                    row.options[0].onClick.AddListener(() => { anim = false; Apply(); });
                    row.options[1].onClick.AddListener(() => { anim = true; Apply(); });
                    break;
                case "Actions":
                    row.options[0].onClick.AddListener(() => { ResetDefaults(); Apply(); });
                    break;
                case "Clear":
                    row.options[0].onClick.AddListener(ClearAnchors);
                    break;
                case "FillColor":
                    for (int i = 0; i < row.options.Length && i < Swatches.Length; i++)
                    {
                        int v = i;
                        row.options[i].onClick.AddListener(() => { fillColor = new Color(Swatches[v].r, Swatches[v].g, Swatches[v].b, fillColor.a); Apply(); });
                    }
                    break;
                case "StrokeColor":
                    for (int i = 0; i < row.options.Length && i < Swatches.Length; i++)
                    {
                        int v = i;
                        row.options[i].onClick.AddListener(() => { strokeColor = new Color(Swatches[v].r, Swatches[v].g, Swatches[v].b, strokeColor.a); Apply(); });
                    }
                    break;
                case "FillAlpha":
                    row.slider.onValueChanged.AddListener(v => { fillColor.a = v; Apply(); });
                    break;
                case "StrokeAlpha":
                    row.slider.onValueChanged.AddListener(v => { strokeColor.a = v; Apply(); });
                    break;
                case "X": BindNumeric(row, () => x, v => x = v, () => PosStep); break;
                case "Y": BindNumeric(row, () => y, v => y = v, () => PosStep); break;
                case "Width": BindNumeric(row, () => w, v => w = Mathf.Max(1f, v), () => PosStep); break;
                case "Height": BindNumeric(row, () => h, v => h = Mathf.Max(1f, v), () => PosStep); break;
                case "StrokeWidth": BindNumeric(row, () => strokeW, v => strokeW = Mathf.Max(0.001f, v), () => StrokeStep); break;
                case "Dash": BindNumeric(row, () => dash, v => dash = Mathf.Max(0.001f, v), () => DashStep); break;
                case "Gap": BindNumeric(row, () => gap, v => gap = Mathf.Max(0.001f, v), () => DashStep); break;
                case "Speed": BindNumeric(row, () => speed, v => speed = v, () => SpeedStep); break;
                case "FillOrder": BindNumeric(row, () => fillOrder, v => fillOrder = Mathf.RoundToInt(v), () => 1f); break;
                case "OutlineOrder": BindNumeric(row, () => outlineOrder, v => outlineOrder = Mathf.RoundToInt(v), () => 1f); break;
            }
        }

        void BindNumeric(Row row, Func<float> get, Action<float> set, Func<float> step)
        {
            row.minus.onClick.AddListener(() => { set(get() - step()); Apply(); });
            row.plus.onClick.AddListener(() => { set(get() + step()); Apply(); });
        }

        void Apply()
        {
            var style = space == BoxSpace.Screen ? BoxStyle.DefaultScreen : BoxStyle.DefaultWorld;
            style.FillEnabled = fillOn && fillColor.a > 0.001f;
            style.FillColor = fillColor;
            style.StrokeEnabled = strokeOn && strokeColor.a > 0.001f;
            style.StrokeColor = strokeColor;
            style.StrokeWidth = strokeW;
            style.StrokeSpace = space == BoxSpace.Screen ? StrokeSpace.ScreenPixels : StrokeSpace.WorldUnits;
            style.LineMode = (BoxLineMode)line;
            style.CornerRadius = cornerRadius;
            style.StrokeOffset = strokeOffset;
            style.DashShape = dashShape;
            style.DashLength = dash; style.GapLength = gap;
            style.DashAnimated = anim; style.DashSpeed = speed;
            style.DashDirection = 1f; style.DashTimeSource = DashTimeSource.UnscaledDeltaTime;

            _style = style;
            _layering = BoxLayering.SplitByOrder(0, fillOrder, outlineOrder);
            if (driver != null)
            {
                driver.Controller.Space = space;
                driver.Controller.ScreenToWorldPoint = space == BoxSpace.WorldXZ ? ScreenToWorldXZ : null;
                driver.ApplyStyle(style);
                driver.SetLayering(_layering);
            }

            if (_anchorRects != null)
                for (int i = 0; i < _anchorRects.Length; i++) ApplyAnchor(i);

            UpdateStats();            RefreshDashRows();
        }

        Vector2? ScreenToWorldXZ(Vector2 screen)
            => BoxRenderMath.TryScreenToWorldXZ(targetCamera, screen, 0f, out var xz) ? xz : null;

        void ApplyAnchor(int index)
        {
            var rect = _anchorRects[index];
            if (!rect.IsVisible) { anchoredRenderers[index].SetVisible(false); return; }
            anchoredRenderers[index].Apply(new BoxSnapshot
            {
                Rect = rect,
                Style = _style,
                Layering = _layering,
            });
        }

        void OnAreaConfirmed(BoxRectData rect)
        {
            if (anchoredRenderers == null || anchoredRenderers.Length == 0) return;
            int slot = _anchorIndex % anchoredRenderers.Length;
            _anchorRects[slot] = rect;
            ApplyAnchor(slot);
            _anchorIndex++;
            // The anchor slot now owns the confirmed rect; reset the controller so the live
            // drag preview hides and later style edits do not resurrect a duplicate box.
            if (driver != null) driver.Controller.Reset();
            _lastEvent = "confirmed";
            UpdateStats();
        }

        void ClearAnchors()
        {
            if (anchoredRenderers == null) return;
            for (int i = 0; i < anchoredRenderers.Length; i++)
            {
                if (_anchorRects != null) _anchorRects[i] = BoxRectData.Hidden;
                anchoredRenderers[i].SetVisible(false);
            }
            _anchorIndex = 0;
            _lastEvent = "cleared";
            if (driver != null) driver.Controller.Reset();
            UpdateStats();
        }

        void UpdateStats()
        {
            if (stats != null)
                stats.text = $"Renderer: {(liveRenderer != null ? liveRenderer.GetType().Name : "(none)")}\nSpace: {space}\nRect: {x:0.#},{y:0.#},{w:0.#},{h:0.#}\nLine: {(BoxLineMode)line} Anim:{anim}\nFillOrder:{fillOrder} OutlineOrder:{outlineOrder}\nLast: {_lastEvent}";

            foreach (var row in rows)
            {
                if (row.value != null)
                    row.value.text = row.key switch
                    {
                        "X" => x.ToString("0.###"), "Y" => y.ToString("0.###"),
                        "Width" => w.ToString("0.###"), "Height" => h.ToString("0.###"),
                        "StrokeWidth" => strokeW.ToString("0.###"), "Dash" => dash.ToString("0.###"),
                        "Gap" => gap.ToString("0.###"), "Speed" => speed.ToString("0.###"),
                        "Radius" => cornerRadius.ToString("0.###"), "Offset" => strokeOffset.ToString("0.###"),
                        "FillOrder" => fillOrder.ToString(), "OutlineOrder" => outlineOrder.ToString(),
                        _ => row.value.text,
                    };
                if (row.slider != null)
                    row.slider.SetValueWithoutNotify(row.key == "FillAlpha" ? fillColor.a : row.key == "StrokeAlpha" ? strokeColor.a : row.slider.value);

                if (row.options == null || row.options.Length == 0) continue;
                if (row.key is "Space" or "Fill" or "Stroke" or "Style" or "Animate" or "Caps")
                {
                    int active = row.key switch
                    {
                        "Space" => (int)space, "Fill" => fillOn ? 1 : 0, "Stroke" => strokeOn ? 1 : 0,
                        "Style" => line, "Caps" => (int)dashShape, _ => anim ? 1 : 0,
                    };
                    for (int i = 0; i < row.options.Length; i++)
                    {
                        row.options[i].GetComponent<Image>().color = i == active ? Accent : Panel2;
                        var t = row.options[i].GetComponentInChildren<TMP_Text>();
                        if (t != null) t.color = i == active ? Color.white : TextMain;
                    }
                }
            }
        }

        void RefreshDashRows()
        {
            bool dashed = line != 0;
            foreach (var row in rows)
            {
                if (row.key is not ("Dash" or "Gap" or "Animate" or "Speed" or "Caps")) continue;
                if (row.minus != null) row.minus.interactable = dashed;
                if (row.plus != null) row.plus.interactable = dashed;
                if (row.slider != null) row.slider.interactable = dashed;
                if (row.options != null) foreach (var b in row.options) b.interactable = dashed;
            }
        }

        void PositionCameraFor(BoxSpace space)
        {
            targetCamera.transform.SetPositionAndRotation(
                space == BoxSpace.WorldXZ ? new Vector3(0f, 20f, 0f) : new Vector3(0f, 0f, -10f),
                space == BoxSpace.WorldXZ ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity);
        }

        void SetSpace(BoxSpace next)
        {
            if (space == next) return;
            PositionCameraFor(next);
            space = next;
            SetDefaultRect();
            Apply();
        }

        void SetDefaultRect()
        {
            if (space == BoxSpace.Screen)
            { x = 420; y = 240; w = 520; h = 320; if (strokeW < 0.5f) strokeW = 2f; if (dash < 1f) dash = 8f; if (gap < 1f) gap = 4f; if (speed < 5f) speed = 24f; }
            else
            { x = -2f; y = -1.5f; w = 4f; h = 3f; if (strokeW > 1f) strokeW = 0.05f; if (dash > 2f) dash = 0.3f; if (gap > 2f) gap = 0.15f; if (speed > 5f) speed = 0.8f; if (cornerRadius > 2f) cornerRadius = 0.5f; }
        }

        void ResetDefaults()
        {
            space = BoxSpace.Screen; fillOn = true; strokeOn = true; line = 0; anim = false; fillOrder = -1; outlineOrder = 1; cornerRadius = 0f; strokeOffset = 0f; dashShape = DashShape.Basic;
            fillColor = new Color(0.27f, 0.65f, 0.35f, 0.12f); strokeColor = new Color(0.16f, 0.49f, 0.23f, 1f);
            PositionCameraFor(space);
            SetDefaultRect();
        }
    }
}



