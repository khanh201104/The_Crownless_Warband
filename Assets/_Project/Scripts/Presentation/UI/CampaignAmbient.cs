using System.Collections.Generic;
using UnityEngine;

namespace CrownlessWarband.Presentation.UI
{
    // One transparent mesh per visible sector. Only the vertex shader advances time.
    internal sealed class CampaignAmbient
    {
        private enum Effect { Tree, Flame, Leaf, Spark, Water, Glow }
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly List<Vector3> points = new List<Vector3>(640);
        private readonly List<Vector2> uv = new List<Vector2>(640);
        private readonly List<Vector2> corners = new List<Vector2>(640);
        private readonly List<Vector4> motions = new List<Vector4>(640);
        private readonly List<Color32> colors = new List<Color32>(640);
        private readonly List<int> indices = new List<int>(960);
        private readonly Rect full = new Rect(0, 0, 1, 1);
        private int preset;

        public CampaignAmbient(Transform parent, float cellSize, Shader shader, Texture trees, Texture flame)
            : this(parent, Vector3.one * (cellSize / 32f), -4, shader, trees, flame) { }

        public static CampaignAmbient CreateArenaLayer(Transform parent, Vector2 size)
        {
            var shader = Resources.Load<Shader>("UI/CampaignMap/Tiles/CampaignAmbient");
            if (shader == null || !shader.isSupported) return null;
            // Inherit the background's aspect fit, below acid weather (-18) and all combat sprites.
            return new CampaignAmbient(parent, new Vector3(size.x / 832f, size.y / 448f, 1),
                -19, shader, Texture2D.whiteTexture, Texture2D.whiteTexture);
        }

        private CampaignAmbient(Transform parent, Vector3 scale, int order, Shader shader, Texture trees, Texture flame)
        {
            var layer = new GameObject("CampaignAmbient");
            layer.transform.SetParent(parent, false);
            layer.transform.localScale = scale;
            mesh = new Mesh { name = "Campaign atmosphere" };
            material = new Material(shader) { mainTexture = trees };
            material.SetTexture("_Fire", flame);
            layer.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = layer.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
        }

        public void Clear()
        {
            mesh.Clear();
            points.Clear();
            corners.Clear();
            motions.Clear();
            colors.Clear();
            uv.Clear();
            indices.Clear();
        }

        // Coordinates follow the landscape atlas at half resolution, excluding the road strip.
        private void Quad(Effect kind, float x, float y, float w, float h, Color32 tint,
            float speed, float travel, Rect rect)
        {
            int start = points.Count;
            float phase = Mathf.Repeat(x * 0.137f + y * 0.327f + start * 0.018f, 1f);
            for (int i = 0; i < 4; i++)
            {
                float u = i & 1;
                float v = i >> 1;
                points.Add(new Vector3(x - 416 + (u - 0.5f) * w, 224 - y + v * h, 0));
                uv.Add(new Vector2(rect.x + u * rect.width, rect.y + v * rect.height));
                corners.Add(new Vector2((u - 0.5f) * w, v));
                motions.Add(new Vector4((float)kind, phase, speed, travel));
                colors.Add(tint);
            }
            indices.Add(start); indices.Add(start + 2); indices.Add(start + 1);
            indices.Add(start + 1); indices.Add(start + 2); indices.Add(start + 3);
        }

        public void AddTree(Sprite tree, float x, float y, float scale)
        {
            Rect r = tree.rect;
            float w = 32 * 1.55f * scale;
            float h = w * r.height / r.width;
            Rect region = new Rect(r.x / tree.texture.width, r.y / tree.texture.height,
                r.width / tree.texture.width, r.height / tree.texture.height);
            Quad(Effect.Tree, x, y + h * 0.32f, w, h, Color.white, 0, scale * 2.6f, region);
        }

        public void Fire(float x, float y, float scale)
        {
            // Crop out the torch handle and keep the rising sparks.
            Quad(Effect.Flame, x, y, 42*scale, 70*scale, Color.white, 0.5f, 0,
                new Rect(15f/72, 44f/120, 42f/72, 70f/120));
        }

        private void Stream(float x, float y, float width, float length, bool waterfall = false)
        {
            int count = waterfall ? 12 : 16;
            for (int i = 0; i < count; i++)
            {
                float lane = Mathf.Repeat(i * 0.618f, 1f);
                Color32 color = preset == 4 && !waterfall ? new Color32(255, 141, 61, 168)
                    : new Color32(151, 248, 255, waterfall ? (byte)180 : (byte)130);
                Quad(Effect.Water, x + lane * width, y, waterfall ? 1.4f : 2 + i % 6,
                    waterfall ? 4 + i % 6 : 0.8f + lane, color, (waterfall ? 1.7f : 0.34f) + lane * 0.23f,
                    -length, full);
                if (waterfall && i % 2 == 0)
                    Quad(Effect.Spark, x + lane * width, y + length + 1, 2, 2,
                        new Color32(213, 255, 255, 210), 1.1f + lane, 5 + lane * 4, full);
            }
        }

