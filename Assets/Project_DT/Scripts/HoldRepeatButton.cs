using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 버튼을 누르고 있는 동안 OnRepeat을 주기적으로 발동시킵니다.
/// Button과 같은 오브젝트에 붙여서 각도 조절처럼 연속 입력이 자연스러운 조작에 사용합니다.
/// </summary>
[RequireComponent(typeof(Button))]
public class HoldRepeatButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [Tooltip("누른 뒤 반복이 시작되기까지의 대기 시간(초)")]
    public float delay = 0.4f;
    [Tooltip("반복 발동 간격(초)")]
    public float interval = 0.12f;
    [Tooltip("누르고 있는 동안 간격이 점점 짧아지는 최소값(초). interval보다 크면 가속 없음")]
    public float minInterval = 0.04f;
    [Tooltip("초당 간격이 줄어드는 비율")]
    public float acceleration = 0.5f;

    [Tooltip("켜면 Button의 onClick을 그대로 반복 발동. 끄면 아래 OnRepeat만 발동")]
    public bool repeatButtonOnClick = true;

    [Tooltip("repeatButtonOnClick이 꺼져 있을 때 발동할 이벤트")]
    public UnityEvent OnRepeat;

    private Button button;
    private bool isHeld;
    private float holdTime;
    private float nextFireTime;

    void Awake()
    {
        button = GetComponent<Button>();
    }

    void Update()
    {
        if (!isHeld) return;

        // 버튼이 도중에 비활성화되면 반복을 멈춤 (예: 연결 해제, 각도 한계 도달)
        if (!button.IsInteractable())
        {
            isHeld = false;
            return;
        }

        holdTime += Time.unscaledDeltaTime;
        if (holdTime < delay) return;

        if (holdTime >= nextFireTime)
        {
            Fire();

            float elapsed = holdTime - delay;
            float currentInterval = Mathf.Max(minInterval, interval - elapsed * acceleration * interval);
            nextFireTime = holdTime + currentInterval;
        }
    }

    // 반복 시 버튼의 onClick을 그대로 재사용하면 클릭과 홀드의 동작이 어긋날 일이 없음
    private void Fire()
    {
        if (repeatButtonOnClick)
            button.onClick.Invoke();
        else
            OnRepeat.Invoke();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!button.IsInteractable()) return;

        // 첫 발동은 Button의 onClick이 담당하므로 여기서는 대기 시간만 재기 시작
        isHeld = true;
        holdTime = 0f;
        nextFireTime = delay;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        isHeld = false;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHeld = false;
    }

    void OnDisable()
    {
        isHeld = false;
    }
}
