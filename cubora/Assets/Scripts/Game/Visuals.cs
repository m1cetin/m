using UnityEngine;

namespace Cubora.Game
{
    /// Kodla üretilen görseller: yuvarlak kenarlı küp, butonlar, yıldızlar, daireler.
    public static class Visuals
    {
        static Mesh rounded; static Material baseMat; static Font font;

        /// 1x1x1 boyutunda, kenarları yuvarlatılmış küp.
        public static Mesh RoundedCube()
        {
            if (rounded != null) return rounded;
            const float r = 0.14f; const int n = 10;
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            Vector3[] N = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            foreach (var f in N)
            {
                Vector3 u = Mathf.Abs(f.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 v = Vector3.Cross(f, u);
                int start = verts.Count;
                for (int i = 0; i <= n; i++)
                    for (int j = 0; j <= n; j++)
                    {
                        Vector3 p = f * 0.5f + u * (i / (float)n - 0.5f) + v * (j / (float)n - 0.5f);
                        Vector3 inner = new Vector3(Mathf.Clamp(p.x, -0.5f + r, 0.5f - r), Mathf.Clamp(p.y, -0.5f + r, 0.5f - r), Mathf.Clamp(p.z, -0.5f + r, 0.5f - r));
                        Vector3 d = p - inner;
                        Vector3 nrm = d.sqrMagnitude > 1e-8f ? d.normalized : f;
                        verts.Add(d.sqrMagnitude > 1e-8f ? inner + nrm * r : p); norms.Add(nrm);
                    }
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                    {
                        int a = start + i * (n + 1) + j, b = a + n + 1, c = b + 1, e = a + 1;
                        // Üçgenin dışa bakması için sarma yönünü kontrol et
                        Vector3 pa = f * 0.5f + u * (i / (float)n) + v * (j / (float)n);
                        Vector3 pb = f * 0.5f + u * ((i + 1) / (float)n) + v * (j / (float)n);
                        Vector3 pc = f * 0.5f + u * ((i + 1) / (float)n) + v * ((j + 1) / (float)n);
                        if (Vector3.Dot(Vector3.Cross(pb - pa, pc - pa), f) > 0) { tris.AddRange(new[] { a, b, c, a, c, e }); }
                        else { tris.AddRange(new[] { a, c, b, a, e, c }); }
                    }
            }
            rounded = new Mesh { name = "RoundedCube" };
            rounded.SetVertices(verts); rounded.SetNormals(norms); rounded.SetTriangles(tris, 0);
            rounded.RecalculateBounds();
            return rounded;
        }

        /// Aktif render pipeline'ın varsayılan ışıklı malzemesinden kopya (Built-in ve URP'de çalışır).
        public static Material Mat(Color c, float gloss)
        {
            if (baseMat == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                baseMat = tmp.GetComponent<Renderer>().sharedMaterial;
                Object.Destroy(tmp);
            }
            var m = new Material(baseMat) { color = c };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", gloss);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            return m;
        }

        public static GameObject Block(Color c, float gloss, Transform parent)
        {
            var go = new GameObject("Block");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = RoundedCube();
            go.AddComponent<MeshRenderer>().material = Mat(c, gloss);
            return go;
        }

        /// Assets/Resources/Fonts/Cubora.ttf koyarsan onu kullanır, yoksa Unity'nin yerleşik fontunu.
        public static Font GetFont()
        {
            if (font != null) return font;
            font = Resources.Load<Font>("Fonts/Cubora");
#if UNITY_2022_2_OR_NEWER
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
#endif
            return font;
        }

        // ---------- 2D dokular ----------
        static Texture2D New(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        /// Dikey gradyanlı, kenarlıklı, yuvarlak köşeli kutu. GUIStyle.border = 24 ile 9 parçalı ölçeklenir.
        public static Texture2D Rounded(Color top, Color bottom, Color border, int size = 64, float radius = 22f, float borderW = 4f, float shadow = 5f)
        {
            var t = New(size, size); float half = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float body = Box(px, py - shadow * 0.5f, half, half, half - 1, half - 1 - shadow * 0.5f, radius);
                    float drop = Box(px, py, half, half - shadow * 0.5f, half - 1, half - 1 - shadow * 0.5f, radius);
                    float k = Mathf.Clamp01(py / size);
                    Color fill = Color.Lerp(bottom, top, k);
                    Color col = body < -borderW ? fill : border;
                    float aBody = Mathf.Clamp01(0.5f - body);
                    float aDrop = Mathf.Clamp01(0.5f - drop) * 0.6f;
                    Color dropC = new Color(border.r * 0.6f, border.g * 0.6f, border.b * 0.6f, aDrop);
                    Color c = Color.Lerp(dropC, col, aBody); c.a = Mathf.Max(aBody * col.a, aDrop);
                    // üst yarıya hafif parlama
                    if (body < -borderW && py > half + 4) c = Color.Lerp(c, Color.white, 0.12f);
                    t.SetPixel(x, y, c);
                }
            t.Apply(); return t;
        }

        static float Box(float px, float py, float cx, float cy, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(px - cx) - (hx - r), qy = Mathf.Abs(py - cy) - (hy - r);
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }

        public static Texture2D Circle(Color top, Color bottom, Color border, int size = 128, float borderW = 7f)
        {
            var t = New(size, size); float c = size / 2f, r = c - 2;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - c, y + 0.5f - c).magnitude - r;
                    Color col = d < -borderW ? Color.Lerp(bottom, top, y / (float)size) : border;
                    col.a *= Mathf.Clamp01(0.5f - d); t.SetPixel(x, y, col);
                }
            t.Apply(); return t;
        }

        public static Texture2D Star(Color fill, Color outline, int size = 128)
        {
            var t = New(size, size); var pts = new Vector2[10]; float c = size / 2f;
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI / 5f, rr = i % 2 == 0 ? c - 3 : (c - 3) * 0.48f;
                pts[i] = new Vector2(c + Mathf.Sin(a) * rr, c + Mathf.Cos(a) * rr - size * 0.03f);
            }
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int inside = 0, edge = 0;
                    for (int sy = 0; sy < 2; sy++) for (int sx = 0; sx < 2; sx++)
                        {
                            var p = new Vector2(x + 0.25f + sx * 0.5f, y + 0.25f + sy * 0.5f);
                            if (In(pts, p)) { inside++; if (EdgeDist(pts, p) < size * 0.05f) edge++; }
                        }
                    Color col = edge >= 2 ? outline : Color.Lerp(fill, Color.white, y > c ? 0.25f : 0f);
                    col.a = inside / 4f; t.SetPixel(x, y, col);
                }
            t.Apply(); return t;
        }

        static bool In(Vector2[] poly, Vector2 p)
        {
            bool r = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) r = !r;
            return r;
        }

        static float EdgeDist(Vector2[] poly, Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                Vector2 a = poly[j], b = poly[i], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, (a + ab * t - p).magnitude);
            }
            return best;
        }

        public static Texture2D Solid(Color c) { var t = New(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }
    }
}
