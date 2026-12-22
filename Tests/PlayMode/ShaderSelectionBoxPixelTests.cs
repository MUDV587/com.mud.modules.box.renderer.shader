using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MUD.Modules.SelectionBox.Renderer.Shader.Tests.PlayMode
{
    public sealed class ShaderSelectionBoxPixelTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        [UnityTest]
        public IEnumerator WorldXZ_Stroke_Renders_Pixels()
        {
            var shader = UnityEngine.Shader.Find(SelectionBoxMaterial.ShaderName);
            if (shader == null || !shader.isSupported) Assert.Ignore("MUD/SelectionBox/Rect shader required");

            var camGo = new GameObject("cam");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.transform.SetPositionAndRotation(new Vector3(0f, 10f, 0f), Quaternion.Euler(90f, 0f, 0f));
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            var rt = new RenderTexture(128, 128, 24);
            cam.targetTexture = rt;

            var boxGo = new GameObject("box");
            var mesh = new Mesh();
            mesh.SetVertices(new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(0.5f, -0.5f, 0) });
            mesh.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            boxGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = boxGo.AddComponent<MeshRenderer>();
            var mat = new Material(shader);
            mr.sharedMaterial = mat;

            var host = new GameObject("host");
            var r = host.AddComponent<ShaderSelectionBoxRenderer>();
            var t = typeof(ShaderSelectionBoxRenderer);
            t.GetField("targetCamera", PrivateInstance).SetValue(r, cam);
            t.GetField("boxRenderer", PrivateInstance).SetValue(r, mr);
            t.GetField("boxMaterial", PrivateInstance).SetValue(r, mat);

            var style = SelectionBoxStyle.DefaultWorld;
            style.FillEnabled = false;
            style.StrokeColor = Color.white;
            style.StrokeWidth = 0.2f;
            style.StrokeSpace = StrokeSpace.WorldUnits;
            style.LineMode = SelectionBoxLineMode.Solid;
            r.Apply(new SelectionBoxSnapshot
            {
                Rect = new SelectionBoxRectData { State = SelectionBoxState.Confirmed, Space = SelectionBoxSpace.WorldXZ, Rect = new Rect(-2f, -2f, 4f, 4f) },
                Style = style,
                Layering = SelectionBoxLayering.Default,
            });

            yield return null;
            yield return null;

            int lit = CountLitPixels(rt);

            Object.Destroy(rt);
            Object.Destroy(camGo);
            Object.Destroy(boxGo);
            Object.Destroy(host);
            Object.Destroy(mesh);
            Object.Destroy(mat);

            Assert.Greater(lit, 0, "the selection box stroke should cover some pixels");
        }

        private static int CountLitPixels(RenderTexture rt)
        {
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            int lit = 0;
            for (int y = 0; y < tex.height; y++)
                for (int x = 0; x < tex.width; x++)
                    if (tex.GetPixel(x, y).maxColorComponent > 0.2f) lit++;
            Object.Destroy(tex);
            return lit;
        }
    }
}
