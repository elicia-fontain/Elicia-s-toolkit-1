using nadena.dev.modular_avatar.core;
using UnityEngine;

namespace VrcTextAccessory
{
    /// <summary>
    /// 見た目のルック。
    /// </summary>
    public enum AccessoryLook
    {
        Default,
        Neon,
        Backlight,
    }

    /// <summary>
    /// VRC テキストアクセサリー生成の設定を保持する。
    /// </summary>
    [System.Serializable]
    public class GenerationSettings
    {
        [Tooltip("表示する文字列")]
        public string text = "HELLO VRC";

        [Tooltip("使用するフォント (.ttf / .otf)。Assets 配下の Font アセットを指定する。")]
        public Font font;

        [Tooltip("テキストの色")]
        public Color textColor = Color.white;

        [Tooltip("文字の実寸高さ（メートル）")]
        public float textHeightMeters = 0.1f;

        [Tooltip("文字の厚み（押し出しの深さ、メートル）")]
        public float textThicknessMeters = 0.01f;

        [Tooltip("押し出しの前後エッジを丸く（ベベル）する")]
        public bool roundExtrusionEdges = false;

        [Tooltip("押し出しエッジの丸み幅（メートル）")]
        public float extrusionBevelMeters = 0f;

        [Tooltip("見た目のルック（標準 / ネオン / バックライト）")]
        public AccessoryLook look = AccessoryLook.Default;

        [Tooltip("オブジェクトの不透明度（0〜1、1で不透明）")]
        public float opacity = 1f;

        [Tooltip("ネオンの発光色をテキスト色と同じにする")]
        public bool neonEmissionUseTextColor = true;

        [Tooltip("ネオンの発光色（テキスト色と別に指定する場合）")]
        public Color neonEmissionColor = Color.white;

        [Tooltip("ネオンの発光の強さ（0〜1、1で発光色に置き換わる）")]
        public float neonEmissionIntensity = 1f;

        [Tooltip("ネオンを明滅させる")]
        public bool neonBlink = false;

        [Tooltip("ネオンの明滅の深さ（0〜1、1で消灯まで）")]
        public float neonBlinkDepth = 0.6f;

        [Tooltip("ネオンの明滅の速さ（大きいほど速い）")]
        public float neonBlinkSpeed = 3.14f;

        [Tooltip("バックライト色をテキスト色と同じにする")]
        public bool backlightUseTextColor = true;

        [Tooltip("バックライト色（テキスト色と別に指定する場合）")]
        public Color backlightColor = Color.white;

        [Tooltip("バックライトの強さ（0〜1）")]
        public float backlightStrength = 1f;

        [Tooltip("バックライトの縁の広さ（0〜1）")]
        public float backlightBorder = 0.35f;

        [Tooltip("バックライトのぼかし（0〜1）")]
        public float backlightBlur = 0.35f;

        [Tooltip("PhysBone を追加してアクセサリーを揺らす")]
        public bool addPhysBone = false;

        [Tooltip("PhysBone の戻る力（pull）")]
        public float physBonePull = 0.2f;

        [Tooltip("PhysBone のバネの強さ（spring）")]
        public float physBoneSpring = 0.2f;

        [Tooltip("PhysBone の硬さ（stiffness）")]
        public float physBoneStiffness = 0.2f;

        [Tooltip("PhysBone の重力（0〜1）")]
        public float physBoneGravity = 0f;

        [Tooltip("他プレイヤーが PhysBone を掴めるようにする")]
        public bool physBoneAllowGrabbing = true;

        [Tooltip("他プレイヤーが PhysBone のポーズを変えられるようにする")]
        public bool physBoneAllowPosing = true;

        [Tooltip("Prefab として保存するか。オフの場合はシーンに配置する。")]
        public bool saveAsPrefab = true;

        [Tooltip("生成物の保存先フォルダ（Assets 配下の相対パス）")]
        public string outputFolder = "Assets/VrcTextAccessory";

        [Tooltip("Modular Avatar の MA Bone Proxy をルートに追加する")]
        public bool addModularAvatarBoneProxy = true;

        [Tooltip("MA Bone Proxy のアタッチ先ボーン（Humanoid）。サブパスを使う場合は LastBone にする")]
        public HumanBodyBones modularAvatarBone = HumanBodyBones.Head;

        [Tooltip("MA Bone Proxy のサブパス。空なら boneReference のボーンに追従する")]
        public string modularAvatarSubPath = "";

        [Tooltip("MA Bone Proxy のアタッチ方式")]
        public BoneProxyAttachmentMode modularAvatarAttachmentMode = BoneProxyAttachmentMode.AsChildAtRoot;
    }
}
