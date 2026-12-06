using UnityEngine;
using UnityEngine.UI;
using System.IO;
using System.IO.Ports;
using System.Collections;
using System.Collections.Generic;
using TMPro;

/// <summary>
/// 아두이노와 시리얼로 통신하며 서보를 제어합니다.
///
/// [학생용 요약]
/// 이 파일은 고칠 필요가 없습니다. 아래 두 함수만 쓰면 됩니다.
///     SetServo1Angle(각도)   // 0 ~ 180
///     SetServo2Angle(각도)   // 0 ~ 180  (확장 과제용)
///
/// 슬라이더의 On Value Changed 에 SetServo1Angle 을 연결하면 바로 동작합니다.
/// </summary>
public class ArduinoServo : MonoBehaviour
{
    [Header("연결 설정")]
    [Tooltip("Windows는 COM3 같은 형태, Mac은 /dev/cu.usbmodem... 형태")]
    public string portName = "COM3";
    public int baudRate = 9600;
    [Tooltip("켜면 Connect를 누를 때마다 아두이노 포트를 자동으로 찾습니다")]
    public bool autoDetectPort = true;

    [Header("서보 각도 범위")]
    public float minAngle = 0f;
    public float maxAngle = 180f;

    [Header("3D 모델 (선택)")]
    [Tooltip("서보1 각도에 맞춰 회전시킬 3D 오브젝트")]
    public Transform servo1Model;
    public Transform servo2Model;
    [Tooltip("모델을 어느 축으로 돌릴지")]
    public Vector3 rotationAxis = Vector3.up;
    [Tooltip("모델이 반대로 돌면 -1로 바꾸세요")]
    public float modelSign = 1f;

    [Header("UI (선택)")]
    public TMP_Text statusText;
    public TMP_Dropdown portDropdown;
    public Button connectButton;
    public Button disconnectButton;
    public Slider servo1Slider;
    public Slider servo2Slider;
    public TMP_Text servo1Label;
    public TMP_Text servo2Label;

    [Header("고급 설정")]
    [Tooltip("포트를 열면 보드가 리셋됩니다. 스케치가 뜰 때까지 기다리는 시간(초)")]
    public float boardResetDelay = 2f;
    [Tooltip("슬라이더를 끄는 동안 명령을 보내는 최소 간격(초)")]
    public float sendInterval = 0.05f;

    private SerialPort serialPort;
    private bool isConnected;
    private bool boardReady;

    private float servo1Angle = 90f;
    private float servo2Angle = 90f;

    // 슬라이더는 매 프레임 값이 바뀐다. 그대로 보내면 9600 baud를 넘겨
    // 명령이 밀리므로, 최신 값만 들고 있다가 일정 간격으로 보낸다.
    private float pending1, pending2;
    private bool pending1Set, pending2Set;
    private float lastSend1, lastSend2;

    void Start()
    {
        RefreshPortList();

        SetupSlider(servo1Slider, servo1Angle);
        SetupSlider(servo2Slider, servo2Angle);
        UpdateModel(servo1Model, servo1Angle);
        UpdateModel(servo2Model, servo2Angle);
        UpdateLabels();

        SetStatus("연결 안 됨");
        RefreshUI();
    }

    void Update()
    {
        Flush(ref pending1Set, ref pending1, ref lastSend1, ref servo1Angle, SetServo1Angle);
        Flush(ref pending2Set, ref pending2, ref lastSend2, ref servo2Angle, SetServo2Angle);
        ReadFromArduino();
    }

    // ===== 학생이 쓰는 함수 =====

    public void SetServo1Angle(float angle)
    {
        servo1Angle = Mathf.Clamp(angle, minAngle, maxAngle);
        Send($"SERVO1:{servo1Angle:F0}");
        UpdateModel(servo1Model, servo1Angle);
        if (servo1Slider != null) servo1Slider.SetValueWithoutNotify(servo1Angle);
        UpdateLabels();
    }

    public void SetServo2Angle(float angle)
    {
        servo2Angle = Mathf.Clamp(angle, minAngle, maxAngle);
        Send($"SERVO2:{servo2Angle:F0}");
        UpdateModel(servo2Model, servo2Angle);
        if (servo2Slider != null) servo2Slider.SetValueWithoutNotify(servo2Angle);
        UpdateLabels();
    }

