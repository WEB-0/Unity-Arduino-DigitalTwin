using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using TMPro;
using System.Linq;
using System.Collections.Generic;

/// <summary>
/// Scene_DT의 UI 배선과 레이아웃을 코드로 재현합니다.
/// 프리팹 오버라이드와 씬 참조를 Unity API가 처리하므로 수동 연결보다 안전합니다.
/// 여러 번 실행해도 같은 결과가 되도록 작성했습니다(멱등).
/// </summary>
public static class DTSceneWiring
{
    private const string ScenePath = "Assets/Project_DT/Scene_DT.unity";
    private const string PrefabPath = "Assets/Project_DT/Canvas.prefab";

    // 슬라이더가 servo1을 완전히 대체하므로 더 이상 필요 없는 버튼들
    private static readonly string[] ObsoleteButtons = { "servo0", "servol90" };

    // 위에서 아래로 놓일 순서
    private static readonly string[] ButtonOrder =
    {
        "ConnectButton", "DisconnectButton",
        "LedOnButton", "LedOffButton",
        "ServoCounterClockwise", "ServoClockwise",
        "Servo2Counter", "Servo2Clock"
    };

    private static readonly string[] RequiresConnection =
    {
        "DisconnectButton", "LedOnButton", "LedOffButton"
    };

    private static readonly string[] HoldRepeatButtons =
    {
        "ServoClockwise", "ServoCounterClockwise", "Servo2Clock", "Servo2Counter"
    };

    private const float RefWidth = 1920f;
    private const float RefHeight = 1080f;
    private const float ButtonW = 220f;
    private const float ButtonH = 44f;
    private const float ButtonGap = 6f;
    private const float MarginX = 28f;
    private const float MarginY = 28f;

    [MenuItem("Tools/Digital Twin/Wire Up UI")]
    public static void WireUp()
    {
        // 씬을 열기 전에 프리팹에서 지워야 인스턴스에 깔끔하게 반영된다
        RemoveObsoleteButtons();

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var controller = Object.FindFirstObjectByType<ArduinoSerialController>();
        var canvas = Object.FindFirstObjectByType<Canvas>();
        if (controller == null || canvas == null)
        {
            Debug.LogError("[DTWiring] ArduinoSerialController 또는 Canvas를 찾지 못했습니다.");
            EditorApplication.Exit(1);
            return;
        }

        ConfigureScaler(canvas);

        var buttons = canvas.GetComponentsInChildren<Button>(true)
                            .ToDictionary(b => b.gameObject.name, b => b);
        Debug.Log($"[DTWiring] 버튼 {buttons.Count}개: {string.Join(", ", buttons.Keys)}");

        float y = LayoutButtons(buttons);

        TMP_Text statusText = BuildStatusText(canvas);
        TMP_Dropdown portDropdown = BuildPortDropdown(canvas, controller, ref y);

        Slider slider1 = BuildServoSlider(canvas, "Servo1", ref y,
                                          controller.OnServo1SliderChanged, out TMP_Text label1);
        Slider slider2 = BuildServoSlider(canvas, "Servo2", ref y,
                                          controller.OnServo2SliderChanged, out TMP_Text label2);

        // 프로그램 리셋 버튼 — 서보를 초기 상태(90도)로 재초기화
        BuildResetButton(canvas, controller, ref y);

        // 시각화 대상 찾기. 아래 StripVisualCalls가 버튼의 단서를 지우므로,
        // 두 번째 실행부터는 이미 연결된 값이나 이름으로 되찾아야 한다(멱등성).
        ServoMotorController visual1 = ResolveVisual(controller, "servo1Visual",
                                                     buttons, "ServoCounterClockwise", "ServoContoller1");
        ServoMotorController visual2 = ResolveVisual(controller, "servo2Visual",
                                                     buttons, "Servo2Clock", "ServoContoller2");

        // 버튼이 ServoMotorController를 직접 돌리면, 컨트롤러의 SetRotation과 두 경로가 싸운다.
        // 시각화는 ArduinoSerialController 한 곳만 담당하도록 버튼에서 떼어낸다.
        StripVisualCalls(buttons);

        var so = new SerializedObject(controller);
        SetRef(so, "portDropdown", portDropdown);
        SetRef(so, "servo1Visual", visual1);
        SetRef(so, "servo2Visual", visual2);
        SetRef(so, "statusText", statusText);
        SetRef(so, "servo1Slider", slider1);
        SetRef(so, "servo1AngleLabel", label1);
        SetRef(so, "servo2Slider", slider2);
        SetRef(so, "servo2AngleLabel", label2);
        SetRef(so, "connectButton", Get(buttons, "ConnectButton"));
        SetRef(so, "disconnectButton", Get(buttons, "DisconnectButton"));
        SetRef(so, "servo1DecreaseButton", Get(buttons, "ServoClockwise"));
        SetRef(so, "servo1IncreaseButton", Get(buttons, "ServoCounterClockwise"));
        SetRef(so, "servo2IncreaseButton", Get(buttons, "Servo2Clock"));
        SetRef(so, "servo2DecreaseButton", Get(buttons, "Servo2Counter"));

        var required = RequiresConnection.Select(n => Get(buttons, n)).Where(b => b != null).ToList();
        var arrayProp = so.FindProperty("requiresConnection");
        arrayProp.arraySize = required.Count;
        for (int i = 0; i < required.Count; i++)
            arrayProp.GetArrayElementAtIndex(i).objectReferenceValue = required[i];
        Debug.Log($"[DTWiring] requiresConnection {required.Count}개 등록");

        so.ApplyModifiedPropertiesWithoutUndo();

        int added = 0;
        foreach (string name in HoldRepeatButtons)
        {
            var button = Get(buttons, name);
            if (button == null) continue;
            if (button.GetComponent<HoldRepeatButton>() == null)
            {
                Undo.AddComponent<HoldRepeatButton>(button.gameObject);
                added++;
            }
        }
        Debug.Log($"[DTWiring] HoldRepeatButton {added}개 추가");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[DTWiring] 완료: 씬 저장됨");
    }

