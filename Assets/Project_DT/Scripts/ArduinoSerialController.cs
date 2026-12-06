using UnityEngine;
using System.IO;
using System.IO.Ports;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.UI;
using TMPro;

public class ArduinoSerialController : MonoBehaviour
{
    // --- 유니티 에디터에서 설정할 수 있는 변수들 ---
    [Header("Serial Port Settings")]
    [Tooltip("Windows는 COM5 형태, Mac/Linux는 /dev/cu.usbmodemXXXX 형태")]
    [SerializeField] private string portName = "COM5";
    [SerializeField] private int baudRate = 9600;
    [Tooltip("켜면 연결할 때 아두이노로 보이는 포트를 자동으로 찾아 portName에 채움")]
    [SerializeField] private bool autoDetectPort = true;
    [Tooltip("포트를 열면 보드가 DTR로 리셋된다. 부트로더가 끝나고 스케치가 뜰 때까지 기다릴 시간(초)")]
    [SerializeField] private float boardResetDelay = 2f;

    [Header("UI Elements (Optional)")]
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private TMP_InputField portNameInput;
    [Tooltip("연결 가능한 포트 목록. Windows에서는 자동 감지가 확실하지 않아 직접 고를 수단이 필요하다")]
    [SerializeField] private TMP_Dropdown portDropdown;

    [Header("UI Feedback (Optional)")]
    [Tooltip("연결됐을 때만 눌리게 할 버튼들")]
    [SerializeField] private Button[] requiresConnection;
    [Tooltip("연결이 끊겼을 때만 눌리게 할 버튼 (Connect)")]
    [SerializeField] private Button connectButton;
    [Tooltip("연결돼 있으면 보드 초기화 중에도 눌려야 하는 버튼 (Disconnect)")]
    [SerializeField] private Button disconnectButton;
    [SerializeField] private Button servo1IncreaseButton;
    [SerializeField] private Button servo1DecreaseButton;
    [SerializeField] private Button servo2IncreaseButton;
    [SerializeField] private Button servo2DecreaseButton;

    [Header("Servo Sliders (Optional)")]
    [SerializeField] private Slider servo1Slider;
    [SerializeField] private TMP_Text servo1AngleLabel;
    [SerializeField] private Slider servo2Slider;
    [SerializeField] private TMP_Text servo2AngleLabel;
    [Tooltip("슬라이더를 끄는 동안 명령을 보내는 최소 간격(초). 9600 baud가 막히지 않도록 조절")]
    [SerializeField] private float sliderSendInterval = 0.05f;

    [Header("Servo Control Settings")]
    [SerializeField] private float servoMinAngle = 0f;
    [SerializeField] private float servoMaxAngle = 180f;
    [SerializeField] private float angleStep = 10f;

    [Header("Servo Visuals (Optional)")]
    [Tooltip("각도 변화에 맞춰 함께 회전시킬 3D 서보. 아두이노 없이도 동작 확인 가능")]
    [SerializeField] private ServoMotorController servo1Visual;
    [SerializeField] private ServoMotorController servo2Visual;
    [Tooltip("두 서보는 마주 보게 달려 있어 각도 증가 시 도는 방향이 서로 반대다. -1이면 뒤집어 돌린다")]
    [SerializeField] private float servo1VisualSign = -1f;
    [SerializeField] private float servo2VisualSign = 1f;

    // --- 내부적으로 사용할 변수 ---
    private SerialPort serialPort;
    private bool isConnected = false;

    // 포트를 연 직후 보드가 리셋되므로, 스케치가 뜨기 전에 보낸 명령은 사라진다.
    // 준비될 때까지 버튼을 잠가 명령이 조용히 유실되는 것을 막는다.
    private bool boardReady = false;

    // 슬라이더는 드래그 중 매 프레임 값이 바뀐다. 그대로 보내면 9600 baud를 넘겨
    // 명령이 밀리므로, 최신 값만 들고 있다가 일정 간격으로 한 번씩 보낸다.
    private float pendingServo1Angle;
    private bool servo1SendPending;
    private float lastServo1SendTime;

    private float pendingServo2Angle;
    private bool servo2SendPending;
    private float lastServo2SendTime;

    private float currentServo1Angle = 90f; // 핀 9번
    private float currentServo2Angle = 90f; // 핀 11번

