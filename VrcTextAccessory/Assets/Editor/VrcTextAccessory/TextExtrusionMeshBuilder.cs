using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace VrcTextAccessory
{
    public class TextAccessoryMeshData
    {
        public Mesh mesh;
        public Texture2D texture;
    }

    /// <summary>
    /// 文字グリフから前面・背面・側面をまとめた単一メッシュと、表面・側面の色を管理する単一テクスチャを生成する。
    /// </summary>
    public static class TextExtrusionMeshBuilder
    {
        const int GridResolution = 64;
        const int SideStripHeight = 4;

        public static TextAccessoryMeshData Build(TextMeshPro textMesh, TMP_FontAsset fontAsset, float thickness, bool roundEdges, float bevelMeters, float sideShade)
        {
            if (fontAsset == null || fontAsset.atlasTextures == null || fontAsset.atlasTextures.Length == 0)
                return null;

            TMP_TextInfo textInfo = textMesh.textInfo;
            if (textInfo == null || textInfo.characterCount == 0)
                return null;

            AtlasTextureData atlas = BuildAtlasTexture(fontAsset, sideShade);
            if (atlas == null)
                return null;

            int atlasCount = fontAsset.atlasTextures.Length;
            var atlasCache = new Dictionary<int, AtlasData>();
            var segments = new List<Segment>();
            var quads = new List<GlyphQuad>();

            for (int i = 0; i < textInfo.characterCount; i++)
            {
                TMP_CharacterInfo characterInfo = textInfo.characterInfo[i];
                if (!characterInfo.isVisible)
                    continue;

                int atlasIndex = 0;
                if (characterInfo.textElement != null && characterInfo.textElement.glyph != null)
                    atlasIndex = characterInfo.textElement.glyph.atlasIndex;
                if (atlasIndex < 0 || atlasIndex >= atlasCount)
                    atlasIndex = 0;

                quads.Add(new GlyphQuad
                {
                    bl = characterInfo.vertex_BL.position,
                    br = characterInfo.vertex_BR.position,
                    tl = characterInfo.vertex_TL.position,
                    tr = characterInfo.vertex_TR.position,
                    uvBL = atlas.RemapUv(atlasIndex, characterInfo.vertex_BL.uv),
                    uvBR = atlas.RemapUv(atlasIndex, characterInfo.vertex_BR.uv),
                    uvTL = atlas.RemapUv(atlasIndex, characterInfo.vertex_TL.uv),
                    uvTR = atlas.RemapUv(atlasIndex, characterInfo.vertex_TR.uv),
                });

                AtlasData atlasData;
                if (!atlasCache.TryGetValue(atlasIndex, out atlasData))
                {
                    Texture2D texture = fontAsset.atlasTextures[atlasIndex];
                    if (texture == null)
                    {
                        atlasCache[atlasIndex] = null;
                        continue;
                    }

                    atlasData = new AtlasData
                    {
                        pixels = texture.GetPixels32(),
                        width = texture.width,
                        height = texture.height,
                    };
                    atlasCache[atlasIndex] = atlasData;
                }

                if (atlasData != null)
                    ExtractSegments(characterInfo, atlasData, segments);
            }

            if (quads.Count == 0)
            {
                UnityEngine.Object.DestroyImmediate(atlas.texture);
                return null;
            }

            Mesh faceMesh = BuildFaceMesh(quads, thickness);
            Mesh sideMesh = null;
            if (thickness > 0f && segments.Count > 0)
            {
                sideMesh = (roundEdges && bevelMeters > 0f)
                    ? BuildBevelMesh(segments, thickness, bevelMeters)
                    : BuildMesh(segments, thickness);
                ApplyUniformUv(sideMesh, atlas.sideUv);
            }

            Mesh combined = CombineMeshes(faceMesh, sideMesh);
            combined.name = "TextAccessoryMesh";

            return new TextAccessoryMeshData
            {
                mesh = combined,
                texture = atlas.texture,
            };
        }

        class AtlasTextureData
        {
            public Texture2D texture;
            public Vector2 sideUv;
            public int[] widths;
            public int[] heights;
            public int[] offsetsY;
            public int finalWidth;
            public int finalHeight;

            public Vector2 RemapUv(int atlasIndex, Vector2 uv)
            {
                if (widths == null || atlasIndex < 0 || atlasIndex >= widths.Length || widths[atlasIndex] <= 0 || heights[atlasIndex] <= 0)
                    return sideUv;

                return new Vector2(
                    uv.x * widths[atlasIndex] / finalWidth,
                    (uv.y * heights[atlasIndex] + offsetsY[atlasIndex]) / finalHeight);
            }
        }

        static AtlasTextureData BuildAtlasTexture(TMP_FontAsset fontAsset, float sideShade)
        {
            Texture2D[] atlasTextures = fontAsset.atlasTextures;
            int atlasCount = atlasTextures.Length;
            int[] widths = new int[atlasCount];
            int[] heights = new int[atlasCount];
            int[] offsetsY = new int[atlasCount];
            int finalWidth = 1;
            int totalAtlasHeight = 0;

            for (int k = 0; k < atlasCount; k++)
            {
                Texture2D texture = atlasTextures[k];
                if (texture == null)
                    continue;

                widths[k] = texture.width;
                heights[k] = texture.height;
                offsetsY[k] = totalAtlasHeight;
                totalAtlasHeight += texture.height;
                if (texture.width > finalWidth)
                    finalWidth = texture.width;
            }

            if (totalAtlasHeight <= 0)
                return null;

            int finalHeight = totalAtlasHeight + SideStripHeight;
            var finalPixels = new Color32[finalWidth * finalHeight];
            for (int i = 0; i < finalPixels.Length; i++)
                finalPixels[i] = new Color32(255, 255, 255, 0);

            // 各 SDF アトラスのアルファ（距離場）を 1 枚の RGBA テクスチャへ縦に詰める
            for (int k = 0; k < atlasCount; k++)
            {
                Texture2D texture = atlasTextures[k];
                if (texture == null)
                    continue;

                Color32[] source = texture.GetPixels32();
                int width = widths[k];
                int height = heights[k];
                int offsetY = offsetsY[k];
                for (int y = 0; y < height; y++)
                {
                    int sourceRow = y * width;
                    int destinationRow = (offsetY + y) * finalWidth;
                    for (int x = 0; x < width; x++)
                    {
                        // SDF の距離値をグリフのマスク（内側=1、外側=0）へ変換して格納する。
                        // 距離値のままだと透過シェーダーで前面だけ薄く透け、側面と不透明度が揃わない。
                        float sdf = source[sourceRow + x].a / 255f;
                        float glyphMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.49f, 0.51f, sdf));
                        finalPixels[destinationRow + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(glyphMask * 255f));
                    }
                }
            }

            // 側面用の不透明カラー領域
            byte sideByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(sideShade) * 255f);
            var sidePixel = new Color32(sideByte, sideByte, sideByte, 255);
            for (int y = totalAtlasHeight; y < finalHeight; y++)
            {
                int row = y * finalWidth;
                for (int x = 0; x < finalWidth; x++)
                    finalPixels[row + x] = sidePixel;
            }

            Texture2D finalTexture = new Texture2D(finalWidth, finalHeight, TextureFormat.RGBA32, false);
            finalTexture.name = "TextAccessoryTexture";
            finalTexture.wrapMode = TextureWrapMode.Clamp;
            finalTexture.filterMode = FilterMode.Bilinear;
            finalTexture.SetPixels32(finalPixels);
            finalTexture.Apply(false, false);

            return new AtlasTextureData
            {
                texture = finalTexture,
                sideUv = new Vector2(0.5f, (totalAtlasHeight + SideStripHeight * 0.5f) / finalHeight),
                widths = widths,
                heights = heights,
                offsetsY = offsetsY,
                finalWidth = finalWidth,
                finalHeight = finalHeight,
            };
        }

        class AtlasData
        {
            public Color32[] pixels;
            public int width;
            public int height;
        }

        struct Segment
        {
            public Vector3 a;
            public Vector3 b;
        }

        struct GlyphQuad
        {
            public Vector3 bl;
            public Vector3 br;
            public Vector3 tl;
            public Vector3 tr;
            public Vector2 uvBL;
            public Vector2 uvBR;
            public Vector2 uvTL;
            public Vector2 uvTR;
        }

        static Mesh BuildFaceMesh(List<GlyphQuad> quads, float thickness)
        {
            var vertices = new List<Vector3>(quads.Count * 8);
            var normals = new List<Vector3>(quads.Count * 8);
            var uvs = new List<Vector2>(quads.Count * 8);
            var triangles = new List<int>(quads.Count * 12);
            bool hasBack = thickness > 0f;

            foreach (GlyphQuad quad in quads)
            {
                // 表面 (Text)
                int frontBase = vertices.Count;
                vertices.Add(new Vector3(quad.bl.x, quad.bl.y, 0f));
                vertices.Add(new Vector3(quad.tl.x, quad.tl.y, 0f));
                vertices.Add(new Vector3(quad.tr.x, quad.tr.y, 0f));
                vertices.Add(new Vector3(quad.br.x, quad.br.y, 0f));
                for (int k = 0; k < 4; k++)
                    normals.Add(new Vector3(0f, 0f, -1f));
                uvs.Add(quad.uvBL);
                uvs.Add(quad.uvTL);
                uvs.Add(quad.uvTR);
                uvs.Add(quad.uvBR);
                triangles.Add(frontBase);
                triangles.Add(frontBase + 1);
                triangles.Add(frontBase + 2);
                triangles.Add(frontBase);
                triangles.Add(frontBase + 2);
                triangles.Add(frontBase + 3);

                if (hasBack)
                {
                    // 背面 (TextBack)
                    int backBase = vertices.Count;
                    vertices.Add(new Vector3(quad.bl.x, quad.bl.y, thickness));
                    vertices.Add(new Vector3(quad.tl.x, quad.tl.y, thickness));
                    vertices.Add(new Vector3(quad.tr.x, quad.tr.y, thickness));
                    vertices.Add(new Vector3(quad.br.x, quad.br.y, thickness));
                    for (int k = 0; k < 4; k++)
                        normals.Add(new Vector3(0f, 0f, 1f));
                    uvs.Add(quad.uvBL);
                    uvs.Add(quad.uvTL);
                    uvs.Add(quad.uvTR);
                    uvs.Add(quad.uvBR);
                    triangles.Add(backBase);
                    triangles.Add(backBase + 2);
                    triangles.Add(backBase + 1);
                    triangles.Add(backBase);
                    triangles.Add(backBase + 3);
                    triangles.Add(backBase + 2);
                }
            }

            var mesh = new Mesh();
            mesh.name = "TextAccessoryFaces";
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void ApplyUniformUv(Mesh mesh, Vector2 uv)
        {
            if (mesh == null)
                return;

            var uvs = new Vector2[mesh.vertexCount];
            for (int i = 0; i < uvs.Length; i++)
                uvs[i] = uv;
            mesh.uv = uvs;
        }

        static Mesh CombineMeshes(Mesh faceMesh, Mesh sideMesh)
        {
            if (sideMesh == null)
                return faceMesh;

            var combine = new CombineInstance[2];
            combine[0].mesh = faceMesh;
            combine[0].transform = Matrix4x4.identity;
            combine[1].mesh = sideMesh;
            combine[1].transform = Matrix4x4.identity;

            var combined = new Mesh();
            combined.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            combined.CombineMeshes(combine, true, true);
            combined.RecalculateBounds();
            UnityEngine.Object.DestroyImmediate(faceMesh);
            UnityEngine.Object.DestroyImmediate(sideMesh);
            return combined;
        }

        static void ExtractSegments(TMP_CharacterInfo ci, AtlasData atlas, List<Segment> segments)
        {
            Vector3 pBL = ci.vertex_BL.position;
            Vector3 pTL = ci.vertex_TL.position;
            Vector3 pTR = ci.vertex_TR.position;
            Vector3 pBR = ci.vertex_BR.position;

            Vector2 uvBL = ci.vertex_BL.uv;
            Vector2 uvTL = ci.vertex_TL.uv;
            Vector2 uvTR = ci.vertex_TR.uv;
            Vector2 uvBR = ci.vertex_BR.uv;

            Vector2 ToUv(Vector2 p)
            {
                return Vector2.Lerp(Vector2.Lerp(uvBL, uvBR, p.x), Vector2.Lerp(uvTL, uvTR, p.x), p.y);
            }

            void AddOriented(Vector2 a, Vector2 b)
            {
                Vector2 mid = (a + b) * 0.5f;
                Vector2 dir = b - a;
                Vector2 left = new Vector2(-dir.y, dir.x);
                if (left.sqrMagnitude < 1e-12f)
                {
                    segments.Add(new Segment
                    {
                        a = Position(a, pBL, pBR, pTL, pTR),
                        b = Position(b, pBL, pBR, pTL, pTR),
                    });
                    return;
                }
                left.Normalize();
                const float eps = 0.02f;
                float alphaLeft = SampleSdf(atlas, ToUv(mid + left * eps));
                float alphaRight = SampleSdf(atlas, ToUv(mid - left * eps));
                if (alphaLeft < alphaRight)
                {
                    Vector2 tmp = a;
                    a = b;
                    b = tmp;
                }
                segments.Add(new Segment
                {
                    a = Position(a, pBL, pBR, pTL, pTR),
                    b = Position(b, pBL, pBR, pTL, pTR),
                });
            }

            int n = GridResolution;
            int lineSize = n + 1;
            float[] values = new float[lineSize * lineSize];

            for (int j = 0; j <= n; j++)
            {
                float v = j / (float)n;
                for (int i = 0; i <= n; i++)
                {
                    float u = i / (float)n;
                    values[j * lineSize + i] = SampleSdf(atlas, ToUv(new Vector2(u, v))) - 0.5f;
                }
            }

            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    float f0 = values[j * lineSize + i];
                    float f1 = values[j * lineSize + i + 1];
                    float f2 = values[(j + 1) * lineSize + i + 1];
                    float f3 = values[(j + 1) * lineSize + i];

                    Vector2 c0 = new Vector2(i / (float)n, j / (float)n);
                    Vector2 c1 = new Vector2((i + 1) / (float)n, j / (float)n);
                    Vector2 c2 = new Vector2((i + 1) / (float)n, (j + 1) / (float)n);
                    Vector2 c3 = new Vector2(i / (float)n, (j + 1) / (float)n);

                    bool in0 = f0 > 0f;
                    bool in1 = f1 > 0f;
                    bool in2 = f2 > 0f;
                    bool in3 = f3 > 0f;
                    int mask = (in0 ? 1 : 0) | (in1 ? 2 : 0) | (in2 ? 4 : 0) | (in3 ? 8 : 0);
                    if (mask == 0 || mask == 15)
                        continue;

                    var crossings = new List<Vector2>(4);
                    if (in0 != in1) crossings.Add(EdgeCross(c0, c1, f0, f1));
                    if (in1 != in2) crossings.Add(EdgeCross(c1, c2, f1, f2));
                    if (in2 != in3) crossings.Add(EdgeCross(c2, c3, f2, f3));
                    if (in3 != in0) crossings.Add(EdgeCross(c3, c0, f3, f0));

                    if (crossings.Count == 2)
                    {
                        AddOriented(crossings[0], crossings[1]);
                    }
                    else if (crossings.Count == 4)
                    {
                        AddOriented(crossings[0], crossings[1]);
                        AddOriented(crossings[2], crossings[3]);
                    }
                }
            }
        }

        static Vector2 EdgeCross(Vector2 a, Vector2 b, float fa, float fb)
        {
            float t = fa / (fa - fb);
            return Vector2.Lerp(a, b, t);
        }

        static Vector3 Position(Vector2 uv, Vector3 pBL, Vector3 pBR, Vector3 pTL, Vector3 pTR)
        {
            Vector3 bottom = Vector3.Lerp(pBL, pBR, uv.x);
            Vector3 top = Vector3.Lerp(pTL, pTR, uv.x);
            return Vector3.Lerp(bottom, top, uv.y);
        }

        static Mesh BuildBevelMesh(List<Segment> segments, float thickness, float bevelMeters)
        {
            float bevel = Mathf.Clamp(bevelMeters, 0f, thickness * 0.5f);
            if (bevel <= 1e-6f)
                return BuildMesh(segments, thickness);

            var loops = new List<List<Vector2>>();
            BuildLoops(segments, loops);
            if (loops.Count == 0)
                return BuildMesh(segments, thickness);

            // 前後のエッジを丸める断面プロファイル (x = z, y = XY 方向のオフセット)
            // 両端には内向きのリップを追加し、TMP の半透明エッジ越しに背景が見えないようにする
            const int steps = 3;
            float lipZ = Mathf.Min(0.0002f, thickness * 0.05f);
            lipZ = Mathf.Min(lipZ, bevel * 0.5f);
            float lipInset = Mathf.Min(0.002f, bevel);

            var profile = new List<Vector2>();
            profile.Add(new Vector2(lipZ, -lipInset));
            profile.Add(new Vector2(0f, 0f));
            for (int k = 1; k <= steps; k++)
            {
                float s = k / (float)steps;
                profile.Add(new Vector2(bevel * s, bevel * Mathf.Sin(s * Mathf.PI * 0.5f)));
            }
            float midEndZ = thickness - bevel;
            if (midEndZ > bevel + 1e-6f)
                profile.Add(new Vector2(midEndZ, bevel));
            for (int k = 1; k <= steps; k++)
            {
                float s = k / (float)steps;
                profile.Add(new Vector2(midEndZ + bevel * s, bevel * Mathf.Cos(s * Mathf.PI * 0.5f)));
            }
            profile.Add(new Vector2(thickness - lipZ, -lipInset));

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();

            foreach (List<Vector2> loop in loops)
            {
                int count = loop.Count;
                if (count < 3)
                    continue;

                Vector2[] loopNormals = new Vector2[count];
                for (int i = 0; i < count; i++)
                {
                    Vector2 prev = loop[(i - 1 + count) % count];
                    Vector2 cur = loop[i];
                    Vector2 next = loop[(i + 1) % count];
                    Vector2 dPrev = cur - prev;
                    Vector2 dNext = next - cur;
                    if (dPrev.sqrMagnitude < 1e-12f) dPrev = dNext;
                    if (dNext.sqrMagnitude < 1e-12f) dNext = dPrev;
                    dPrev.Normalize();
                    dNext.Normalize();
                    Vector2 nPrev = new Vector2(dPrev.y, -dPrev.x);
                    Vector2 nNext = new Vector2(dNext.y, -dNext.x);
                    Vector2 n = nPrev + nNext;
                    if (n.sqrMagnitude < 1e-8f) n = nNext;
                    n.Normalize();
                    loopNormals[i] = n;
                }

                int ringCount = profile.Count;
                int baseIndex = vertices.Count;

                // プロファイル接線から各リングの法線を求める（ベベル面に Z 成分を持たせる）
                float[] ringNormalOut = new float[ringCount];
                float[] ringNormalZ = new float[ringCount];
                for (int r = 0; r < ringCount; r++)
                {
                    int prev = Mathf.Max(0, r - 1);
                    int next = Mathf.Min(ringCount - 1, r + 1);
                    float dz = profile[next].x - profile[prev].x;
                    float dOffset = profile[next].y - profile[prev].y;
                    float len = Mathf.Sqrt(dz * dz + dOffset * dOffset);
                    if (len < 1e-8f)
                    {
                        ringNormalOut[r] = 1f;
                        ringNormalZ[r] = 0f;
                    }
                    else
                    {
                        ringNormalOut[r] = dz / len;
                        ringNormalZ[r] = -dOffset / len;
                    }
                }

                for (int r = 0; r < ringCount; r++)
                {
                    float z = profile[r].x;
                    float offset = profile[r].y;
                    for (int i = 0; i < count; i++)
                    {
                        Vector2 p = loop[i] + loopNormals[i] * offset;
                        vertices.Add(new Vector3(p.x, p.y, z));
                        Vector3 normal = new Vector3(
                            loopNormals[i].x * ringNormalOut[r],
                            loopNormals[i].y * ringNormalOut[r],
                            ringNormalZ[r]);
                        if (normal.sqrMagnitude < 1e-8f)
                            normal = new Vector3(loopNormals[i].x, loopNormals[i].y, 0f);
                        normals.Add(normal.normalized);
                    }
                }
                for (int r = 0; r < ringCount - 1; r++)
                {
                    int ringA = baseIndex + r * count;
                    int ringB = baseIndex + (r + 1) * count;
                    for (int i = 0; i < count; i++)
                    {
                        int next = (i + 1) % count;
                        int a = ringA + i;
                        int b = ringA + next;
                        int c = ringB + next;
                        int d = ringB + i;
                        triangles.Add(a);
                        triangles.Add(b);
                        triangles.Add(c);
                        triangles.Add(a);
                        triangles.Add(c);
                        triangles.Add(d);
                    }
                }
            }

            if (triangles.Count == 0)
                return BuildMesh(segments, thickness);

            var mesh = new Mesh();
            mesh.name = "TextExtrusion";
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void BuildLoops(List<Segment> segments, List<List<Vector2>> loops)
        {
            int n = segments.Count;
            var keysA = new long[n];
            var keysB = new long[n];
            var points = new Dictionary<long, Vector2>();
            var adjacency = new Dictionary<long, List<int>>();

            for (int i = 0; i < n; i++)
            {
                keysA[i] = PointKey(segments[i].a);
                keysB[i] = PointKey(segments[i].b);
                if (!points.ContainsKey(keysA[i]))
                    points[keysA[i]] = new Vector2(segments[i].a.x, segments[i].a.y);
                if (!points.ContainsKey(keysB[i]))
                    points[keysB[i]] = new Vector2(segments[i].b.x, segments[i].b.y);
                AddAdjacency(adjacency, keysA[i], i);
                AddAdjacency(adjacency, keysB[i], i);
            }

            var used = new bool[n];
            for (int start = 0; start < n; start++)
            {
                if (used[start])
                    continue;

                var loop = new List<Vector2>();
                int seg = start;
                long startKey = keysA[seg];

                while (seg >= 0 && !used[seg])
                {
                    used[seg] = true;
                    loop.Add(points[keysA[seg]]);
                    long nextKey = keysB[seg];
                    if (nextKey == startKey)
                        break;

                    int nextSeg = -1;
                    List<int> candidates;
                    if (adjacency.TryGetValue(nextKey, out candidates))
                    {
                        for (int k = 0; k < candidates.Count; k++)
                        {
                            int cand = candidates[k];
                            if (!used[cand])
                            {
                                nextSeg = cand;
                                break;
                            }
                        }
                    }

                    if (nextSeg < 0)
                        break;

                    if (keysA[nextSeg] != nextKey)
                    {
                        long tmp = keysA[nextSeg];
                        keysA[nextSeg] = keysB[nextSeg];
                        keysB[nextSeg] = tmp;
                    }
                    seg = nextSeg;
                }

                if (loop.Count >= 3)
                    loops.Add(SimplifyLoop(loop));
            }
        }

        static void AddAdjacency(Dictionary<long, List<int>> adjacency, long key, int segmentIndex)
        {
            List<int> list;
            if (!adjacency.TryGetValue(key, out list))
            {
                list = new List<int>();
                adjacency[key] = list;
            }
            list.Add(segmentIndex);
        }

        static long PointKey(Vector3 p)
        {
            long x = (long)System.Math.Round(p.x * 100000.0);
            long y = (long)System.Math.Round(p.y * 100000.0);
            return (x << 32) | (y & 0xFFFFFFFFL);
        }

        static List<Vector2> SimplifyLoop(List<Vector2> loop)
        {
            const float tolerance = 0.00015f;
            var result = new List<Vector2>(loop);
            bool changed = true;
            int guard = 0;
            while (changed && result.Count > 4 && guard++ < 10)
            {
                changed = false;
                for (int i = result.Count - 1; i >= 0 && result.Count > 3; i--)
                {
                    Vector2 prev = result[(i - 1 + result.Count) % result.Count];
                    Vector2 cur = result[i];
                    Vector2 next = result[(i + 1) % result.Count];
                    Vector2 ab = next - prev;
                    float len = ab.magnitude;
                    float dist = len < 1e-8f ? (cur - prev).magnitude
                        : Mathf.Abs((cur.x - prev.x) * ab.y - (cur.y - prev.y) * ab.x) / len;
                    if (dist < tolerance && Vector2.Dot(cur - prev, next - cur) > 0f)
                    {
                        result.RemoveAt(i);
                        changed = true;
                    }
                }
            }
            return result;
        }

        static float SampleSdf(AtlasData atlas, Vector2 uv)
        {
            float fx = Mathf.Clamp01(uv.x) * (atlas.width - 1);
            float fy = Mathf.Clamp01(uv.y) * (atlas.height - 1);
            int x0 = Mathf.FloorToInt(fx);
            int y0 = Mathf.FloorToInt(fy);
            int x1 = Mathf.Min(x0 + 1, atlas.width - 1);
            int y1 = Mathf.Min(y0 + 1, atlas.height - 1);
            float tx = fx - x0;
            float ty = fy - y0;

            float a00 = atlas.pixels[y0 * atlas.width + x0].a / 255f;
            float a10 = atlas.pixels[y0 * atlas.width + x1].a / 255f;
            float a01 = atlas.pixels[y1 * atlas.width + x0].a / 255f;
            float a11 = atlas.pixels[y1 * atlas.width + x1].a / 255f;
            return Mathf.Lerp(Mathf.Lerp(a00, a10, tx), Mathf.Lerp(a01, a11, tx), ty);
        }

        static Mesh BuildMesh(List<Segment> segments, float thickness)
        {
            int segCount = segments.Count;
            var vertices = new List<Vector3>(segCount * 4);
            var normals = new List<Vector3>(segCount * 4);
            var triangles = new List<int>(segCount * 12);

            for (int i = 0; i < segCount; i++)
            {
                Segment seg = segments[i];
                int v = vertices.Count;

                vertices.Add(new Vector3(seg.a.x, seg.a.y, 0f));
                vertices.Add(new Vector3(seg.b.x, seg.b.y, 0f));
                vertices.Add(new Vector3(seg.a.x, seg.a.y, thickness));
                vertices.Add(new Vector3(seg.b.x, seg.b.y, thickness));

                Vector3 normal = new Vector3(seg.b.y - seg.a.y, -(seg.b.x - seg.a.x), 0f).normalized;
                normals.Add(normal);
                normals.Add(normal);
                normals.Add(normal);
                normals.Add(normal);

                // 外向き法線に合う面だけを出力する。両面分を出すと透過時に
                // 壁が二重にブレンドされて不透明度が場所によって変わってしまう。
                triangles.Add(v + 0);
                triangles.Add(v + 1);
                triangles.Add(v + 2);
                triangles.Add(v + 1);
                triangles.Add(v + 3);
                triangles.Add(v + 2);
            }

            var mesh = new Mesh();
            mesh.name = "TextExtrusion";
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