    // 우선순위: 이미 연결된 값 > 버튼 onClick의 단서 > 오브젝트 이름.
    // 첫 실행은 onClick에서, 이후 실행은 기존 값에서 찾으므로 몇 번을 돌려도 같은 결과가 된다.
    private static ServoMotorController ResolveVisual(ArduinoSerialController controller, string field,
                                                      Dictionary<string, Button> buttons,
                                                      string buttonName, string fallbackObjectName)
    {
        var so = new SerializedObject(controller);
        var current = so.FindProperty(field).objectReferenceValue as ServoMotorController;
        if (current != null)
        {
            Debug.Log($"[DTWiring] {field}: 기존 연결 유지 = {current.gameObject.name}");
            return current;
        }

        var fromButton = FindVisualTarget(buttons, buttonName);
        if (fromButton != null) return fromButton;

        var byName = Object.FindObjectsByType<ServoMotorController>(FindObjectsSortMode.None)
                           .FirstOrDefault(s => s.gameObject.name == fallbackObjectName);
        if (byName != null)
        {
            Debug.Log($"[DTWiring] {field}: 이름으로 찾음 = {fallbackObjectName}");
            return byName;
        }

        Debug.LogError($"[DTWiring] {field}: 시각화 대상을 찾지 못했습니다!");
        return null;
    }

    // 버튼 onClick에 걸린 ServoMotorController 대상을 찾아 반환 (제거 전에 호출해야 함)
    private static ServoMotorController FindVisualTarget(Dictionary<string, Button> buttons, string buttonName)
    {
        var button = Get(buttons, buttonName);
        if (button == null) return null;

        for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
        {
            if (button.onClick.GetPersistentTarget(i) is ServoMotorController smc)
            {
                Debug.Log($"[DTWiring] '{buttonName}'의 시각화 대상 = {smc.gameObject.name}");
                return smc;
            }
        }
        Debug.LogWarning($"[DTWiring] '{buttonName}'에서 ServoMotorController를 찾지 못했습니다.");
        return null;
    }