    void Start()
    {
        if (autoDetectPort)
        {
            string detected = DetectArduinoPort();
            if (!string.IsNullOrEmpty(detected))
            {
                portName = detected;
                Debug.Log($"Auto-detected Arduino port: {portName}");
            }
        }

        if (portNameInput != null)
        {
            portNameInput.text = portName;
        }

        RefreshPortList();

        SetupSlider(servo1Slider, currentServo1Angle);
        SetupSlider(servo2Slider, currentServo2Angle);
        UpdateServo1Label(currentServo1Angle);
        UpdateServo2Label(currentServo2Angle);

        UpdateStatus(isConnected ? "Connected" : "Disconnected");
        RefreshButtons();
    }

    // 드롭다운을 현재 연결 가능한 포트로 다시 채운다. Refresh 버튼에 연결해서 쓸 수 있다.
    public void RefreshPortList()
    {
        if (portDropdown == null) return;

        var candidates = ListCandidatePorts();
        portDropdown.ClearOptions();

        if (candidates.Count == 0)
        {
            portDropdown.AddOptions(new List<string> { "(포트 없음)" });
            portDropdown.interactable = false;
            Debug.LogWarning("[Arduino] 연결 가능한 포트가 없습니다. USB 연결을 확인하세요.");
            return;
        }

        portDropdown.AddOptions(candidates);
        portDropdown.interactable = true;

        // 자동 감지에 성공했으면 그 포트를 기본 선택으로
        string detected = DetectArduinoPort();
        int index = detected != null ? candidates.IndexOf(detected) : 0;
        portDropdown.SetValueWithoutNotify(Mathf.Max(0, index));
        portDropdown.RefreshShownValue();

        Debug.Log($"[Arduino] 포트 {candidates.Count}개: {string.Join(", ", candidates)}");
    }

    private string GetSelectedPort()
    {
        if (portDropdown == null) return null;
        if (portDropdown.options.Count == 0) return null;

        string value = portDropdown.options[portDropdown.value].text;
        return value.StartsWith("(") ? null : value;
    }

    private void SetupSlider(Slider slider, float initialAngle)
    {
        if (slider == null) return;
        slider.minValue = servoMinAngle;
        slider.maxValue = servoMaxAngle;
        slider.wholeNumbers = true;
        slider.SetValueWithoutNotify(initialAngle);
    }

    // macOS/Linux에서 아두이노로 보이는 포트 후보를 찾음.
    // SerialPort.GetPortNames()는 macOS에서 /dev/tty.* 만 반환하는데,
    // tty 장치는 열 때 캐리어 감지를 기다리며 블로킹되므로 아두이노에는 /dev/cu.* 를 써야 한다.
    // 따라서 /dev를 직접 스캔한다.
    public List<string> ListCandidatePorts()
    {
        var candidates = new List<string>();

        if (Directory.Exists("/dev"))
        {
            string[] patterns = { "cu.usbmodem*", "cu.usbserial*", "cu.wchusbserial*", "cu.SLAB_USBtoUART*", "ttyACM*", "ttyUSB*" };
            foreach (string pattern in patterns)
            {
                try
                {
                    candidates.AddRange(Directory.GetFiles("/dev", pattern));
                }
                catch (System.Exception)
                {
                    // /dev의 일부 항목은 열거 중 예외가 날 수 있으므로 무시하고 계속
                }
            }
        }

        if (candidates.Count == 0)
        {
            // Windows: 포트 이름만으로는 아두이노인지 구분할 수 없으므로 전부 후보로 둔다
            foreach (string port in SerialPort.GetPortNames())
            {
                if (port.StartsWith("COM")) candidates.Add(port);
            }
        }

        return candidates;
    }

    // 자동 선택은 확신이 설 때만 한다.
    // macOS/Linux의 cu.usbmodem*은 사실상 아두이노가 확실하지만,
    // Windows의 COM3은 블루투스 가상 포트일 수도 있어 이름만으로는 알 수 없다.
    // 후보가 여럿이면 고르지 않고 사용자가 드롭다운에서 선택하게 둔다.
    private string DetectArduinoPort()
    {
        var candidates = ListCandidatePorts();
        if (candidates.Count == 0) return null;

        bool nameIsReliable = Directory.Exists("/dev");
        if (nameIsReliable || candidates.Count == 1) return candidates[0];

        Debug.LogWarning($"[Arduino] 포트 후보가 여러 개라 자동 선택하지 않습니다: {string.Join(", ", candidates)}");
        return null;
    }

