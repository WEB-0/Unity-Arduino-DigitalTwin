using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using TMPro;
using System.IO;

/// <summary>
/// 수업용 씬을 코드로 조립합니다. (선생님용 도구 — 학생은 쓸 일 없음)
///
///   Build Starter Scene : 학생이 시작할 빈 씬 (카메라/조명/바닥만)
///   Build Answer Scene  : 완성본 (선생님 참고용)
///
/// 여기 좌표는 WORKBOOK.md의 실습 단계와 반드시 일치해야 합니다.
/// </summary>
public static class BuildLessonScene
{
    private const string StarterPath = "Assets/ServoLesson/Scenes/ServoLesson.unity";
    private const string AnswerPath  = "Assets/ServoLesson/Scenes/ServoLesson_완성본.unity";

    // WORKBOOK.md와 공유하는 값
    private const float ServoX = 1.5f;
    private static readonly Color Blue   = new Color(0.29f, 0.56f, 0.89f);
    private static readonly Color Orange = new Color(0.95f, 0.61f, 0.25f);
    private static readonly Color Dark   = new Color(0.22f, 0.24f, 0.28f);
    private static readonly Color Gray   = new Color(0.30f, 0.32f, 0.36f);
    private static readonly Color Silver = new Color(0.85f, 0.85f, 0.88f);
    private static readonly Color Red    = new Color(0.95f, 0.35f, 0.35f);