        public void Build(int map)
        {
            preset = map;
            Fire(122, 188, 0.71f);
            switch (map)
            {
                case 1:
                    Stream(22, 40, 27, 21);
                    Stream(770, 383, 31, 25);
                    break;
                case 2:
                    Stream(400, 141, 30, 21, true);
                    Stream(398, 166, 36, 78);
                    Stream(403, 314, 27, 32, true);
                    Stream(398, 351, 32, 56);
                    Stream(410, 25, 29, 26, true);
                    break;
                case 3:
                    Stream(433, 35, 30, 39, true);
                    Stream(106, 354, 19, 48, true);
                    Stream(201, 78, 8, 25, true);
                    Stream(701, 290, 10, 38, true);
                    Stream(422, 382, 36, 48);
                    break;
                case 4:
                    Stream(654, 53, 7, 127);
                    Stream(309, 48, 13, 25, true);
                    Stream(654, 236, 7, 162);
                    Fire(645, 190, 0.44f);
                    Fire(669, 190, 0.44f);
                    Fire(113, 330, 0.62f);
                    Fire(234, 354, 0.66f);
                    Fire(422, 354, 0.7f);
                    Fire(604, 340, 0.63f);
                    Fire(694, 71, 0.64f);
                    break;
            }

            // Deterministic phases keep ambience independent of campaign RNG.
            for (int i = 0; i < 42; i++)
            {
                float x = 19 + (i * 173 % 774);
                float y = 64 + (i * 103 % 320);
                if (map == 4 || i % 3 == 0)
                {
                    var glow = map == 4 ? new Color32(255, 157, 49, 230) :
                        map == 1 ? new Color32(255, 243, 152, 220) : new Color32(133, 255, 248, 235);
                    Quad(Effect.Spark, x, y, 2, map == 4 ? 3 : 2, glow, 0.29f+i%5*0.05f, map == 4 ? 55 : 22, full);
                }
                else
                {
                    var leaf = map == 1 ? new Color32(255, (byte)(98+i%5*22), 20, 232)
                        : new Color32(245, 173, 255, 221);
                    Quad(Effect.Leaf, x, y-52, 5+i%3, 3, leaf, 0.14f+i%5*0.019f, -93, full);
                }
            }
            Upload();
        }

        public void BuildArena(int map)
        {
            preset = map;
            void Glow(float x, float y, float size, Color32 color) =>
                Quad(Effect.Glow, x, y + size / 2, size, size, color, 0.5f, 0, full);

            if (map == 2 || map == 3)
            {
                var violet = new Color32(213, 121, 255, 120);
                Glow(34, 133, 54, violet);
                Glow(795, 133, 54, violet);
                Glow(34, 416, 42, violet);
                Glow(795, 416, 42, violet);
                if (map == 2)
                {
                    // Thin cascades on the distant islands, above the rear railing.
                    for (int j = 0; j < 8; j++)
                        Quad(Effect.Water, (j % 2 == 0 ? 516 : 544) + j % 3, 74, 1, 5,
                            new Color32(144, 245, 255, 105), 0.75f + j * 0.08f, -57, full);
                }
                for (int i = 0; i < 4; i++)
                {
                    float x = i == 0 ? 88 : i == 1 ? 342 : i == 2 ? 550 : 665;
                    Glow(x, i == 2 ? 149 : 124, 36, new Color32(77, 249, 255, 108));
                    if (map == 2) continue;
                    for (int j = 0; j < 6; j++)
                        Quad(Effect.Spark, x + j*4-10, 159, 1.5f, 2, new Color32(155, 255, 254, 240),
                            0.36f+j*0.03f, i == 2 ? 30 : 62, full);
                }
            }
            else if (map == 4)
            {
                var heat = new Color32(255, 105, 17, 165);
                Glow(416, 174, 73, heat);
                for (int side = 0; side < 2; side++)
                {
                    float x = side == 0 ? 62 : 770;
                    float brazier = side == 0 ? 224 : 612;
                    Glow(x, 157, 72, heat);
                    Glow(brazier, 157, 49, heat);
                    for (int j = 0; j < 14; j++)
                    {
                        Quad(Effect.Water, x + j-7, 129, 1.3f, 3+j%5,
                            new Color32(255, 231, 77, 198), 1.25f + j*0.04f, -39, full);
                        Quad(Effect.Spark, (j % 2 == 0 ? x : brazier) + j*1.6f-11, 162, 1.7f, 2.7f,
                            new Color32(255, 177, 45, 244), 0.47f+j*0.026f, 36+j%5*7, full);
                    }
                }
            }

            // Keep most motion above the back line or beside the formation.
            for (int i = 0; i < 38; i++)
            {
                float x = 12 + i * 167 % 795;
                float y = 15 + i * 47 % 128;
                if (i % 3 == 0)
                {
                    x = i % 2 == 0 ? 20 + i * 7 % 72 : 794 - i * 7 % 72;
                    y += 123;
                }
                if (map <= 2)
                    Quad(Effect.Leaf, x, y-30, 4+i%4, 3,
                        map == 1 ? new Color32(251, (byte)(76+i%5*19), 15, 235) : new Color32(239, 181, 255, 211),
                        0.16f+i%5*0.02f, -105, full);
                else
                    Quad(Effect.Spark, x, y+25, 2, 2+i%2,
                        map == 3 ? new Color32(241, 198, 255, 223) : new Color32(255, 160, 43, 218),
                        0.28f+i%5*0.04f, 48, full);
            }
            Upload();
        }

        private void Upload()
        {
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, motions);
            mesh.SetUVs(2, corners);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(940, 580, 2));
            material.SetFloat("_StartTime", Time.time);
        }
    }
}
