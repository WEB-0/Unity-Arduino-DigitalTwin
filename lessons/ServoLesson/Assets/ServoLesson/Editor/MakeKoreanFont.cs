using UnityEngine;
using UnityEditor;
using TMPro;
using System.IO;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// 나눔고딕으로 TMP 폰트 애셋을 만들고 프로젝트 기본 폰트로 지정합니다. (선생님용 도구)
///
/// 기본 폰트인 LiberationSans에는 한글 글리프가 없어서 한글이 네모로 나옵니다.
/// 한글 음절은 11,172자라 전부 미리 구우면 아틀라스가 거대해지므로,
/// 필요한 글자만 그때그때 그리는 Dynamic 방식으로 만듭니다.
/// </summary>
public static class MakeKoreanFont
{
    private const string TtfPath = "Assets/ServoLesson/Fonts/NanumGothic-Regular.ttf";
    private const string FontAssetPath = "Assets/ServoLesson/Fonts/NanumGothic SDF.asset";

    [MenuItem("Tools/Servo Lesson/Make Korean Font")]
    public static void Make()
    {
        var ttf = AssetDatabase.LoadAssetAtPath<Font>(TtfPath);
        if (ttf == null)
        {
            Debug.LogError($"[Lesson] 폰트를 찾지 못했습니다: {TtfPath}");
            EditorApplication.Exit(1);
            return;
        }

        var fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (fontAsset == null)
        {
            fontAsset = TMP_FontAsset.CreateFontAsset(
                ttf,
                90,                              // samplingPointSize
                9,                               // atlasPadding
                GlyphRenderMode.SDFAA,
                1024, 1024,                      // atlas 크기
                AtlasPopulationMode.Dynamic,     // 필요한 글자만 런타임에 그림
                true);                           // multi atlas 허용

            fontAsset.name = "NanumGothic SDF";
            AssetDatabase.CreateAsset(fontAsset, FontAssetPath);

            // 아틀라스 텍스처와 머티리얼을 애셋 안에 같이 저장해야 파일이 온전해진다
            if (fontAsset.atlasTextures != null)
            {
                foreach (var tex in fontAsset.atlasTextures)
                {
                    if (tex != null && !AssetDatabase.Contains(tex))
                        AssetDatabase.AddObjectToAsset(tex, fontAsset);
                }
            }
            if (fontAsset.material != null && !AssetDatabase.Contains(fontAsset.material))
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Lesson] 폰트 애셋 생성: {FontAssetPath}");
        }
        else
        {
            Debug.Log("[Lesson] 기존 폰트 애셋 재사용");
        }

        SetAsDefault(fontAsset);
    }

    // TMP Settings의 기본 폰트를 바꾸면, 앞으로 만드는 모든 텍스트가 자동으로 이걸 쓴다.
    // 학생이 새 Text를 만들어도 한글이 바로 나온다.
    private static void SetAsDefault(TMP_FontAsset fontAsset)
    {
        var settings = Resources.Load<TMP_Settings>("TMP Settings");
        if (settings == null)
        {
            Debug.LogError("[Lesson] TMP Settings를 찾지 못했습니다. TMP Essentials가 임포트됐는지 확인하세요.");
            return;
        }

        var so = new SerializedObject(settings);
        var prop = so.FindProperty("m_defaultFontAsset");
        if (prop == null)
        {
            Debug.LogError("[Lesson] m_defaultFontAsset 프로퍼티를 찾지 못했습니다.");
            return;
        }

        prop.objectReferenceValue = fontAsset;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();

        Debug.Log($"[Lesson] TMP 기본 폰트를 {fontAsset.name} 으로 설정");
    }
}
