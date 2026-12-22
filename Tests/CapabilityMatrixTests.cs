using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using MUD.Modules.SelectionBox;

namespace MUD.Modules.SelectionBox.Renderer.Shader.Tests
{
    public sealed class CapabilityMatrixTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        [Test]
        public void Supports_Exact_Matrix()
        {
            var go = new GameObject("SelectionBoxCapabilityTest");
            var r = go.AddComponent<ShaderSelectionBoxRenderer>();
            try
            {
                var expected = new[]
                {
                    SelectionBoxFeature.Screen,
                    SelectionBoxFeature.WorldXZ,
                    SelectionBoxFeature.Fill,
                    SelectionBoxFeature.Stroke,
                    SelectionBoxFeature.CornerRadius,
                    SelectionBoxFeature.DashedStroke,
                    SelectionBoxFeature.AnimatedDash,
                    SelectionBoxFeature.ScreenPixelStroke,
                    SelectionBoxFeature.WorldUnitStroke,
                    SelectionBoxFeature.Layering, SelectionBoxFeature.StrokeOffset, SelectionBoxFeature.DashShape,
                };

                foreach (SelectionBoxFeature f in System.Enum.GetValues(typeof(SelectionBoxFeature)))
                {
                    if (f == SelectionBoxFeature.None) continue;
                    bool want = System.Array.IndexOf(expected, f) >= 0;
                    Assert.AreEqual(want, r.Supports(f), f.ToString());
                }

                Assert.IsTrue(r.Supports(SelectionBoxFeature.Screen | SelectionBoxFeature.Stroke));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Visibility_Follows_Snapshot_And_SetVisible_Gate()
        {
            var go = new GameObject("ShaderSelectionBoxRendererTest");
            var r = go.AddComponent<ShaderSelectionBoxRenderer>();
            try
            {
                var style = SelectionBoxStyle.DefaultScreen;
                var visible = new SelectionBoxSnapshot
                {
                    Rect = new SelectionBoxRectData { State = SelectionBoxState.Dragging, Space = SelectionBoxSpace.Screen, Rect = new Rect(0f, 0f, 10f, 10f) },
                    Style = style,
                    Layering = SelectionBoxLayering.Default,
                };
                Assert.IsFalse(r.IsVisible);
                r.Apply(visible);
                Assert.IsTrue(r.IsVisible);
                r.SetVisible(false);
                Assert.IsFalse(r.IsVisible);
                r.SetVisible(true);
                Assert.IsTrue(r.IsVisible);
                r.Apply(SelectionBoxSnapshot.Hidden);
                Assert.IsFalse(r.IsVisible);
                r.SetVisible(true);
                Assert.IsFalse(r.IsVisible);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Dispose_DoesNotDestroyHost_And_RestoresBoxRenderer()
        {
            var shader = UnityEngine.Shader.Find(SelectionBoxMaterial.ShaderName);
            if (shader == null || !shader.isSupported) Assert.Ignore("MUD/SelectionBox/Rect shader required");

            var host = new GameObject("ShaderSelectionBoxRendererDisposeTest");
            var boxGo = new GameObject("ShaderSelectionBoxRendererDisposeTestBox");
            var camGo = new GameObject("ShaderSelectionBoxRendererDisposeTestCamera");
            var r = host.AddComponent<ShaderSelectionBoxRenderer>();
            var mr = boxGo.AddComponent<MeshRenderer>();
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            var material = new Material(shader);
            mr.sharedMaterial = material;
            try
            {
                var t = typeof(ShaderSelectionBoxRenderer);
                t.GetField("targetCamera", PrivateInstance).SetValue(r, cam);
                t.GetField("boxRenderer", PrivateInstance).SetValue(r, mr);
                t.GetField("boxMaterial", PrivateInstance).SetValue(r, material);

                r.Apply(new SelectionBoxSnapshot
                {
                    Rect = new SelectionBoxRectData { State = SelectionBoxState.Dragging, Space = SelectionBoxSpace.Screen, Rect = new Rect(0f, 0f, 100f, 100f) },
                    Style = SelectionBoxStyle.DefaultScreen,
                    Layering = SelectionBoxLayering.Default,
                });
                Assert.IsTrue(mr.enabled);
                Assert.AreNotSame(material, mr.sharedMaterial);

                r.Dispose();

                Assert.IsTrue(host != null, "Dispose must not destroy the host GameObject");
                Assert.IsFalse(r.IsVisible);
                Assert.IsFalse(mr.enabled);
                Assert.AreSame(material, mr.sharedMaterial);
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(boxGo);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(material);
            }
        }
    }
}