    [MenuItem("Tools/Servo Lesson/Build Starter Scene")]
    public static void BuildStarter()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        SetupCamera();
        SetupLight();
        CreateGround();
        Save(scene, StarterPath);
        Debug.Log($"[Lesson] 빈 스타터 씬 생성: {StarterPath}");
    }

    [MenuItem("Tools/Servo Lesson/Build Answer Scene")]
    public static void BuildAnswer()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        SetupCamera();
        SetupLight();
        CreateGround();

        Transform joint1 = CreateServoRig("Servo1", new Vector3(-ServoX, 0f, 0f), Blue);
        Transform joint2 = CreateServoRig("Servo2", new Vector3(ServoX, 0f, 0f), Orange);

        var controllerGO = new GameObject("ArduinoServo");
        var controller = controllerGO.AddComponent<ArduinoServo>();
        controller.servo1Model = joint1;
        controller.servo2Model = joint2;
        controller.rotationAxis = Vector3.up;

        BuildUI(controller);
        Save(scene, AnswerPath);
        Debug.Log($"[Lesson] 완성본 씬 생성: {AnswerPath}");
    }

    private static void Save(UnityEngine.SceneManagement.Scene scene, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        EditorSceneManager.SaveScene(scene, path);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(StarterPath, true) };
        AssetDatabase.SaveAssets();
    }

    // ===== 3D =====

    private static void SetupCamera()
    {
        var cam = Camera.main;
        if (cam == null) return;
        cam.transform.position = new Vector3(0f, 2.5f, -4f);
        cam.transform.rotation = Quaternion.Euler(25f, 0f, 0f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.17f, 0.19f, 0.23f);
    }

    private static void SetupLight()
    {
        var light = Object.FindFirstObjectByType<Light>();
        if (light == null) return;
        light.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
        light.intensity = 1.1f;
    }

    private static void CreateGround()
    {
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Ground";
        ground.transform.position = new Vector3(0f, -0.5f, 0f);
        ground.transform.localScale = new Vector3(6f, 0.1f, 3f);
        Paint(ground, Gray);
    }

    /// <summary>
    /// Servo (빈 오브젝트)
    /// ├─ Body   고정된 몸통
    /// └─ Joint  ← 회전축. 여기를 돌리면 아래가 통째로 따라 돈다.
    ///    ├─ Hub
    ///    ├─ Arm
    ///    └─ Tip
    /// </summary>
    private static Transform CreateServoRig(string name, Vector3 position, Color armColor)
    {
        var root = new GameObject(name);
        root.transform.position = position;

        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Body";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = Vector3.zero;
        body.transform.localScale = new Vector3(0.7f, 0.7f, 0.5f);
        Paint(body, Dark);

        // 큐브를 직접 돌리면 한가운데가 축이 된다. 관절처럼 돌리려면 축 위치에 빈 오브젝트가 필요하다.
        var joint = new GameObject("Joint");
        joint.transform.SetParent(root.transform, false);
        joint.transform.localPosition = new Vector3(0f, 0.45f, 0f);

        var hub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        hub.name = "Hub";
        hub.transform.SetParent(joint.transform, false);
        hub.transform.localPosition = Vector3.zero;
        hub.transform.localScale = new Vector3(0.3f, 0.04f, 0.3f);
        Paint(hub, Silver);

        var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
        arm.name = "Arm";
        arm.transform.SetParent(joint.transform, false);
        arm.transform.localPosition = new Vector3(0.45f, 0f, 0f);   // 축에서 옆으로 밀어둠
        arm.transform.localScale = new Vector3(0.9f, 0.08f, 0.15f);
        Paint(arm, armColor);

        var tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        tip.name = "Tip";
        tip.transform.SetParent(joint.transform, false);            // Arm이 아닌 Joint의 자식 (스케일 왜곡 방지)
        tip.transform.localPosition = new Vector3(0.9f, 0f, 0f);
        tip.transform.localScale = new Vector3(0.15f, 0.15f, 0.15f);
        Paint(tip, Red);

        return joint.transform;
    }

    // URP에서 Built-in 셰이더를 쓰면 분홍색이 된다
    private static void Paint(GameObject go, Color color)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(shader) { color = color };
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    // ===== UI =====

    private static void BuildUI(ArduinoServo controller)
    {
        var canvasGO = new GameObject("Canvas", typeof(RectTransform));
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGO.AddComponent<GraphicRaycaster>();

        if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        float y = -30f;
        MakeLabel(canvas, "PortTitle", "아두이노 포트", ref y, 24f, true);
        var dropdown = MakeDropdown(canvas, ref y);
        var refreshBtn = MakeButton(canvas, "RefreshButton", "포트 새로고침", ref y);
        var connectBtn = MakeButton(canvas, "ConnectButton", "연결", ref y);
        var disconnectBtn = MakeButton(canvas, "DisconnectButton", "연결 끊기", ref y);

        y -= 20f;
        var label1 = MakeLabel(canvas, "Servo1Label", "서보1: 90°", ref y, 22f, false);
        var slider1 = MakeSlider(canvas, "Servo1Slider", ref y);
        y -= 10f;
        var label2 = MakeLabel(canvas, "Servo2Label", "서보2: 90°", ref y, 22f, false);
        var slider2 = MakeSlider(canvas, "Servo2Slider", ref y);

        controller.portDropdown = dropdown;
        controller.connectButton = connectBtn;
        controller.disconnectButton = disconnectBtn;
        controller.servo1Slider = slider1;
        controller.servo2Slider = slider2;
        controller.servo1Label = label1;
        controller.servo2Label = label2;
        controller.statusText = MakeStatus(canvas);

        UnityEventTools.AddVoidPersistentListener(connectBtn.onClick, controller.Connect);
        UnityEventTools.AddVoidPersistentListener(disconnectBtn.onClick, controller.Disconnect);
        UnityEventTools.AddVoidPersistentListener(refreshBtn.onClick, controller.RefreshPortList);
        UnityEventTools.AddPersistentListener(slider1.onValueChanged, controller.OnServo1Slider);
        UnityEventTools.AddPersistentListener(slider2.onValueChanged, controller.OnServo2Slider);
    }

    private static TMP_Text MakeLabel(Canvas canvas, string name, string text, ref float y, float size, bool bold)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        Anchor(go.GetComponent<RectTransform>(), y, 260f, 30f);

        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Left;
        if (bold) tmp.fontStyle = FontStyles.Bold;

        y -= 34f;
        return tmp;
    }

    private static TMP_Dropdown MakeDropdown(Canvas canvas, ref float y)
    {
        var go = TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());
        go.name = "PortDropdown";
        go.transform.SetParent(canvas.transform, false);
        Anchor(go.GetComponent<RectTransform>(), y, 260f, 42f);

        var dd = go.GetComponent<TMP_Dropdown>();
        StyleSmallText(dd.captionText);
        StyleSmallText(dd.itemText);
        y -= 52f;
        return dd;
    }

    // TMP 기본값 14pt는 캔버스가 축소되면 흐릿하다. 포트 경로는 길어서 오토사이징이 안전하다.
    private static void StyleSmallText(TMP_Text t)
    {
        if (t == null) return;
        t.enableAutoSizing = true;
        t.fontSizeMin = 13f;
        t.fontSizeMax = 20f;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.color = new Color(0.1f, 0.1f, 0.1f);
    }

    private static Button MakeButton(Canvas canvas, string name, string text, ref float y)
    {
        var go = DefaultControls.CreateButton(new DefaultControls.Resources());
        go.name = name;
        go.transform.SetParent(canvas.transform, false);
        Anchor(go.GetComponent<RectTransform>(), y, 260f, 42f);

        var old = go.GetComponentInChildren<Text>(true);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var labelGO = new GameObject("Label", typeof(RectTransform));
        labelGO.transform.SetParent(go.transform, false);
        var tmp = labelGO.AddComponent<TextMeshProUGUI>();
        Stretch(tmp.rectTransform);
        tmp.text = text;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.black;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 12f;
        tmp.fontSizeMax = 20f;

        y -= 48f;
        return go.GetComponent<Button>();
    }

    private static Slider MakeSlider(Canvas canvas, string name, ref float y)
    {
        var go = DefaultControls.CreateSlider(new DefaultControls.Resources());
        go.name = name;
        go.transform.SetParent(canvas.transform, false);
        Anchor(go.GetComponent<RectTransform>(), y, 260f, 24f);

        var slider = go.GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 180f;
        slider.wholeNumbers = true;
        slider.SetValueWithoutNotify(90f);

        y -= 40f;
        return slider;
    }

    private static TMP_Text MakeStatus(Canvas canvas)
    {
        var go = new GameObject("StatusText", typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-30f, 30f);
        rt.sizeDelta = new Vector2(600f, 40f);

        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = "연결 안 됨";
        tmp.fontSize = 24f;
        tmp.color = Color.gray;
        tmp.alignment = TextAlignmentOptions.BottomRight;
        return tmp;
    }

    private static void Anchor(RectTransform rt, float y, float w, float h)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(30f, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
