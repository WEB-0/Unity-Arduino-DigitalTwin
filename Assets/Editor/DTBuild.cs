using UnityEngine;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using System.IO;
using System.Linq;

/// <summary>
/// 학생 배포용 윈도우 빌드를 만듭니다.
/// Tools > Digital Twin > Build Windows 또는 -executeMethod DTBuild.BuildWindows 로 실행합니다.
/// </summary>
public static class DTBuild
{
    private const string ScenePath = "Assets/Project_DT/Scene_DT.unity";
    private const string OutputDir = "Build/Windows";
    private const string ExeName = "DigitalTwin.exe";

    [MenuItem("Tools/Digital Twin/Build Windows")]
    public static void BuildWindows()
    {
        var named = NamedBuildTarget.Standalone;

        // System.IO.Ports는 .NET Framework 프로필에서만 동작한다
        PlayerSettings.SetApiCompatibilityLevel(named, ApiCompatibilityLevel.NET_Unity_4_8);

        // IL2CPP는 SerialPort를 스트리핑해버려 link.xml이 필요해진다. Mono가 안전하다.
        PlayerSettings.SetScriptingBackend(named, ScriptingImplementation.Mono2x);

        // 시리얼 통신은 리플렉션 경로를 타므로 스트리핑을 끈다
        PlayerSettings.SetManagedStrippingLevel(named, ManagedStrippingLevel.Disabled);

        // 학생들이 아두이노 IDE와 같이 띄워야 하므로 전체화면보다 창모드가 낫다
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;

        Directory.CreateDirectory(OutputDir);

        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = Path.Combine(OutputDir, ExeName),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None
        };

        Debug.Log($"[DTBuild] 빌드 시작 -> {options.locationPathName}");
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[DTBuild] 성공: {summary.totalSize / (1024 * 1024)} MB, {summary.totalTime.TotalSeconds:F0}초");
        }
        else
        {
            Debug.LogError($"[DTBuild] 실패: {summary.result}, 에러 {summary.totalErrors}개");

            foreach (var step in report.steps)
                foreach (var msg in step.messages)
                    if (msg.type == LogType.Error || msg.type == LogType.Exception)
                        Debug.LogError($"[DTBuild]   {msg.content}");

            EditorApplication.Exit(1);
        }
    }
}
