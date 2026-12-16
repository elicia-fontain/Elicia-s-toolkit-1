using System.IO;
using nadena.dev.modular_avatar.core;
using UnityEditor;
using UnityEngine;

namespace VrcTextAccessory
{
    /// <summary>
    /// 文字列・フォント・色を指定して VRC 用テキストアクセサリーを生成するエディタウィンドウ。
    /// </summary>
    public class VrcTextAccessoryWindow : EditorWindow
    {
        const string FontFolder = "Assets/VrcTextAccessory/Fonts";

        GenerationSettings settings = new GenerationSettings();

        [MenuItem("Tools/Elicia's-toolkit/1")]
        public static void Open()
        {
            EnsureFontFolder();
            GetWindow<VrcTextAccessoryWindow>("Elicia's-toolkit-1");
        }

        [InitializeOnLoadMethod]
        static void EnsureFontFolderOnLoad()
        {
            try
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                    EnsureFontFolder();
            }
            catch (System.Exception)
            {
                // アセット更新中などで直接作成できない場合は、落ち着いてから再試行する
                EditorApplication.delayCall += TryEnsureFontFolder;
            }
        }

        static void TryEnsureFontFolder()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryEnsureFontFolder;
                return;
            }
            EnsureFontFolder();
        }

        public static string EnsureFontFolder()
        {
            return VrcTextAccessoryGenerator.EnsureDirectory(FontFolder);
        }

        void OnEnable()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                EnsureFontFolder();
        }

        void OnGUI()
        {
            if (settings == null)
                settings = new GenerationSettings();

            // 丸み（ベベル）は透過時に正しく表示できないため UI から外し、常に無効にする
            settings.roundExtrusionEdges = false;
            settings.extrusionBevelMeters = 0f;

            EditorGUILayout.LabelField("Elicia's-toolkit-1", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            settings.text = EditorGUILayout.TextField("テキスト", settings.text);
            EditorGUILayout.BeginHorizontal();
            settings.font = (Font)EditorGUILayout.ObjectField("フォント (.ttf / .otf)", settings.font, typeof(Font), false);
            if (GUILayout.Button("フォントフォルダ", GUILayout.Width(110)))
            {
                EnsureFontFolder();
                EditorUtility.RevealInFinder(Path.Combine(Application.dataPath, "VrcTextAccessory/Fonts"));
            }
            EditorGUILayout.EndHorizontal();
            settings.textColor = EditorGUILayout.ColorField("テキスト色", settings.textColor);
            settings.textHeightMeters = EditorGUILayout.FloatField("文字の高さ (m)", settings.textHeightMeters);
            settings.textThicknessMeters = EditorGUILayout.FloatField("文字の厚み (m)", settings.textThicknessMeters);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("見た目（lilToon）", EditorStyles.boldLabel);
            // Backlight は未検証のため UI から外す（内部の生成コードは残す）
            if (settings.look == AccessoryLook.Backlight)
                settings.look = AccessoryLook.Default;
            int lookIndex = EditorGUILayout.Popup("ルック", settings.look == AccessoryLook.Neon ? 1 : 0, new[] { "Default", "Neon" });
            settings.look = lookIndex == 1 ? AccessoryLook.Neon : AccessoryLook.Default;
            settings.opacity = EditorGUILayout.Slider("不透明度", settings.opacity, 0f, 1f);
            if (settings.look == AccessoryLook.Neon)
            {
                settings.neonEmissionUseTextColor = EditorGUILayout.Toggle("発光色をテキスト色と同じにする", settings.neonEmissionUseTextColor);
                using (new EditorGUI.DisabledScope(settings.neonEmissionUseTextColor))
                {
                    settings.neonEmissionColor = EditorGUILayout.ColorField("発光色", settings.neonEmissionColor);
                }
                settings.neonEmissionIntensity = Mathf.Clamp01(settings.neonEmissionIntensity);
                settings.neonEmissionIntensity = EditorGUILayout.Slider("発光の強さ", settings.neonEmissionIntensity, 0f, 1f);
                settings.neonBlink = EditorGUILayout.Toggle("明滅させる", settings.neonBlink);
                using (new EditorGUI.DisabledScope(!settings.neonBlink))
                {
                    settings.neonBlinkDepth = EditorGUILayout.Slider("明滅の深さ", settings.neonBlinkDepth, 0f, 1f);
                    settings.neonBlinkSpeed = EditorGUILayout.Slider("明滅の速さ", settings.neonBlinkSpeed, 0.5f, 10f);
                }
            }
            else if (settings.look == AccessoryLook.Backlight)
            {
                settings.backlightUseTextColor = EditorGUILayout.Toggle("バックライト色をテキスト色と同じにする", settings.backlightUseTextColor);
                using (new EditorGUI.DisabledScope(settings.backlightUseTextColor))
                {
                    settings.backlightColor = EditorGUILayout.ColorField("バックライト色", settings.backlightColor);
                }
                settings.backlightStrength = EditorGUILayout.Slider("バックライトの強さ", settings.backlightStrength, 0f, 1f);
                settings.backlightBorder = EditorGUILayout.Slider("縁の広さ", settings.backlightBorder, 0f, 1f);
                settings.backlightBlur = EditorGUILayout.Slider("ぼかし", settings.backlightBlur, 0f, 1f);
            }

            settings.saveAsPrefab = EditorGUILayout.Toggle("Prefab として保存", settings.saveAsPrefab);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("PhysBone（揺れ）", EditorStyles.boldLabel);
            settings.addPhysBone = EditorGUILayout.Toggle("PhysBone で揺らす", settings.addPhysBone);
            using (new EditorGUI.DisabledScope(!settings.addPhysBone))
            {
                settings.physBonePull = EditorGUILayout.Slider("戻る力 (pull)", settings.physBonePull, 0f, 1f);
                settings.physBoneSpring = EditorGUILayout.Slider("バネ (spring)", settings.physBoneSpring, 0f, 1f);
                settings.physBoneStiffness = EditorGUILayout.Slider("硬さ (stiffness)", settings.physBoneStiffness, 0f, 1f);
                settings.physBoneGravity = EditorGUILayout.Slider("重力", settings.physBoneGravity, 0f, 1f);
                settings.physBoneAllowGrabbing = EditorGUILayout.Toggle("他プレイヤーが掴める (Allow Grabbing)", settings.physBoneAllowGrabbing);
                settings.physBoneAllowPosing = EditorGUILayout.Toggle("他プレイヤーがポーズできる (Allow Posing)", settings.physBoneAllowPosing);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Modular Avatar", EditorStyles.boldLabel);
            settings.addModularAvatarBoneProxy = EditorGUILayout.Toggle("MA Bone Proxy を追加", settings.addModularAvatarBoneProxy);
            using (new EditorGUI.DisabledScope(!settings.addModularAvatarBoneProxy))
            {
                settings.modularAvatarBone = (HumanBodyBones)EditorGUILayout.EnumPopup("アタッチ先ボーン", settings.modularAvatarBone);
                settings.modularAvatarSubPath = EditorGUILayout.TextField("サブパス（任意）", settings.modularAvatarSubPath);
                settings.modularAvatarAttachmentMode = (BoneProxyAttachmentMode)EditorGUILayout.EnumPopup("アタッチ方式", settings.modularAvatarAttachmentMode);
            }

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "フォント置き場（" + FontFolder + "）は自動作成されます。.ttf / .otf を置くか、Assets 配下のフォントを指定してください。\n生成物は " + settings.outputFolder + " に保存されます。\n" +
                "文字の厚みは押し出しメッシュとして生成されます（0.01 = 1cm）。\n" +
                "MA Bone Proxy を追加すると、Modular Avatar でアバターにドラッグするだけで指定ボーンに追従します。",
                MessageType.Info);

            EditorGUILayout.Space();

            bool canGenerate = settings.font != null && !string.IsNullOrWhiteSpace(settings.text);
            GUI.enabled = canGenerate;
            if (GUILayout.Button("アクセサリーを生成", GUILayout.Height(32)))
            {
                Generate();
            }
            GUI.enabled = true;
        }

        void Generate()
        {
            try
            {
                VrcTextAccessoryGenerator.EnsureTmpEssentials();

                string path = VrcTextAccessoryGenerator.GenerateAndSave(settings);

                if (!string.IsNullOrEmpty(path))
                {
                    GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    Selection.activeObject = prefab;
                    EditorGUIUtility.PingObject(prefab);
                    Debug.Log("Prefab を保存しました: " + path);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError(e.Message);
                EditorUtility.DisplayDialog("生成エラー", e.Message, "OK");
            }
        }
    }
}
