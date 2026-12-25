using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using MUD.Modules.Box;

namespace MUD.Modules.Box.Renderer.Shader.Tests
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
                    BoxFeature.Screen,
                    BoxFeature.WorldXZ,
                    BoxFeature.Fill,
                    BoxFeature.Stroke,
                    BoxFeature.CornerRadius,
                    BoxFeature.DashedStroke,
                    BoxFeature.AnimatedDash,
                    BoxFeature.ScreenPixelStroke,
                    BoxFeature.WorldUnitStroke,
                    BoxFeature.Layering, BoxFeature.StrokeOffset, BoxFeature.DashShape,
                };

                foreach (BoxFeature f in System.Enum.GetValues(typeof(BoxFeature)))
                {
                    if (f == BoxFeature.None) continue;
                    bool want = System.Array.IndexOf(expected, f) >= 0;
                    Assert.AreEqual(want, r.Supports(f), f.ToString());
                }

                Assert.IsTrue(r.Supports(BoxFeature.Screen | BoxFeature.Stroke));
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
                var style = BoxStyle.DefaultScreen;
                var visible = new BoxSnapshot
                {
                    Rect = new BoxRectData { State = BoxState.Dragging, Space = BoxSpace.Screen, Rect = new Rect(0f, 0f, 10f, 10f) },
                    Style = style,
                    Layering = BoxLayering.Default,
                };
                Assert.IsFalse(r.IsVisible);
                r.Apply(visible);
                Assert.IsTrue(r.IsVisible);
                r.SetVisible(false);
                Assert.IsFalse(r.IsVisible);
                r.SetVisible(true);
                Assert.IsTrue(r.IsVisible);
                r.Apply(BoxSnapshot.Hidden);
                Assert.IsFalse(r.IsVisible);
                r.SetVisible(true);
                Assert.IsFalse(r.IsVisible);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Dispose_DoesNotDestroyHost_And_RestoresBoxRenderer()
        {
            var shader = UnityEngine.Shader.Find(BoxMaterial.ShaderName);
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

                r.Apply(new BoxSnapshot
                {
                    Rect = new BoxRectData { State = BoxState.Dragging, Space = BoxSpace.Screen, Rect = new Rect(0f, 0f, 100f, 100f) },
                    Style = BoxStyle.DefaultScreen,
                    Layering = BoxLayering.Default,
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

        [Test]
        public void OnEnable_Hides_When_Hidden_And_Restores_When_Visible()
        {
            var shader = UnityEngine.Shader.Find(BoxMaterial.ShaderName);
            if (shader == null || !shader.isSupported) Assert.Ignore("MUD/SelectionBox/Rect shader required");

            var host = new GameObject("ShaderSelectionBoxRendererEnableTest");
            var boxGo = new GameObject("ShaderSelectionBoxRendererEnableTestBox");
            var camGo = new GameObject("ShaderSelectionBoxRendererEnableTestCamera");
            var r = host.AddComponent<ShaderSelectionBoxRenderer>();
            var mr = boxGo.AddComponent<MeshRenderer>();
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            var material = new Material(shader);
            mr.sharedMaterial = material;
            mr.enabled = true;
            try
            {
                var t = typeof(ShaderSelectionBoxRenderer);
                t.GetField("targetCamera", PrivateInstance).SetValue(r, cam);
                t.GetField("boxRenderer", PrivateInstance).SetValue(r, mr);
                t.GetField("boxMaterial", PrivateInstance).SetValue(r, material);
                var onEnable = t.GetMethod("OnEnable", PrivateInstance);
                var onDisable = t.GetMethod("OnDisable", PrivateInstance);

                // Default snapshot is hidden: enabling the component must hide the MeshRenderer.
                onEnable.Invoke(r, null);
                Assert.IsFalse(mr.enabled, "hidden snapshot must disable the MeshRenderer on enable");

                r.Apply(new BoxSnapshot
                {
                    Rect = new BoxRectData { State = BoxState.Dragging, Space = BoxSpace.Screen, Rect = new Rect(0f, 0f, 100f, 100f) },
                    Style = BoxStyle.DefaultScreen,
                    Layering = BoxLayering.Default,
                });
                Assert.IsTrue(mr.enabled);

                // Disabling the component restores the MeshRenderer, so re-enabling while the box is
                // still visible must make it visible again without waiting for another Apply.
                onDisable.Invoke(r, null);
                Assert.IsFalse(mr.enabled);
                onEnable.Invoke(r, null);
                Assert.IsTrue(mr.enabled, "re-enabling while visible must restore the MeshRenderer");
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