    // 슬라이더에 연결하는 함수 (전송 간격을 알아서 조절해 줌)
    public void OnServo1Slider(float value)
    {
        pending1 = value; pending1Set = true;
        UpdateModel(servo1Model, value);   // 화면은 즉시 반응
        servo1Angle = value;
        UpdateLabels();
    }

    public void OnServo2Slider(float value)
    {
        pending2 = value; pending2Set = true;
        UpdateModel(servo2Model, value);
        servo2Angle = value;
        UpdateLabels();
    }

    public void CenterServos()
    {
        SetServo1Angle(90f);
        SetServo2Angle(90f);
    }

    // ===== 연결 =====

    public void Connect()
    {
        if (isConnected) return;

        // 우선순위: 드롭다운 선택 > 자동 감지 > 인스펙터에 적어둔 Port Name.
        // 드롭다운을 아직 안 만든 단계에서도 인스펙터에 직접 적어서 연결할 수 있어야 한다.
        string chosen = GetSelectedPort();
        if (chosen == null && autoDetectPort) chosen = DetectPort();
        if (chosen == null && !string.IsNullOrWhiteSpace(portName)) chosen = portName.Trim();

        if (chosen == null)
        {
            var found = ListPorts();
            SetStatus(found.Count > 0 ? "포트를 선택하세요" : "포트를 찾을 수 없음", true);
            Debug.LogWarning(found.Count > 0
                ? $"[ArduinoServo] 포트를 고르세요: {string.Join(", ", found)}"
                : "[ArduinoServo] 아두이노를 찾을 수 없습니다. USB 연결을 확인하세요.");
            RefreshPortList();
            return;
        }

        portName = chosen;

        try
        {
            serialPort = new SerialPort(portName, baudRate);
            serialPort.ReadTimeout = 1;
            serialPort.Open();
            serialPort.DtrEnable = true;
            isConnected = true;
            StartCoroutine(WaitForBoard());
        }
        catch (System.Exception e)
        {
            // 가장 흔한 원인: Arduino IDE의 시리얼 모니터가 포트를 잡고 있음
            Debug.LogError($"[ArduinoServo] '{portName}' 연결 실패: {e.Message}\n" +
                           "→ Arduino IDE의 시리얼 모니터가 열려 있으면 닫으세요.");
            SetStatus($"연결 실패: {e.Message}", true);
            serialPort = null;
            isConnected = false;
        }

        RefreshUI();
    }

    // 포트를 열면 보드가 리셋된다. 이때 보낸 명령은 사라지므로 기다렸다가 UI를 연다.
    private IEnumerator WaitForBoard()
    {
        boardReady = false;
        SetStatus($"{portName} 연결됨 — 보드 준비 중...");
        RefreshUI();

        yield return new WaitForSeconds(boardResetDelay);

        if (!isConnected || serialPort == null || !serialPort.IsOpen) yield break;

        try { serialPort.DiscardInBuffer(); } catch (System.Exception) { }

        boardReady = true;
        SetStatus($"{portName} 연결됨");
        RefreshUI();

        // 연결되면 현재 화면 각도를 실물에 맞춰 준다
        SetServo1Angle(servo1Angle);
        SetServo2Angle(servo2Angle);
    }

    public void Disconnect()
    {
        boardReady = false;
        if (serialPort != null && serialPort.IsOpen)
        {
            serialPort.Close();
            serialPort.Dispose();
        }
        serialPort = null;
        isConnected = false;
        SetStatus("연결 끊김");
        RefreshUI();
    }

    void OnApplicationQuit() => Disconnect();

    // ===== 통신 =====

    private void Send(string command)
    {
        if (!isConnected || !boardReady || serialPort == null || !serialPort.IsOpen) return;

        try
        {
            serialPort.WriteLine(command);
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[ArduinoServo] 전송 실패: {e.Message}");
            Disconnect();
        }
    }