    // --- Unity UI에서 호출할 함수들 ---
    public void ConnectArduino()
    {
        if (isConnected)
        {
            Debug.LogWarning("Already connected to Arduino.");
            UpdateStatus("Already Connected");
            return;
        }

        // 우선순위: 직접 입력 > 드롭다운 선택 > 자동 감지.
        // 누를 때마다 다시 감지한다 — Start()에서 한 번만 하면 실행 뒤에 꽂은 보드를 영영 못 찾는다.
        string chosen = null;

        if (portNameInput != null && !string.IsNullOrWhiteSpace(portNameInput.text))
            chosen = portNameInput.text.Trim();

        if (chosen == null) chosen = GetSelectedPort();

        if (chosen == null && autoDetectPort) chosen = DetectArduinoPort();

        if (chosen == null)
        {
            var found = ListCandidatePorts();
            string msg = found.Count > 0
                ? $"포트를 선택하세요: {string.Join(", ", found)}"
                : "아두이노로 보이는 포트가 없습니다. USB 연결을 확인하세요.";
            Debug.LogWarning($"[Arduino] {msg}");
            UpdateStatus(found.Count > 0 ? "Select a port" : "No Arduino port found", true);
            RefreshPortList();
            RefreshButtons();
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
            Debug.Log($"Connected to Arduino on {portName} at {baudRate} baud.");
            StartCoroutine(WaitForBoardReady());
        }
        catch (System.Exception e)
        {
            var found = ListCandidatePorts();
            string hint = found.Count > 0
                ? $"사용 가능해 보이는 포트: {string.Join(", ", found)}"
                : "아두이노로 보이는 포트가 없습니다. USB 케이블과 보드 연결을 확인하세요.";
            Debug.LogError($"[Arduino] '{portName}' 연결 실패: {e.Message}\n{hint}");
            UpdateStatus($"Connection Failed: {e.Message}", true);
            isConnected = false;
            serialPort = null;
        }

        RefreshButtons();
    }

    // 보드 리셋이 끝날 때까지 기다렸다가 명령을 허용
    private IEnumerator WaitForBoardReady()
    {
        boardReady = false;
        UpdateStatus($"Connected to {portName} — 보드 초기화 중...");
        RefreshButtons();

        yield return new WaitForSeconds(boardResetDelay);

        // 기다리는 동안 사용자가 연결을 끊었을 수 있음
        if (!isConnected || serialPort == null || !serialPort.IsOpen) yield break;

        // 부트로더가 남긴 잔여 바이트를 버림
        try { serialPort.DiscardInBuffer(); }
        catch (System.Exception) { }

        boardReady = true;
        UpdateStatus($"Connected to {portName}");
        RefreshButtons();
    }

    public void DisconnectArduino()
    {
        boardReady = false;

        if (serialPort != null && serialPort.IsOpen)
        {
            serialPort.Close();
            serialPort.Dispose();
            serialPort = null;
            isConnected = false;
            Debug.Log("Disconnected from Arduino.");
            UpdateStatus("Disconnected");
        }
        else
        {
            isConnected = false;
            serialPort = null;
            UpdateStatus("Not Connected");
        }

        RefreshButtons();
    }

    public void SendCommand(string command)
    {
        if (isConnected && serialPort != null && serialPort.IsOpen)
        {
            try
            {
                serialPort.WriteLine(command);
                Debug.Log($"Sent command: {command}");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Error sending command: {e.Message}");
                UpdateStatus($"Error Sending: {e.Message}", true);
                DisconnectArduino();
            }
        }
        else
        {
            Debug.LogWarning("Not connected to Arduino. Cannot send command.");
            UpdateStatus("Not Connected (Send Fail)", true);
        }
    }

    // LED 켜기/끄기
    public void TurnLedOn()
    {
        SendCommand("LED_ON");
    }

    public void TurnLedOff()
    {
        SendCommand("LED_OFF");
    }

    // ===== 첫 번째 서보모터 (핀 9번) =====
    public void TurnServo1On()
    {
        SendCommand("servo1on");
        ApplyServo1Angle(0f);
    }

    public void TurnServo1Off()
    {
        SendCommand("servo1off");
        ApplyServo1Angle(90f);
    }

    public void SetServo1Angle(float angle)
    {
        angle = Mathf.Clamp(angle, servoMinAngle, servoMaxAngle);
        ApplyServo1Angle(angle);
        SendCommand($"SERVO1_ANGLE:{angle:F0}");
    }

