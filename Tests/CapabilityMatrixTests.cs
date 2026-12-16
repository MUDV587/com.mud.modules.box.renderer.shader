using NUnit.Framework;
using UnityEngine;
using MUD.Modules.SelectionBox;

namespace MUD.Modules.SelectionBox.Render.Shader.Tests
{
    public sealed class CapabilityMatrixTests
    {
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
    }
}