    private void ReadFromArduino()
    {
        if (!isConnected || serialPort == null || !serialPort.IsOpen) return;

        try
        {
            while (serialPort.BytesToRead > 0)
            {
                string message = serialPort.ReadLine();
                Debug.Log($"[아두이노] {message}");
            }
        }
        catch (System.TimeoutException) { }
        catch (System.Exception e)
        {
            Debug.LogError($"[ArduinoServo] 수신 오류: {e.Message}");
            Disconnect();
        }
    }

    // ===== 포트 찾기 =====

    // Mac/Linux는 /dev를 직접 본다. SerialPort.GetPortNames()가 macOS에서
    // /dev/cu.* 를 돌려주지 않는데, 아두이노에는 cu 쪽을 써야 하기 때문이다.
    public List<string> ListPorts()
    {
        var found = new List<string>();

        if (Directory.Exists("/dev"))
        {
            foreach (string pattern in new[] { "cu.usbmodem*", "cu.usbserial*", "cu.wchusbserial*", "ttyACM*", "ttyUSB*" })
            {
                try { found.AddRange(Directory.GetFiles("/dev", pattern)); }
                catch (System.Exception) { }
            }
        }
        else
        {
            foreach (string p in SerialPort.GetPortNames())
                if (p.StartsWith("COM")) found.Add(p);
        }

        return found;
    }

    // Windows의 COM3은 블루투스일 수도 있어 이름만으로는 알 수 없다.
    // 확신이 설 때만 자동 선택하고, 아니면 사용자가 고르게 둔다.
    private string DetectPort()
    {
        var found = ListPorts();
        if (found.Count == 0) return null;
        if (Directory.Exists("/dev") || found.Count == 1) return found[0];
        return null;
    }

    public void RefreshPortList()
    {
        if (portDropdown == null) return;

        var found = ListPorts();
        portDropdown.ClearOptions();

        if (found.Count == 0)
        {
            portDropdown.AddOptions(new List<string> { "(포트 없음)" });
            portDropdown.interactable = false;
            return;
        }

        portDropdown.AddOptions(found);
        portDropdown.interactable = true;

        string detected = DetectPort();
        int index = detected != null ? found.IndexOf(detected) : 0;
        portDropdown.SetValueWithoutNotify(Mathf.Max(0, index));
        portDropdown.RefreshShownValue();
    }

    private string GetSelectedPort()
    {
        if (portDropdown == null || portDropdown.options.Count == 0) return null;
        string v = portDropdown.options[portDropdown.value].text;
        return v.StartsWith("(") ? null : v;
    }

    // ===== 내부 =====

    private void Flush(ref bool pendingSet, ref float pendingValue, ref float lastTime,
                       ref float currentAngle, System.Action<float> setter)
    {
        if (!pendingSet) return;
        if (Time.unscaledTime - lastTime < sendInterval) return;

        pendingSet = false;
        lastTime = Time.unscaledTime;
        setter(pendingValue);
    }

    private void UpdateModel(Transform model, float angle)
    {
        if (model == null) return;
        // 90도를 중립으로 보고 그만큼 돌린다
        model.localRotation = Quaternion.AngleAxis((angle - 90f) * modelSign, rotationAxis);
    }

    private void SetupSlider(Slider slider, float value)
    {
        if (slider == null) return;
        slider.minValue = minAngle;
        slider.maxValue = maxAngle;
        slider.wholeNumbers = true;
        slider.SetValueWithoutNotify(value);
    }

    private void UpdateLabels()
    {
        if (servo1Label != null) servo1Label.text = $"서보1: {servo1Angle:F0}°";
        if (servo2Label != null) servo2Label.text = $"서보2: {servo2Angle:F0}°";
    }

    private void SetStatus(string message, bool isError = false)
    {
        if (statusText == null) return;
        statusText.text = message;
        statusText.color = isError ? new Color(0.9f, 0.3f, 0.3f)
                                   : (boardReady ? new Color(0.3f, 0.8f, 0.4f) : Color.gray);
    }

    private void RefreshUI()
    {
        bool ready = isConnected && boardReady;
        if (connectButton != null) connectButton.interactable = !isConnected;
        if (disconnectButton != null) disconnectButton.interactable = isConnected;
        if (servo1Slider != null) servo1Slider.interactable = ready;
        if (servo2Slider != null) servo2Slider.interactable = ready;
    }

    public bool IsReady() => isConnected && boardReady;
}
