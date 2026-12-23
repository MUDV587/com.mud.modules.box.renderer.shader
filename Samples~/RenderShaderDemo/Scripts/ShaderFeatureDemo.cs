using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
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

        [SerializeField] MonoBehaviour rendererBehaviour;
        [SerializeField] TMP_Text stats;
        [SerializeField] Row[] rows;
        [SerializeField] SelectionBoxDriver driver;
        [SerializeField] ShaderSelectionBoxRenderer liveRenderer;
        [SerializeField] ShaderSelectionBoxRenderer[] anchoredRenderers;
        [SerializeField] int maxAnchors = 8;

        [SerializeField] BoxSpace space = BoxSpace.Screen;
        [SerializeField] float x = 420f, y = 240f, w = 520f, h = 320f;
        [SerializeField] float strokeW = 2f, strokeOffset = 0f, dash = 8f, gap = 4f, speed = 24f, cornerRadius = 0f;
        [SerializeField] Color fillColor = new Color(0.27f, 0.65f, 0.35f, 0.12f);
        [SerializeField] Color strokeColor = new Color(0.16f, 0.49f, 0.23f, 1f);
        [SerializeField] bool fillOn = true, strokeOn = true, anim = false;
        [SerializeField] int line = 0, fillOrder = -1, outlineOrder = 1;
        [SerializeField] DashShape dashShape = DashShape.Basic;

        IBoxRenderer _renderer;
        int _anchorIndex;
        BoxRectData[] _anchorRects;
        BoxStyle _style;
        BoxLayering _layering;

        float PosStep => space == BoxSpace.Screen ? 10f : 0.2f;
        float StrokeStep => space == BoxSpace.Screen ? 0.5f : 0.01f;
        float DashStep => space == BoxSpace.Screen ? 1f : 0.05f;
        float CornerStep => space == BoxSpace.Screen ? 1f : 0.05f;
        float OffsetStep => space == BoxSpace.Screen ? 1f : 0.01f;
        float SpeedStep => space == BoxSpace.Screen ? 1f : 0.1f;

        void OnEnable()
        {
            _renderer = rendererBehaviour as IBoxRenderer;
            if (driver != null)
            {
                driver.SetInputSource(new LegacySelectionBoxInputSource());
                driver.SetRenderer(liveRenderer != null ? (IBoxRenderer)liveRenderer : _renderer);
                driver.Controller.Confirmed += OnAreaConfirmed;
            }
            _anchorRects = new BoxRectData[anchoredRenderers?.Length ?? 0];
            foreach (var row in rows) BindRow(row);
            Apply();
        }

        void OnDisable()
        {
            if (driver != null) driver.Controller.Confirmed -= OnAreaConfirmed;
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
            }

            _renderer?.Apply(new BoxSnapshot
            {
                Rect = new BoxRectData { Space = space, Rect = new Rect(x, y, w, h), State = BoxState.Confirmed },
                Style = style,
                Layering = _layering,
            });
            if (_anchorRects != null)
                for (int i = 0; i < _anchorRects.Length; i++) ApplyAnchor(i);

            UpdateStats();            RefreshDashRows();
        }

        Vector2? ScreenToWorldXZ(Vector2 screen)
            => BoxRenderMath.TryScreenToWorldXZ(Camera.main, screen, 0f, out var xz) ? xz : null;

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
            int count = Mathf.Clamp(maxAnchors, 0, anchoredRenderers.Length);
            if (count == 0) return;
            int slot = _anchorIndex % count;
            _anchorRects[slot] = rect;
            ApplyAnchor(slot);
            _anchorIndex++;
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
        }

        void UpdateStats()
        {
            if (stats != null)
                stats.text = $"Renderer: {(_renderer != null ? _renderer.GetType().Name : "(none)")}\nSpace: {space}\nRect: {x:0.#},{y:0.#},{w:0.#},{h:0.#}\nLine: {(BoxLineMode)line} Anim:{anim}\nFillOrder:{fillOrder} OutlineOrder:{outlineOrder}";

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
            var cam = Camera.main;
            if (cam != null)
                cam.transform.SetPositionAndRotation(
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