    // 한계에 닿아도 거부하지 않고 한계까지는 움직임 — 버튼이 먹통처럼 느껴지지 않게
    public void IncreaseServo1Angle()
    {
        if (currentServo1Angle >= servoMaxAngle) return;
        SetServo1Angle(currentServo1Angle + angleStep);
    }

    public void DecreaseServo1Angle()
    {
        if (currentServo1Angle <= servoMinAngle) return;
        SetServo1Angle(currentServo1Angle - angleStep);
    }

    // ===== 두 번째 서보모터 (핀 11번) =====
    public void TurnServo2On()
    {
        SendCommand("servo2on");
        ApplyServo2Angle(0f);
    }

    public void TurnServo2Off()
    {
        SendCommand("servo2off");
        ApplyServo2Angle(90f);
    }

    public void SetServo2Angle(float angle)
    {
        angle = Mathf.Clamp(angle, servoMinAngle, servoMaxAngle);
        ApplyServo2Angle(angle);
        SendCommand($"SERVO2_ANGLE:{angle:F0}");
    }

    public void IncreaseServo2Angle()
    {
        if (currentServo2Angle >= servoMaxAngle) return;
        SetServo2Angle(currentServo2Angle + angleStep);
    }

    public void DecreaseServo2Angle()
    {
        if (currentServo2Angle <= servoMinAngle) return;
        SetServo2Angle(currentServo2Angle - angleStep);
    }

    // 슬라이더에서 호출됨. 여기서는 값만 기억하고 실제 전송은 Update가 간격을 두고 처리한다.
    public void OnServo1SliderChanged(float value)
    {
        pendingServo1Angle = Mathf.Clamp(value, servoMinAngle, servoMaxAngle);
        servo1SendPending = true;
        UpdateServo1Label(pendingServo1Angle);
    }

    private void FlushServo1Slider()
    {
        if (!servo1SendPending) return;
        if (Time.unscaledTime - lastServo1SendTime < sliderSendInterval) return;

        servo1SendPending = false;
        lastServo1SendTime = Time.unscaledTime;

        // 1도 미만 변화는 서보가 구분하지 못하므로 굳이 보내지 않음
        if (Mathf.Abs(pendingServo1Angle - currentServo1Angle) < 1f) return;

        SetServo1Angle(pendingServo1Angle);
    }

    private void UpdateServo1Label(float angle)
    {
        if (servo1AngleLabel != null) servo1AngleLabel.text = $"Servo1: {angle:F0}°";
    }

    public void OnServo2SliderChanged(float value)
    {
        pendingServo2Angle = Mathf.Clamp(value, servoMinAngle, servoMaxAngle);
        servo2SendPending = true;
        UpdateServo2Label(pendingServo2Angle);
    }

    private void FlushServo2Slider()
    {
        if (!servo2SendPending) return;
        if (Time.unscaledTime - lastServo2SendTime < sliderSendInterval) return;

        servo2SendPending = false;
        lastServo2SendTime = Time.unscaledTime;

        if (Mathf.Abs(pendingServo2Angle - currentServo2Angle) < 1f) return;

        SetServo2Angle(pendingServo2Angle);
    }

    private void UpdateServo2Label(float angle)
    {
        if (servo2AngleLabel != null) servo2AngleLabel.text = $"Servo2: {angle:F0}°";
    }

    // 각도 상태와 3D 시각화, 버튼 활성화를 한곳에서 갱신
    private void ApplyServo1Angle(float angle)
    {
        currentServo1Angle = angle;
        // 90도를 중립으로 보고 그만큼 3D 서보를 돌린다. 버튼이든 슬라이더든 여기 한 곳만 거친다.
        if (servo1Visual != null) servo1Visual.SetRotation((angle - 90f) * servo1VisualSign);

        // 버튼으로 각도가 바뀐 경우에도 슬라이더가 따라오게 한다.
        // SetValueWithoutNotify가 아니면 여기서 onValueChanged가 다시 불려 무한 루프가 된다.
        if (servo1Slider != null) servo1Slider.SetValueWithoutNotify(angle);
        UpdateServo1Label(angle);

        RefreshButtons();
    }

    private void ApplyServo2Angle(float angle)
    {
        currentServo2Angle = angle;
        if (servo2Visual != null) servo2Visual.SetRotation((angle - 90f) * servo2VisualSign);

        if (servo2Slider != null) servo2Slider.SetValueWithoutNotify(angle);
        UpdateServo2Label(angle);

        RefreshButtons();
    }

    // ===== 두 서보모터 동시 제어 =====
    public void TurnAllServosOn()
    {
        SendCommand("allservoon");
        ApplyServo1Angle(0f);
        ApplyServo2Angle(0f);
    }

