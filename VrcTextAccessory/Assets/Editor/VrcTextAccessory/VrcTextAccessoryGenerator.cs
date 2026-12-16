using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using nadena.dev.modular_avatar.core;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace VrcTextAccessory
{
    /// <summary>
    /// 文字列・フォント・色から VRC 用ネームプレート型アクセサリーを生成する。
    /// </summary>
    public static class VrcTextAccessoryGenerator
    {
        /// <summary>
        /// アクセサリーの GameObject を生成する。アセット保存は行わない。
        /// </summary>
        public static GameObject Generate(GenerationSettings settings)
        {
            if (string.IsNullOrWhiteSpace(settings.text))
                throw new InvalidOperationException("テキストが空です。");

            if (settings.font == null)
                throw new InvalidOperationException("フォントが未設定です。");

            TMP_FontAsset fontAsset = CreateFontAssetInMemory(settings);
            if (fontAsset == null)
                throw new InvalidOperationException("フォントアセットの生成に失敗しました。");

            GameObject root = new GameObject(GetObjectName(settings));

            // Modular Avatar の Bone Proxy をルートに追加する
            if (settings.addModularAvatarBoneProxy)
            {
                ModularAvatarBoneProxy boneProxy = root.AddComponent<ModularAvatarBoneProxy>();
                boneProxy.boneReference = settings.modularAvatarBone;
                boneProxy.subPath = settings.modularAvatarSubPath;
                boneProxy.attachmentMode = settings.modularAvatarAttachmentMode;
                boneProxy.matchScale = false;
            }

            // レイアウト計算用の一時 TMP テキスト（最終 Prefab には含めない）
            GameObject layoutObject = new GameObject("TextLayoutTemp");
            TextMeshPro textMesh = layoutObject.AddComponent<TextMeshPro>();
            textMesh.font = fontAsset;
            textMesh.text = settings.text;
            textMesh.color = settings.textColor;
            textMesh.alignment = TextAlignmentOptions.Center;
            textMesh.enableWordWrapping = false;
            textMesh.richText = false;

            // 仮のフォントサイズで生成し、実寸から目標高さに合わせて調整する
            textMesh.fontSize = 36f;
            textMesh.ForceMeshUpdate();
            float currentHeight = textMesh.bounds.size.y;
            if (currentHeight > 0f)
            {
                textMesh.fontSize = 36f * (settings.textHeightMeters / currentHeight);
                textMesh.ForceMeshUpdate();
            }

            // 透過時は側面を前面と同じ明るさにし、ベベル同士の重なりによる二重ブレンドを避ける
            bool transparentLook = Mathf.Clamp01(settings.opacity) < 0.999f;
            float sideShade = transparentLook ? 1f : 0.6f;
            TextAccessoryMeshData meshData = TextExtrusionMeshBuilder.Build(
                textMesh,
                fontAsset,
                settings.textThicknessMeters,
                settings.roundExtrusionEdges && !transparentLook,
                settings.extrusionBevelMeters,
                sideShade);

            UnityEngine.Object.DestroyImmediate(layoutObject);
            if (fontAsset.material != null)
                UnityEngine.Object.DestroyImmediate(fontAsset.material);
            if (fontAsset.atlasTextures != null)
            {
                foreach (Texture2D atlasTexture in fontAsset.atlasTextures)
                {
                    if (atlasTexture != null)
                        UnityEngine.Object.DestroyImmediate(atlasTexture);
                }
            }
            UnityEngine.Object.DestroyImmediate(fontAsset);

            if (meshData != null)
            {
                if (settings.look == AccessoryLook.Backlight)
                {
                    // lilToon の Backlight は背面寄りの法線に反応するため、法線を反転して
                    // 光が裏から正面へ抜けるようにする（ベースはアンリットで陰影反転を防止）
                    Vector3[] normals = meshData.mesh.normals;
                    for (int i = 0; i < normals.Length; i++)
                        normals[i] = -normals[i];
                    meshData.mesh.normals = normals;
                }

                Material material = CreateExtrusionMaterial(settings, meshData.texture);
                if (settings.addPhysBone)
                    AttachWithPhysBone(root, meshData.mesh, material, settings);
                else
                {
                    root.AddComponent<MeshFilter>().sharedMesh = meshData.mesh;
                    root.AddComponent<MeshRenderer>().sharedMaterial = material;
                }
            }
            else
            {
                Debug.LogWarning("文字メッシュを生成できませんでした。");
            }

            return root;
        }

        static void AttachWithPhysBone(GameObject root, Mesh mesh, Material material, GenerationSettings settings)
        {
            Bounds bounds = mesh.bounds;
            Vector3 pivot = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);

            GameObject pivotObject = new GameObject("PhysBonePivot");
            pivotObject.transform.SetParent(root.transform, false);
            pivotObject.transform.localPosition = pivot;

            GameObject meshObject = new GameObject("TextMesh");
            meshObject.transform.SetParent(pivotObject.transform, false);
            meshObject.transform.localPosition = -pivot;
            meshObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            meshObject.AddComponent<MeshRenderer>().sharedMaterial = material;

            VRCPhysBone physBone = pivotObject.AddComponent<VRCPhysBone>();
            physBone.rootTransform = pivotObject.transform;
            physBone.pull = Mathf.Clamp01(settings.physBonePull);
            physBone.spring = Mathf.Clamp01(settings.physBoneSpring);
            physBone.stiffness = Mathf.Clamp01(settings.physBoneStiffness);
            physBone.gravity = Mathf.Clamp01(settings.physBoneGravity);
            physBone.allowGrabbing = settings.physBoneAllowGrabbing
                ? VRCPhysBoneBase.AdvancedBool.True
                : VRCPhysBoneBase.AdvancedBool.False;
            physBone.allowPosing = settings.physBoneAllowPosing
                ? VRCPhysBoneBase.AdvancedBool.True
                : VRCPhysBoneBase.AdvancedBool.False;

            VRCPhysBoneBase.PermissionFilter grabFilter = physBone.grabFilter;
            grabFilter.allowSelf = true;
            grabFilter.allowOthers = settings.physBoneAllowGrabbing;
            physBone.grabFilter = grabFilter;

            VRCPhysBoneBase.PermissionFilter poseFilter = physBone.poseFilter;
            poseFilter.allowSelf = true;
            poseFilter.allowOthers = settings.physBoneAllowPosing;
            physBone.poseFilter = poseFilter;

            physBone.snapToHand = false;
            physBone.grabMovement = 0.5f;
        }

        /// <summary>
        /// 生成して保存する。Prefab 保存の場合は Prefab パスを返し、シーン配置の場合は null を返す。
        /// </summary>
        public static string GenerateAndSave(GenerationSettings settings)
        {
            GameObject root = Generate(settings);
            string path = null;

            if (settings.saveAsPrefab)
            {
                string prefabFolder = EnsureDirectory(settings.outputFolder + "/Prefabs");
                path = AssetDatabase.GenerateUniqueAssetPath(prefabFolder + "/" + GetSafeFileName(settings) + ".prefab");
                SavePrefabWithEmbeddedAssets(root, path);

                UnityEngine.Object.DestroyImmediate(root);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                CleanupUnusedGeneratedAssets(settings, null, path);
            }
            else
            {
                AssetizeGeneratedAssets(root, settings);
                AssetDatabase.SaveAssets();

                Undo.RegisterCreatedObjectUndo(root, "Create Elicia's-toolkit-1 Accessory");
                Selection.activeGameObject = root;

                CleanupUnusedGeneratedAssets(settings, root, null);
            }

            return path;
        }

        /// <summary>
        /// Prefab / Scene から参照されていない生成アセット（メッシュ・マテリアル・生成フォント）を削除する。
        /// ユーザーが用意した .ttf / .otf は削除しない。
        /// </summary>
        public static void CleanupUnusedGeneratedAssets(GenerationSettings settings, GameObject currentRoot = null, string currentPrefabPath = null)
        {
            HashSet<string> usedPaths = CollectUsedAssetPaths(currentRoot, currentPrefabPath);

            DeleteUnusedGeneratedAssets(settings.outputFolder + "/Fonts", usedPaths, false);
            DeleteUnusedGeneratedAssets(settings.outputFolder + "/Meshes", usedPaths, true);
            DeleteUnusedGeneratedAssets(settings.outputFolder + "/Materials", usedPaths, true);
            DeleteUnusedGeneratedAssets(settings.outputFolder + "/Textures", usedPaths, true);
        }

        static HashSet<string> CollectUsedAssetPaths(GameObject currentRoot, string currentPrefabPath)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                AddDependencies(assetPath, used);
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }))
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                AddDependencies(assetPath, used);
            }

            AddDependencies(currentPrefabPath, used);

            if (currentRoot != null)
            {
                UnityEngine.Object[] dependencies = EditorUtility.CollectDependencies(new UnityEngine.Object[] { currentRoot });
                foreach (UnityEngine.Object dependency in dependencies)
                {
                    string assetPath = AssetDatabase.GetAssetPath(dependency);
                    if (!string.IsNullOrEmpty(assetPath))
                        used.Add(assetPath);
                }
            }

            return used;
        }

        static void AddDependencies(string assetPath, HashSet<string> used)
        {
            if (string.IsNullOrEmpty(assetPath))
                return;

            foreach (string dependency in AssetDatabase.GetDependencies(assetPath, true))
            {
                if (!string.IsNullOrEmpty(dependency))
                    used.Add(dependency);
            }
        }

        static void DeleteUnusedGeneratedAssets(string folder, HashSet<string> usedPaths, bool deleteAllFiles)
        {
            if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder))
                return;

            foreach (string guid in AssetDatabase.FindAssets("", new[] { folder }))
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(assetPath) || AssetDatabase.IsValidFolder(assetPath))
                    continue;

                if (!deleteAllFiles && !assetPath.EndsWith("_SDF.asset", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (usedPaths.Contains(assetPath))
                    continue;

                AssetDatabase.DeleteAsset(assetPath);
            }
        }

        static void SavePrefabWithEmbeddedAssets(GameObject root, string prefabPath)
        {
            List<UnityEngine.Object> embeddedAssets = CollectEmbeddedAssets(root);

            Material sourceMaterial = null;
            MeshRenderer sourceRenderer = root.GetComponentInChildren<MeshRenderer>(true);
            if (sourceRenderer != null)
                sourceMaterial = sourceRenderer.sharedMaterial;
            List<KeyValuePair<string, string>> textureBindings = GetMaterialTextureBindings(sourceMaterial);

            // 一度 Prefab を作成してから、メッシュ・マテリアル・テクスチャをサブアセットとして埋め込む
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);

            foreach (UnityEngine.Object obj in embeddedAssets)
            {
                if (obj == null || AssetDatabase.Contains(obj))
                    continue;
                obj.hideFlags = HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(obj, prefabPath);
            }
            AssetDatabase.SaveAssets();

            // 埋め込んだサブアセットを Prefab 側から参照し直す
            UnityEngine.Object[] loadedAssets = AssetDatabase.LoadAllAssetsAtPath(prefabPath);
            Mesh embeddedMesh = null;
            Material embeddedMaterial = null;
            var embeddedTextures = new Dictionary<string, Texture2D>();

            foreach (UnityEngine.Object asset in loadedAssets)
            {
                if (asset == null)
                    continue;
                if (embeddedMesh == null && asset is Mesh mesh)
                    embeddedMesh = mesh;
                else if (embeddedMaterial == null && asset is Material material && material.name == "TextAccessoryMaterial")
                    embeddedMaterial = material;
                else if (asset is Texture2D texture && !string.IsNullOrEmpty(texture.name))
                    embeddedTextures[texture.name] = texture;
            }

            if (embeddedMaterial != null)
            {
                foreach (KeyValuePair<string, string> binding in textureBindings)
                {
                    Texture2D embeddedTexture;
                    if (embeddedTextures.TryGetValue(binding.Value, out embeddedTexture))
                        embeddedMaterial.SetTexture(binding.Key, embeddedTexture);
                }
                EditorUtility.SetDirty(embeddedMaterial);
            }

            GameObject prefabContents = PrefabUtility.LoadPrefabContents(prefabPath);

            MeshFilter meshFilter = prefabContents.GetComponentInChildren<MeshFilter>(true);
            if (meshFilter != null && embeddedMesh != null)
                meshFilter.sharedMesh = embeddedMesh;

            MeshRenderer meshRenderer = prefabContents.GetComponentInChildren<MeshRenderer>(true);
            if (meshRenderer != null && embeddedMaterial != null)
                meshRenderer.sharedMaterial = embeddedMaterial;

            PrefabUtility.SaveAsPrefabAsset(prefabContents, prefabPath);
            PrefabUtility.UnloadPrefabContents(prefabContents);
        }

        static List<KeyValuePair<string, string>> GetMaterialTextureBindings(Material material)
        {
            var bindings = new List<KeyValuePair<string, string>>();
            if (material == null || material.shader == null)
                return bindings;

            Shader shader = material.shader;
            int propertyCount = shader.GetPropertyCount();
            for (int i = 0; i < propertyCount; i++)
            {
                if (shader.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Texture)
                    continue;

                string propertyName = shader.GetPropertyName(i);
                Texture texture = material.GetTexture(propertyName);
                if (texture != null)
                    bindings.Add(new KeyValuePair<string, string>(propertyName, texture.name));
            }
            return bindings;
        }

        static List<UnityEngine.Object> CollectEmbeddedAssets(GameObject root)
        {
            var assets = new List<UnityEngine.Object>();
            var seen = new HashSet<int>();

            void Add(UnityEngine.Object obj)
            {
                if (obj == null)
                    return;
                if (seen.Add(obj.GetInstanceID()))
                    assets.Add(obj);
            }

            MeshFilter meshFilter = root.GetComponentInChildren<MeshFilter>(true);
            if (meshFilter != null)
                Add(meshFilter.sharedMesh);

            MeshRenderer meshRenderer = root.GetComponentInChildren<MeshRenderer>(true);
            if (meshRenderer != null && meshRenderer.sharedMaterial != null)
            {
                Material material = meshRenderer.sharedMaterial;
                Add(material);
                foreach (KeyValuePair<string, string> binding in GetMaterialTextureBindings(material))
                    Add(material.GetTexture(binding.Key));
            }

            return assets;
        }

        static void AssetizeGeneratedAssets(GameObject root, GenerationSettings settings)
        {
            MeshFilter meshFilter = root.GetComponentInChildren<MeshFilter>(true);
            if (meshFilter != null && meshFilter.sharedMesh != null && !AssetDatabase.Contains(meshFilter.sharedMesh))
            {
                string meshFolder = EnsureDirectory(settings.outputFolder + "/Meshes");
                string meshPath = AssetDatabase.GenerateUniqueAssetPath(meshFolder + "/" + GetSafeFileName(settings) + "_TextAccessory.asset");
                AssetDatabase.CreateAsset(meshFilter.sharedMesh, meshPath);
            }

            MeshRenderer meshRenderer = root.GetComponentInChildren<MeshRenderer>(true);
            if (meshRenderer == null || meshRenderer.sharedMaterial == null)
                return;

            Material material = meshRenderer.sharedMaterial;
            foreach (KeyValuePair<string, string> binding in GetMaterialTextureBindings(material))
            {
                Texture texture = material.GetTexture(binding.Key);
                if (texture == null || AssetDatabase.Contains(texture))
                    continue;

                string textureFolder = EnsureDirectory(settings.outputFolder + "/Textures");
                string textureName = string.IsNullOrEmpty(texture.name) ? "Texture" : texture.name.Replace(' ', '_');
                string texturePath = AssetDatabase.GenerateUniqueAssetPath(textureFolder + "/" + GetSafeFileName(settings) + "_" + textureName + ".asset");
                AssetDatabase.CreateAsset(texture, texturePath);
            }

            if (!AssetDatabase.Contains(material))
            {
                string materialFolder = EnsureDirectory(settings.outputFolder + "/Materials");
                string materialPath = AssetDatabase.GenerateUniqueAssetPath(materialFolder + "/" + GetSafeFileName(settings) + "_TextAccessory.mat");
                AssetDatabase.CreateAsset(material, materialPath);
            }
        }

        static Material CreateExtrusionMaterial(GenerationSettings settings, Texture2D texture)
        {
            float opacity = Mathf.Clamp01(settings.opacity);
            bool transparent = opacity < 0.999f;

            Shader lilShader = transparent
                ? Shader.Find("Hidden/lilToonTransparent")
                : Shader.Find("Hidden/lilToonCutout");
            if (lilShader == null)
                lilShader = Shader.Find("Hidden/lilToonCutout");

            if (lilShader != null)
            {
                Material material = new Material(lilShader);
                material.name = "TextAccessoryMaterial";
                material.SetTexture("_MainTex", texture);
                // 透過時は前面・背面の2層を重ねるため、合成後の不透明度が settings.opacity に
                // なるよう1層あたりのアルファを逆算する
                float layerOpacity = transparent ? 1f - Mathf.Sqrt(1f - opacity) : opacity;
                Color tint = settings.textColor;
                tint.a = layerOpacity;
                material.SetColor("_Color", tint);

                if (transparent)
                {
                    material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    // 透過時は奥（背面や内側）まで透かして見えるよう、両面を描画して深度書き込みを切る
                    material.SetFloat("_Cull", 0f);
                    material.SetFloat("_ZWrite", 0f);
                    // 法線による明暗差で前面と側面の見え方が変わらないよう、透過時はアンリットにする
                    material.SetFloat("_AsUnlit", 1f);
                    // 前面グリフのアルファ境界を残して角の隙間を埋める。fd.col.a は
                    // テクスチャのマスクと _Color.a（不透明度）の積なので、不透明度に連動させる
                    material.SetFloat("_Cutoff", Mathf.Min(0.001f, layerOpacity * 0.5f));
                }
                else
                {
                    material.SetFloat("_Cutoff", 0.5f);
                }

                ApplyLilToonLook(material, settings);
                return material;
            }

            // lilToon が無い場合のフォールバック
            Shader fallbackShader = Shader.Find("Standard");
            Material fallback = new Material(fallbackShader != null ? fallbackShader : Shader.Find("Unlit/Color"));
            fallback.name = "TextAccessoryMaterial";
            fallback.SetTexture("_MainTex", texture);
            Color fallbackTint = settings.textColor;
            fallbackTint.a = opacity;
            fallback.SetColor("_Color", fallbackTint);
            fallback.color = fallbackTint;

            if (fallbackShader != null)
            {
                if (transparent)
                {
                    fallback.SetFloat("_Mode", 3f);
                    fallback.SetOverrideTag("RenderType", "Transparent");
                    fallback.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    fallback.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    fallback.SetFloat("_ZWrite", 0f);
                    fallback.DisableKeyword("_ALPHATEST_ON");
                    fallback.EnableKeyword("_ALPHABLEND_ON");
                    fallback.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    fallback.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
                else
                {
                    fallback.SetFloat("_Mode", 1f);
                    fallback.SetFloat("_Cutoff", 0.5f);
                    fallback.EnableKeyword("_ALPHATEST_ON");
                    fallback.renderQueue = 2450;
                }

                if (settings.look == AccessoryLook.Neon)
                {
                    Color emissionColor = ResolveNeonEmissionColor(settings);
                    float intensity = Mathf.Clamp01(settings.neonEmissionIntensity);
                    fallback.EnableKeyword("_EMISSION");
                    fallback.SetColor("_EmissionColor", new Color(
                        emissionColor.r * intensity,
                        emissionColor.g * intensity,
                        emissionColor.b * intensity,
                        1f));
                }
                else if (settings.look == AccessoryLook.Backlight)
                {
                    Color backlightColor = ResolveBacklightColor(settings);
                    float strength = Mathf.Clamp01(settings.backlightStrength);
                    fallback.EnableKeyword("_EMISSION");
                    fallback.SetColor("_EmissionColor", new Color(
                        backlightColor.r * strength,
                        backlightColor.g * strength,
                        backlightColor.b * strength,
                        1f));
                }
                else
                {
                    fallback.SetFloat("_Glossiness", 0.4f);
                    fallback.SetFloat("_Metallic", 0f);
                }
            }

            return fallback;
        }

        static Color ResolveNeonEmissionColor(GenerationSettings settings)
        {
            Color color = settings.neonEmissionUseTextColor ? settings.textColor : settings.neonEmissionColor;
            color.a = 1f;
            return color;
        }

        static Color ResolveBacklightColor(GenerationSettings settings)
        {
            Color color = settings.backlightUseTextColor ? settings.textColor : settings.backlightColor;
            color.a = 1f;
            return color;
        }

        static void ApplyLilToonLook(Material material, GenerationSettings settings)
        {
            Texture mainTex = material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;

            switch (settings.look)
            {
                case AccessoryLook.Neon:
                    Color emissionColor = ResolveNeonEmissionColor(settings);
                    material.SetFloat("_UseEmission", 1f);
                    material.SetColor("_EmissionColor", emissionColor);
                    if (mainTex != null)
                        material.SetTexture("_EmissionMap", mainTex);
                    material.SetFloat("_EmissionBlend", Mathf.Clamp01(settings.neonEmissionIntensity));
                    material.SetFloat("_EmissionBlendMode", 0f);
                    material.SetFloat("_EmissionMainStrength", 0f);
                    material.SetVector("_EmissionBlink", settings.neonBlink
                        ? new Vector4(Mathf.Clamp01(settings.neonBlinkDepth), 0f, Mathf.Max(0.01f, settings.neonBlinkSpeed), 0f)
                        : new Vector4(0f, 0f, 3.141593f, 0f));
                    material.SetFloat("_UseReflection", 0f);
                    break;

                case AccessoryLook.Backlight:
                    Color backlightColor = ResolveBacklightColor(settings);
                    float backlightStrength = Mathf.Clamp01(settings.backlightStrength);
                    // 透過・不透明とも正面まで光が抜けるよう、HDR で加算する
                    const float backlightBoost = 2f;
                    material.SetFloat("_UseEmission", 0f);
                    material.SetFloat("_UseBacklight", 1f);
                    material.SetColor("_BacklightColor", new Color(
                        backlightColor.r * backlightStrength * backlightBoost,
                        backlightColor.g * backlightStrength * backlightBoost,
                        backlightColor.b * backlightStrength * backlightBoost,
                        1f));
                    material.SetFloat("_BacklightMainStrength", 0f);
                    material.SetFloat("_BacklightNormalStrength", 1f);
                    material.SetFloat("_BacklightBorder", Mathf.Clamp01(settings.backlightBorder));
                    material.SetFloat("_BacklightBlur", Mathf.Clamp01(settings.backlightBlur));
                    material.SetFloat("_BacklightDirectivity", 5f);
                    material.SetFloat("_BacklightViewStrength", 1f);
                    material.SetFloat("_BacklightReceiveShadow", 0f);
                    material.SetFloat("_BacklightBackfaceMask", 0f);
                    // Rim は表面の反射に見えるため使用しない
                    material.SetFloat("_UseRim", 0f);
                    // 法線を反転しているため、ベースの陰影が逆転しないようアンリットにする
                    material.SetFloat("_AsUnlit", 1f);
                    break;

                default:
                    material.SetFloat("_UseEmission", 0f);
                    material.SetFloat("_UseBacklight", 0f);
                    material.SetFloat("_UseRim", 0f);
                    material.SetFloat("_UseReflection", 0f);
                    material.SetFloat("_Metallic", 0f);
                    material.SetFloat("_Smoothness", 0.4f);
                    break;
            }
        }

        /// <summary>
        /// フォントアセットをメモリ上に生成する（アセット保存はしない）。
        /// </summary>
        static TMP_FontAsset CreateFontAssetInMemory(GenerationSettings settings)
        {
            // 入力文字列に含まれる全文字（TMP が要求する特殊文字も含む）
            string characters = new string((settings.text + "_|").Distinct().OrderBy(c => c).ToArray());

            // まず動的アトラスで生成し、必要な文字を追加してから静的化する
            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                settings.font,
                90,                           // samplingPointSize
                9,                            // atlasPadding
                GlyphRenderMode.SDFAA,        // renderMode
                1024,                         // atlasWidth
                1024,                         // atlasHeight
                AtlasPopulationMode.Dynamic,
                true);                        // multi-atlas 有効

            if (fontAsset == null)
                return null;

            fontAsset.name = settings.font.name.Replace(' ', '_') + "_SDF";

            fontAsset.TryAddCharacters(characters, out string missingCharacters, false);
            if (!string.IsNullOrEmpty(missingCharacters))
                Debug.LogWarning("フォントに追加できなかった文字: " + missingCharacters);

            // VRChat は動的フォントアセットをサポートしないため静的化する
            fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;

            return fontAsset;
        }

        static string GetObjectName(GenerationSettings settings)
        {
            return string.IsNullOrEmpty(settings.text) ? "TextAccessory" : settings.text;
        }

        static string GetSafeFileName(GenerationSettings settings)
        {
            string name = GetObjectName(settings).Trim();
            foreach (char invalidChar in Path.GetInvalidFileNameChars())
                name = name.Replace(invalidChar, '_');
            name = name.Replace('\n', '_').Replace('\r', '_').Replace('\t', '_');
            name = name.Trim(' ', '.');
            if (string.IsNullOrEmpty(name))
                name = "TextAccessory";
            return name;
        }

        /// <summary>
        /// Assets 配下にフォルダを再帰的に作成して、その相対パスを返す。
        /// </summary>
        public static string EnsureDirectory(string relativePath)
        {
            string normalized = relativePath.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(normalized))
                return normalized;

            string parent = Path.GetDirectoryName(normalized).Replace('\\', '/');
            string leaf = Path.GetFileName(normalized);

            if (string.IsNullOrEmpty(parent) || parent == "Assets")
            {
                if (!AssetDatabase.IsValidFolder(normalized))
                    AssetDatabase.CreateFolder("Assets", leaf);
                return normalized;
            }

            EnsureDirectory(parent);
            if (!AssetDatabase.IsValidFolder(normalized))
                AssetDatabase.CreateFolder(parent, leaf);
            return normalized;
        }

        /// <summary>
        /// TMP Essential Resources（シェーダー / TMP Settings）が無ければインポートする。
        /// </summary>
        public static void EnsureTmpEssentials()
        {
            if (Shader.Find("TextMeshPro/Distance Field") != null)
                return;

            string packageDir = FindPackageDirectory("com.unity.textmeshpro");
            if (string.IsNullOrEmpty(packageDir))
            {
                Debug.LogError("TextMeshPro パッケージが見つかりません。");
                return;
            }

            string packagePath = Path.Combine(packageDir, "Package Resources", "TMP Essential Resources.unitypackage");
            AssetDatabase.ImportPackage(packagePath, false);
            AssetDatabase.Refresh();
            Debug.Log("TextMeshPro Essential Resources をインポートしました。");
        }

        static string FindPackageDirectory(string packageName)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string packageCache = Path.Combine(projectRoot, "Library", "PackageCache");
            if (!Directory.Exists(packageCache))
                return null;

            string[] dirs = Directory.GetDirectories(packageCache, packageName + "@*");
            return dirs.Length > 0 ? dirs[0] : null;
        }
    }
}