    private static void StripVisualCalls(Dictionary<string, Button> buttons)
    {
        int removed = 0;
        foreach (var button in buttons.Values)
        {
            // 인덱스가 밀리므로 뒤에서부터 제거
            for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            {
                if (button.onClick.GetPersistentTarget(i) is ServoMotorController)
                {
                    UnityEventTools.RemovePersistentListener(button.onClick, i);
                    removed++;
                }
            }
            EditorUtility.SetDirty(button);
        }
        Debug.Log($"[DTWiring] 버튼에서 ServoMotorController 직접 호출 {removed}개 제거");
    }

    private static void RemoveObsoleteButtons()
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        bool changed = false;

        foreach (string name in ObsoleteButtons)
        {
            var target = root.GetComponentsInChildren<Transform>(true)
                             .FirstOrDefault(t => t.name == name);
            if (target != null)
            {
                Object.DestroyImmediate(target.gameObject);
                Debug.Log($"[DTWiring] 프리팹에서 '{name}' 삭제");
                changed = true;
            }
        }

        if (changed) PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        else Debug.Log("[DTWiring] 삭제할 버튼 없음 (이미 정리됨)");

        PrefabUtility.UnloadPrefabContents(root);
    }

    // Constant Pixel Size는 해상도가 바뀌어도 UI 크기가 그대로라 맥/윈도우에서 제각각으로 보인다.
    private static void ConfigureScaler(Canvas canvas)
    {
        var scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = Undo.AddComponent<CanvasScaler>(canvas.gameObject);

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        EditorUtility.SetDirty(scaler);
        Debug.Log("[DTWiring] CanvasScaler -> ScaleWithScreenSize 1920x1080, match 0.5");
    }

    private static float LayoutButtons(Dictionary<string, Button> buttons)
    {
        float y = -MarginY;
        int placed = 0;
        foreach (string name in ButtonOrder)
        {
            if (!buttons.TryGetValue(name, out var button)) continue;

            var rt = button.GetComponent<RectTransform>();
            Undo.RecordObject(rt, "Layout Button");
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(MarginX, y);
            rt.sizeDelta = new Vector2(ButtonW, ButtonH);
            EditorUtility.SetDirty(rt);

            StretchLabel(button);
            y -= ButtonH + ButtonGap;
            placed++;
        }
        Debug.Log($"[DTWiring] 버튼 {placed}개 좌상단 정렬");
        return y;
    }

    private static void StretchLabel(Button button)
    {
        var label = button.GetComponentInChildren<TMP_Text>(true);
        if (label == null) return;

        var lrt = label.rectTransform;
        Undo.RecordObject(lrt, "Layout Label");
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = Vector2.zero;
        lrt.offsetMax = Vector2.zero;

        Undo.RecordObject(label, "Label Style");
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMin = 10f;
        label.fontSizeMax = 22f;
        EditorUtility.SetDirty(label);
    }

    private static TMP_Text BuildStatusText(Canvas canvas)
    {
        var tmp = FindOrCreateText(canvas, "StatusText");
        var rt = tmp.rectTransform;
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-MarginX, MarginY);
        rt.sizeDelta = new Vector2(700f, 40f);

        tmp.text = "Status: Disconnected";
        tmp.fontSize = 24f;
        tmp.enableAutoSizing = false;
        tmp.color = Color.gray;
        tmp.alignment = TextAlignmentOptions.BottomRight;
        EditorUtility.SetDirty(tmp);

        Debug.Log("[DTWiring] StatusText -> 우하단, 24pt");
        return tmp;
    }

    // Windows에서는 COM 포트 이름만으로 아두이노를 구분할 수 없으므로
    // 학생이 직접 고를 수 있는 드롭다운과 새로고침 버튼이 필요하다.
    private static TMP_Dropdown BuildPortDropdown(Canvas canvas, ArduinoSerialController controller, ref float y)
    {
        y -= 20f;

        // 이게 무슨 목록인지 알 수 있게 제목을 붙임
        var caption = FindOrCreateText(canvas, "PortCaption");
        var crt = caption.rectTransform;
        crt.anchorMin = new Vector2(0f, 1f);
        crt.anchorMax = new Vector2(0f, 1f);
        crt.pivot = new Vector2(0f, 1f);
        crt.anchoredPosition = new Vector2(MarginX, y);
        crt.sizeDelta = new Vector2(ButtonW, 28f);
        caption.text = "Arduino Port";
        caption.fontSize = 20f;
        caption.enableAutoSizing = false;
        caption.color = Color.white;
        caption.alignment = TextAlignmentOptions.Left;
        EditorUtility.SetDirty(caption);

        y -= 30f;

        var existing = canvas.GetComponentsInChildren<TMP_Dropdown>(true)
                             .FirstOrDefault(d => d.gameObject.name == "PortDropdown");

        TMP_Dropdown dropdown;
        if (existing != null)
        {
            dropdown = existing;
            Debug.Log("[DTWiring] 기존 PortDropdown 재사용");
        }
        else
        {
            var go = TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());
            go.name = "PortDropdown";
            Undo.RegisterCreatedObjectUndo(go, "Create PortDropdown");
            go.transform.SetParent(canvas.transform, false);
            dropdown = go.GetComponent<TMP_Dropdown>();
            Debug.Log("[DTWiring] PortDropdown 생성");
        }

        var rt = dropdown.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(MarginX, y);
        rt.sizeDelta = new Vector2(ButtonW, ButtonH);   // 버튼과 같은 높이로 맞춤
        StyleDropdown(dropdown);
        EditorUtility.SetDirty(dropdown);

        // 드롭다운과 버튼이 둘 다 흰색이라 바짝 붙으면 한 덩어리로 보인다
        y -= ButtonH + 16f;

        // 새로고침 버튼 — 실행 중에 보드를 다시 꽂아도 목록을 갱신할 수 있게
        var refreshExisting = canvas.GetComponentsInChildren<Button>(true)
                                    .FirstOrDefault(b => b.gameObject.name == "RefreshPortsButton");
        if (refreshExisting == null)
        {
            var rgo = DefaultControls.CreateButton(new DefaultControls.Resources());
            rgo.name = "RefreshPortsButton";
            Undo.RegisterCreatedObjectUndo(rgo, "Create RefreshPortsButton");
            rgo.transform.SetParent(canvas.transform, false);

            // uGUI 기본 버튼은 레거시 Text를 쓰므로 TMP로 교체
            var oldLabel = rgo.GetComponentInChildren<Text>(true);
            if (oldLabel != null) Object.DestroyImmediate(oldLabel.gameObject);

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(rgo.transform, false);
            var tmp = labelGo.AddComponent<TextMeshProUGUI>();
            Stretch(tmp.rectTransform);
            tmp.text = "Refresh Ports";
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.black;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 10f;
            tmp.fontSizeMax = 20f;

            refreshExisting = rgo.GetComponent<Button>();
            UnityEventTools.AddVoidPersistentListener(refreshExisting.onClick, controller.RefreshPortList);
            Debug.Log("[DTWiring] RefreshPortsButton 생성 및 RefreshPortList 연결");
        }

        var rrt = refreshExisting.GetComponent<RectTransform>();
        rrt.anchorMin = new Vector2(0f, 1f);
        rrt.anchorMax = new Vector2(0f, 1f);
        rrt.pivot = new Vector2(0f, 1f);
        rrt.anchoredPosition = new Vector2(MarginX, y);
        rrt.sizeDelta = new Vector2(ButtonW, ButtonH);
        EditorUtility.SetDirty(refreshExisting);

        y -= ButtonH + ButtonGap;
        return dropdown;
    }

    // 프로그램 리셋 버튼. 여러 번 실행해도 하나만 생기도록 이름으로 찾아 재사용(멱등).
    // 연결 여부와 무관하게 눌리게 둔다 — 연결 안 됐어도 앱 상태는 초기화할 수 있어야 하므로.
    private static void BuildResetButton(Canvas canvas, ArduinoSerialController controller, ref float y)
    {
        y -= 16f;

        var existing = canvas.GetComponentsInChildren<Button>(true)
                            .FirstOrDefault(b => b.gameObject.name == "ResetButton");
        if (existing == null)
        {
            var go = DefaultControls.CreateButton(new DefaultControls.Resources());
            go.name = "ResetButton";
            Undo.RegisterCreatedObjectUndo(go, "Create ResetButton");
            go.transform.SetParent(canvas.transform, false);

            // uGUI 기본 버튼은 레거시 Text를 쓰므로 TMP로 교체
            var oldLabel = go.GetComponentInChildren<Text>(true);
            if (oldLabel != null) Object.DestroyImmediate(oldLabel.gameObject);

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            var tmp = labelGo.AddComponent<TextMeshProUGUI>();
            Stretch(tmp.rectTransform);
            tmp.text = "Reset";
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.black;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 10f;
            tmp.fontSizeMax = 20f;

            existing = go.GetComponent<Button>();
            UnityEventTools.AddVoidPersistentListener(existing.onClick, controller.ResetProgram);
            Debug.Log("[DTWiring] ResetButton 생성 및 ResetProgram 연결");
        }
        else
        {
            Debug.Log("[DTWiring] 기존 ResetButton 재사용");
        }

        var rt = existing.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(MarginX, y);
        rt.sizeDelta = new Vector2(ButtonW, ButtonH);
        EditorUtility.SetDirty(existing);

        y -= ButtonH + ButtonGap;
    }

    // TMP_DefaultControls는 라벨을 fontSize 14로 만든다. 1920x1080 기준 캔버스가
    // 실제 창 크기에 맞춰 축소되면 10px 아래로 떨어져 흐릿하고 읽기 힘들다.
    // 포트 경로("/dev/cu.usbmodem11201")는 길어서 고정 크기로는 잘리므로 오토사이징을 쓴다.
    private static void StyleDropdown(TMP_Dropdown dropdown)
    {
        StyleDropdownText(dropdown.captionText);
        StyleDropdownText(dropdown.itemText);

        // 글자를 키운 만큼 목록 항목 높이도 키움
        if (dropdown.itemText != null)
        {
            var item = dropdown.itemText.rectTransform.parent as RectTransform;
            if (item != null) item.sizeDelta = new Vector2(item.sizeDelta.x, 32f);
        }

        if (dropdown.template != null)
            dropdown.template.sizeDelta = new Vector2(dropdown.template.sizeDelta.x, 160f);

        Debug.Log("[DTWiring] 드롭다운 글자 오토사이징 13~20pt로 조정");
    }

    private static void StyleDropdownText(TMP_Text text)
    {
        if (text == null) return;
        text.enableAutoSizing = true;
        text.fontSizeMin = 13f;
        text.fontSizeMax = 20f;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.color = new Color(0.1f, 0.1f, 0.1f);
        EditorUtility.SetDirty(text);
    }

    private static Slider BuildServoSlider(Canvas canvas, string prefix, ref float y,
                                           UnityAction<float> callback, out TMP_Text label)
    {
        y -= 20f;

        label = FindOrCreateText(canvas, prefix + "AngleLabel");
        var lrt = label.rectTransform;
        lrt.anchorMin = new Vector2(0f, 1f);
        lrt.anchorMax = new Vector2(0f, 1f);
        lrt.pivot = new Vector2(0f, 1f);
        lrt.anchoredPosition = new Vector2(MarginX, y);
        lrt.sizeDelta = new Vector2(ButtonW, 30f);
        label.text = prefix + ": 90°";
        label.fontSize = 22f;
        label.enableAutoSizing = false;
        label.alignment = TextAlignmentOptions.Left;
        EditorUtility.SetDirty(label);

        y -= 34f;

        string sliderName = prefix + "Slider";
        var existing = canvas.GetComponentsInChildren<Slider>(true)
                             .FirstOrDefault(s => s.gameObject.name == sliderName);
        if (existing != null)
        {
            PositionSlider(existing.GetComponent<RectTransform>(), y);
            y -= 40f;
            Debug.Log($"[DTWiring] 기존 {sliderName} 재사용");
            return existing;
        }

        var go = new GameObject(sliderName, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, "Create " + sliderName);
        go.transform.SetParent(canvas.transform, false);
        PositionSlider(go.GetComponent<RectTransform>(), y);
        y -= 40f;

        var slider = go.AddComponent<Slider>();

        var background = CreateChildImage(go, "Background", new Color(0.16f, 0.16f, 0.18f, 1f));
        Stretch(background.rectTransform);

        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(go.transform, false);
        var fillAreaRt = fillArea.GetComponent<RectTransform>();
        Stretch(fillAreaRt);
        fillAreaRt.offsetMin = new Vector2(8f, 0f);
        fillAreaRt.offsetMax = new Vector2(-8f, 0f);

        var fill = CreateChildImage(fillArea, "Fill", new Color(0.29f, 0.62f, 0.91f, 1f));
        var fillRt = fill.rectTransform;
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.sizeDelta = new Vector2(12f, 0f);

        var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(go.transform, false);
        var handleAreaRt = handleArea.GetComponent<RectTransform>();
        Stretch(handleAreaRt);
        handleAreaRt.offsetMin = new Vector2(8f, 0f);
        handleAreaRt.offsetMax = new Vector2(-8f, 0f);

        var handle = CreateChildImage(handleArea, "Handle", Color.white);
        var handleRt = handle.rectTransform;
        handleRt.anchorMin = Vector2.zero;
        handleRt.anchorMax = new Vector2(0f, 1f);
        handleRt.sizeDelta = new Vector2(18f, 0f);

        slider.fillRect = fillRt;
        slider.handleRect = handleRt;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 180f;
        slider.wholeNumbers = true;
        slider.SetValueWithoutNotify(90f);

        // 전송 간격은 컨트롤러가 조절하므로 여기서는 값만 넘긴다
        UnityEventTools.AddPersistentListener(slider.onValueChanged, callback);
        EditorUtility.SetDirty(slider);

        Debug.Log($"[DTWiring] {sliderName} 생성 및 {callback.Method.Name} 연결");
        return slider;
    }

    private static void PositionSlider(RectTransform rt, float y)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(MarginX, y);
        rt.sizeDelta = new Vector2(ButtonW, 24f);
    }

    private static TMP_Text FindOrCreateText(Canvas canvas, string name)
    {
        var existing = canvas.GetComponentsInChildren<TMP_Text>(true)
                             .FirstOrDefault(t => t.gameObject.name == name);
        if (existing != null) return existing;

        var go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        go.transform.SetParent(canvas.transform, false);
        return go.AddComponent<TextMeshProUGUI>();
    }

    private static Image CreateChildImage(GameObject parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        return img;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static Button Get(Dictionary<string, Button> map, string name)
    {
        if (map.TryGetValue(name, out var b)) return b;
        Debug.LogWarning($"[DTWiring] 버튼 '{name}' 없음");
        return null;
    }

    private static void SetRef(SerializedObject so, string field, Object value)
    {
        var prop = so.FindProperty(field);
        if (prop == null)
        {
            Debug.LogWarning($"[DTWiring] 필드 '{field}'를 찾지 못했습니다.");
            return;
        }
        prop.objectReferenceValue = value;
        Debug.Log($"[DTWiring] {field} <- {(value == null ? "null" : value.name)}");
    }
}