    public void TurnAllServosOff()
    {
        SendCommand("allservooff");
        ApplyServo1Angle(90f);
        ApplyServo2Angle(90f);
    }

    public void ResetAllServosToCenter()
    {
        SetServo1Angle(90f);
        SetServo2Angle(90f);
    }

    // ===== 프로그램 리셋 =====
    // 아두이노 서보를 재초기화(detach→attach→90도)하고, 앱 내부 상태도 초기값으로 되돌린다.
    // 슬라이더/버튼으로 어긋난 각도, 대기 중이던 전송, LED까지 한 번에 초기 상태로.
    public void ResetProgram()
    {
        // 아두이노 쪽 재초기화 (연결돼 있을 때만 실제 전송됨)
        SendCommand("RESET");

        // 대기 중이던 슬라이더 전송을 취소 — 리셋 직후 옛 값이 다시 나가지 않도록
        servo1SendPending = false;
        servo2SendPending = false;

        // 앱 상태를 초기값(90도, LED OFF)으로. 슬라이더·라벨·3D 시각화도 함께 갱신됨
        ApplyServo1Angle(90f);
        ApplyServo2Angle(90f);

        UpdateStatus(isConnected ? "Reset — 서보 초기화됨" : "Disconnected");
    }

    // ===== 기존 함수들 (호환성 유지) =====
    public void TurnServoOn()
    {
        SendCommand("servoon");
        ApplyServo1Angle(0f);
    }

    public void TurnServoOff()
    {
        SendCommand("servooff");
        ApplyServo1Angle(90f);
    }

    public void SetServoAngle(float angle) => SetServo1Angle(angle);
    public void IncreaseServoAngle() => IncreaseServo1Angle();
    public void DecreaseServoAngle() => DecreaseServo1Angle();
    public void ResetServoToCenter() => SetServo1Angle(90f);

    private void Update()
    {
        FlushServo1Slider();
        FlushServo2Slider();

        if (isConnected && serialPort != null && serialPort.IsOpen)
        {
            try
            {
                while (serialPort.BytesToRead > 0)
                {
                    string message = serialPort.ReadLine();
                    Debug.Log($"Received from Arduino: {message}");
                }
            }
            catch (System.TimeoutException)
            {
                // ReadTimeout으로 인한 정상적인 예외
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Error reading from Arduino: {e.Message}");
                UpdateStatus($"Read Error: {e.Message}", true);
                DisconnectArduino();
            }
        }
    }

    private void OnApplicationQuit()
    {
        DisconnectArduino();
    }

    // 연결 상태와 각도 한계를 버튼에 반영
    private void RefreshButtons()
    {
        if (connectButton != null) connectButton.interactable = !isConnected;

        // Disconnect는 초기화 중에도 눌려야 하므로 boardReady를 보지 않음
        bool commandsAllowed = isConnected && boardReady;

        if (requiresConnection != null)
        {
            foreach (Button b in requiresConnection)
            {
                if (b == null) continue;
                b.interactable = (b == disconnectButton) ? isConnected : commandsAllowed;
            }
        }

        SetLimitButton(servo1IncreaseButton, currentServo1Angle < servoMaxAngle);
        SetLimitButton(servo1DecreaseButton, currentServo1Angle > servoMinAngle);
        SetLimitButton(servo2IncreaseButton, currentServo2Angle < servoMaxAngle);
        SetLimitButton(servo2DecreaseButton, currentServo2Angle > servoMinAngle);

        if (servo1Slider != null) servo1Slider.interactable = commandsAllowed;
        if (servo2Slider != null) servo2Slider.interactable = commandsAllowed;
    }

    private void SetLimitButton(Button button, bool withinLimit)
    {
        if (button == null) return;
        button.interactable = isConnected && boardReady && withinLimit;
    }

    private void UpdateStatus(string message, bool isError = false)
    {
        if (statusText == null) return;

        statusText.text = $"Status: {message}";
        statusText.color = isError ? new Color(0.9f, 0.3f, 0.3f)
                                   : (isConnected ? new Color(0.3f, 0.8f, 0.4f) : Color.gray);
    }

    // 현재 상태 조회
    public bool IsConnected() => isConnected;
    public float GetCurrentServoAngle() => currentServo1Angle;
    public float GetCurrentServo1Angle() => currentServo1Angle;
    public float GetCurrentServo2Angle() => currentServo2Angle;
}
