using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MUD.Modules.SelectionBox;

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

        [SerializeField] SelectionBoxSpace space = SelectionBoxSpace.Screen;
        [SerializeField] float x = 420f, y = 240f, w = 520f, h = 320f;
        [SerializeField] float strokeW = 2f, strokeOffset = 0f, dash = 8f, gap = 4f, speed = 24f, cornerRadius = 0f;
        [SerializeField] Color fillColor = new Color(0.27f, 0.65f, 0.35f, 0.12f);
        [SerializeField] Color strokeColor = new Color(0.16f, 0.49f, 0.23f, 1f);
        [SerializeField] bool fillOn = true, strokeOn = true, anim = false;
        [SerializeField] int line = 0, fillOrder = -1, outlineOrder = 1;
        [SerializeField] DashShape dashShape = DashShape.Basic;

        ISelectionBoxRenderer _renderer;

        float PosStep => space == SelectionBoxSpace.Screen ? 10f : 0.2f;
        float StrokeStep => space == SelectionBoxSpace.Screen ? 0.5f : 0.01f;
        float DashStep => space == SelectionBoxSpace.Screen ? 1f : 0.05f;
        float SpeedStep => space == SelectionBoxSpace.Screen ? 1f : 0.1f;

        void OnEnable()
        {
            _renderer = rendererBehaviour as ISelectionBoxRenderer;
            foreach (var row in rows) BindRow(row);
            Apply();
        }

        void BindRow(Row row)
        {
            switch (row.key)
            {
                case "Space":
                    row.options[0].onClick.AddListener(() => { space = SelectionBoxSpace.Screen; SetDefaultRect(); Apply(); });
                    row.options[1].onClick.AddListener(() => { space = SelectionBoxSpace.WorldXZ; SetDefaultRect(); Apply(); });
                    break;
                case "Fill":
                    row.options[0].onClick.AddListener(() => { fillOn = false; Apply(); });
                    row.options[1].onClick.AddListener(() => { fillOn = true; Apply(); });
                    break;
                case "Stroke":
                    row.options[0].onClick.AddListener(() => { strokeOn = false; Apply(); });
                    row.options[1].onClick.AddListener(() => { strokeOn = true; Apply(); });
                    break;
                case "Line":
                    for (int i = 0; i < row.options.Length; i++) { int v = i; row.options[i].onClick.AddListener(() => { line = v; Apply(); }); }
                    break;
                case "DashShape":
                    row.options[0].onClick.AddListener(() => { dashShape = DashShape.Basic; Apply(); });
                    row.options[1].onClick.AddListener(() => { dashShape = DashShape.Rounded; Apply(); });
                    break;
                case "Corner": BindNumeric(row, () => cornerRadius, v => cornerRadius = Mathf.Max(0f, v), 1f); break;
                case "StrokeOff": BindNumeric(row, () => strokeOffset, v => strokeOffset = v, 0.01f); break;
                case "Anim":
                    row.options[0].onClick.AddListener(() => { anim = false; Apply(); });
                    row.options[1].onClick.AddListener(() => { anim = true; Apply(); });
                    break;
                case "Preset":
                    row.options[0].onClick.AddListener(() => { ResetDefaults(); Apply(); });
                    break;
                case "FillSwatch":
                    for (int i = 0; i < row.options.Length && i < Swatches.Length; i++)
                    {
                        int v = i;
                        row.options[i].onClick.AddListener(() => { fillColor = new Color(Swatches[v].r, Swatches[v].g, Swatches[v].b, fillColor.a); Apply(); });
                    }
                    break;
                case "StrokeSwatch":
                    for (int i = 0; i < row.options.Length && i < Swatches.Length; i++)
                    {
                        int v = i;
                        row.options[i].onClick.AddListener(() => { strokeColor = new Color(Swatches[v].r, Swatches[v].g, Swatches[v].b, strokeColor.a); Apply(); });
                    }
                    break;
                case "FillA":
                    row.slider.onValueChanged.AddListener(v => { fillColor.a = v; Apply(); });
                    break;
                case "StrokeA":
                    row.slider.onValueChanged.AddListener(v => { strokeColor.a = v; Apply(); });
                    break;
                case "X": BindNumeric(row, () => x, v => x = v, PosStep); break;
                case "Y": BindNumeric(row, () => y, v => y = v, PosStep); break;
                case "W": BindNumeric(row, () => w, v => w = Mathf.Max(1f, v), PosStep); break;
                case "H": BindNumeric(row, () => h, v => h = Mathf.Max(1f, v), PosStep); break;
                case "StrokeW": BindNumeric(row, () => strokeW, v => strokeW = Mathf.Max(0.001f, v), StrokeStep); break;
                case "Dash": BindNumeric(row, () => dash, v => dash = Mathf.Max(0.001f, v), DashStep); break;
                case "Gap": BindNumeric(row, () => gap, v => gap = Mathf.Max(0.001f, v), DashStep); break;
                case "Speed": BindNumeric(row, () => speed, v => speed = Mathf.Max(0f, v), SpeedStep); break;
                case "FillOrd": BindNumeric(row, () => fillOrder, v => fillOrder = Mathf.RoundToInt(v), 1f); break;
                case "OutOrd": BindNumeric(row, () => outlineOrder, v => outlineOrder = Mathf.RoundToInt(v), 1f); break;
            }
        }

        void BindNumeric(Row row, Func<float> get, Action<float> set, float step)
        {
            row.minus.onClick.AddListener(() => { set(get() - step); Apply(); });
            row.plus.onClick.AddListener(() => { set(get() + step); Apply(); });
        }

        void Apply()
        {
            if (_renderer != null)
            {
                var style = space == SelectionBoxSpace.Screen ? SelectionBoxStyle.DefaultScreen : SelectionBoxStyle.DefaultWorld;
                style.FillEnabled = fillOn && fillColor.a > 0.001f;
                style.FillColor = fillColor;
                style.StrokeEnabled = strokeOn && strokeColor.a > 0.001f;
                style.StrokeColor = strokeColor;
                style.StrokeWidth = strokeW;
                style.StrokeSpace = space == SelectionBoxSpace.Screen ? StrokeSpace.ScreenPixels : StrokeSpace.WorldUnits;
                style.LineMode = (SelectionBoxLineMode)line;
                style.CornerRadius = cornerRadius;
                style.StrokeOffset = strokeOffset;
                style.DashShape = dashShape;
                style.DashLength = dash; style.GapLength = gap;
                style.DashAnimated = anim; style.DashSpeed = speed;
                style.DashDirection = 1f; style.DashTimeSource = DashTimeSource.UnscaledDeltaTime;

                _renderer.Apply(new SelectionBoxSnapshot
                {
                    Rect = new SelectionBoxRectData { Space = space, Rect = new Rect(x, y, w, h), State = SelectionBoxState.Confirmed },
                    Style = style,
                    Layering = SelectionBoxLayering.SplitByOrder(0, fillOrder, outlineOrder),
                });
            }
            UpdateStats();            RefreshDashRows();
        }

        void UpdateStats()
        {
            if (stats != null)
                stats.text = $"Renderer: {(_renderer != null ? _renderer.GetType().Name : "(none)")}\nSpace: {space}\nRect: {x:0.#},{y:0.#},{w:0.#},{h:0.#}\nLine: {(SelectionBoxLineMode)line} Anim:{anim}\nFillOrder:{fillOrder} OutlineOrder:{outlineOrder}";

            foreach (var row in rows)
            {
                if (row.value != null)
                    row.value.text = row.key switch
                    {
                        "X" => x.ToString("0.###"), "Y" => y.ToString("0.###"),
                        "W" => w.ToString("0.###"), "H" => h.ToString("0.###"),
                        "StrokeW" => strokeW.ToString("0.###"), "Dash" => dash.ToString("0.###"),
                        "Gap" => gap.ToString("0.###"), "Speed" => speed.ToString("0.###"),
                        "Corner" => cornerRadius.ToString("0.###"), "StrokeOff" => strokeOffset.ToString("0.###"),
                        "FillOrd" => fillOrder.ToString(), "OutOrd" => outlineOrder.ToString(),
                        _ => row.value.text,
                    };
                if (row.slider != null)
                    row.slider.SetValueWithoutNotify(row.key == "FillA" ? fillColor.a : row.key == "StrokeA" ? strokeColor.a : row.slider.value);

                if (row.options == null || row.options.Length == 0) continue;
                if (row.key is "Space" or "Fill" or "Stroke" or "Line" or "Anim" or "DashShape")
                {
                    int active = row.key switch
                    {
                        "Space" => (int)space, "Fill" => fillOn ? 1 : 0, "Stroke" => strokeOn ? 1 : 0,
                        "Line" => line, "DashShape" => (int)dashShape, _ => anim ? 1 : 0,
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
                if (row.key is not ("Dash" or "Gap" or "Anim" or "Speed" or "DashShape")) continue;
                if (row.minus != null) row.minus.interactable = dashed;
                if (row.plus != null) row.plus.interactable = dashed;
                if (row.slider != null) row.slider.interactable = dashed;
                if (row.options != null) foreach (var b in row.options) b.interactable = dashed;
            }
        }

        void SetDefaultRect()
        {
            if (space == SelectionBoxSpace.Screen)
            { x = 420; y = 240; w = 520; h = 320; if (strokeW < 0.5f) strokeW = 2f; if (dash < 1f) dash = 8f; if (gap < 1f) gap = 4f; if (speed < 5f) speed = 24f; }
            else
            { x = -2f; y = -1.5f; w = 4f; h = 3f; if (strokeW > 1f) strokeW = 0.05f; if (dash > 2f) dash = 0.3f; if (gap > 2f) gap = 0.15f; if (speed > 5f) speed = 0.8f; }
        }

        void ResetDefaults()
        {
            space = SelectionBoxSpace.Screen; fillOn = true; strokeOn = true; line = 0; anim = false; fillOrder = -1; outlineOrder = 1; cornerRadius = 0f; strokeOffset = 0f; dashShape = DashShape.Basic;
            fillColor = new Color(0.27f, 0.65f, 0.35f, 0.12f); strokeColor = new Color(0.16f, 0.49f, 0.23f, 1f);
            SetDefaultRect();
        }
    }
}


