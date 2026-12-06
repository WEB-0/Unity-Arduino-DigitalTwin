using UnityEngine;
using UnityEditor;

/// <summary>
/// TMP 기본 리소스(폰트 애셋)를 임포트합니다. (선생님용 도구)
///
/// 새 프로젝트에는 TMP 기본 폰트가 없어서, 임포트하지 않으면
/// 모든 TextMeshPro 글자가 화면에 아무것도 안 보입니다.
/// 평소엔 유니티가 임포트 창을 띄우지만, Play 중이면 거부되어 에러가 납니다.
/// </summary>
public static class ImportTMP
{
    [MenuItem("Tools/Servo Lesson/Import TMP Essentials")]
    public static void Import()
    {
        TMPro.TMP_PackageResourceImporter.ImportResources(true, false, false);
        Debug.Log("[Lesson] TMP Essential Resources 임포트 요청됨");
    }
}
