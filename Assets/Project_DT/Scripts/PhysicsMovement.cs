using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class PhysicsMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 5f;
    public float jumpForce = 10f;

    [Tooltip("정지 상태에서 최고 속도까지 도달하는 데 걸리는 시간(초)")]
    public float accelerationTime = 0.12f;
    [Tooltip("최고 속도에서 완전히 멈추는 데 걸리는 시간(초)")]
    public float decelerationTime = 0.1f;
    [Tooltip("공중에서의 가감속 배율. 1보다 작으면 공중 제어가 둔해짐")]
    [Range(0f, 1f)] public float airControl = 0.4f;
    [Tooltip("이동 방향으로 몸체가 도는 데 걸리는 시간(초). 0이면 회전하지 않음")]
    public float turnTime = 0.08f;

    [Header("Camera")]
    [Tooltip("입력 방향의 기준이 될 카메라. 비워두면 Camera.main을 사용")]
    public Transform cameraTransform;

    [Header("Jump Feel")]
    [Tooltip("발판에서 벗어난 뒤에도 점프를 허용하는 시간(초)")]
    public float coyoteTime = 0.12f;
    [Tooltip("착지 직전에 누른 점프를 기억하는 시간(초)")]
    public float jumpBufferTime = 0.12f;
    [Tooltip("점프 키를 일찍 떼면 상승을 끊는 배율. 1이면 가변 점프 없음")]
    [Range(0.1f, 1f)] public float jumpCutMultiplier = 0.5f;
    [Tooltip("하강할 때 중력을 키워 점프를 덜 붕 뜨게 함")]
    public float fallGravityMultiplier = 1.8f;

    [Header("Ground Check")]
    public Transform groundCheck;
    public float groundDistance = 0.4f;
    public LayerMask groundMask = 1; // Default layer

    [Header("Physics Settings")]
    public float customGravity = -9.81f;
    public bool useCustomGravity = false;

    private Rigidbody rb;

    private bool isGrounded;
    private float coyoteCounter;
    private float jumpBufferCounter;
    private bool jumpHeld;

    private Vector2 moveInput;
    private float turnVelocity;

    void Start()
    {
        rb = GetComponent<Rigidbody>();

        // 물리 캐릭터가 넘어지지 않도록 회전은 코드로만 제어
        rb.freezeRotation = true;

        if (useCustomGravity)
        {
            rb.useGravity = false;
        }

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (groundCheck == null)
        {
            GameObject groundCheckObj = new GameObject("GroundCheck");
            groundCheckObj.transform.SetParent(transform);
            groundCheckObj.transform.localPosition = new Vector3(0, -1f, 0);
            groundCheck = groundCheckObj.transform;
        }
    }

    void Update()
    {
        ReadInput();

        // 코요테 타임: 땅에 있으면 채우고, 떨어지면 서서히 소진
        if (isGrounded)
            coyoteCounter = coyoteTime;
        else
            coyoteCounter -= Time.deltaTime;

        jumpBufferCounter -= Time.deltaTime;
    }

    void FixedUpdate()
    {
        CheckGrounded();
        ApplyMovement();
        ApplyJump();
        ApplyGravity();
    }

    void ReadInput()
    {
        moveInput = Vector2.zero;
        bool jumpPressed = false;
        jumpHeld = false;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) moveInput.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) moveInput.x += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) moveInput.y -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) moveInput.y += 1f;

            if (keyboard.spaceKey.wasPressedThisFrame) jumpPressed = true;
            if (keyboard.spaceKey.isPressed) jumpHeld = true;
        }

        Gamepad gamepad = Gamepad.current;
        if (gamepad != null)
        {
            Vector2 stick = gamepad.leftStick.ReadValue();
            if (stick.sqrMagnitude > moveInput.sqrMagnitude) moveInput = stick;

            if (gamepad.buttonSouth.wasPressedThisFrame) jumpPressed = true;
            if (gamepad.buttonSouth.isPressed) jumpHeld = true;
        }

        // 대각선이 더 빨라지지 않도록, 아날로그 입력의 세기는 보존
        if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();

        if (jumpPressed) jumpBufferCounter = jumpBufferTime;
    }

    void CheckGrounded()
    {
        isGrounded = Physics.CheckSphere(groundCheck.position, groundDistance, groundMask);
    }

    void ApplyMovement()
    {
        // 입력을 카메라 기준 방향으로 변환 (카메라가 없으면 월드 축 그대로)
        Vector3 desiredDirection;
        if (cameraTransform != null)
        {
            Vector3 forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized;
            desiredDirection = forward * moveInput.y + right * moveInput.x;
        }
        else
        {
            desiredDirection = new Vector3(moveInput.x, 0f, moveInput.y);
        }

        Vector3 targetVelocity = desiredDirection * moveSpeed;
        Vector3 currentVelocity = rb.linearVelocity;
        Vector3 currentPlanar = new Vector3(currentVelocity.x, 0f, currentVelocity.z);

        // 입력이 있으면 가속, 없으면 감속 — 순간 이동이 아니라 속도를 따라가게 함
        bool accelerating = desiredDirection.sqrMagnitude > 0.001f;
        float time = accelerating ? accelerationTime : decelerationTime;
        float rate = time > 0f ? moveSpeed / time : float.MaxValue;

        if (!isGrounded) rate *= airControl;

        Vector3 newPlanar = Vector3.MoveTowards(currentPlanar, targetVelocity, rate * Time.fixedDeltaTime);
        rb.linearVelocity = new Vector3(newPlanar.x, currentVelocity.y, newPlanar.z);

        // 이동 방향을 바라보게 부드럽게 회전
        if (accelerating && turnTime > 0f)
        {
            float targetAngle = Mathf.Atan2(desiredDirection.x, desiredDirection.z) * Mathf.Rad2Deg;
            float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetAngle, ref turnVelocity, turnTime);
            rb.MoveRotation(Quaternion.Euler(0f, angle, 0f));
        }
    }

    void ApplyJump()
    {
        if (jumpBufferCounter > 0f && coyoteCounter > 0f)
        {
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, jumpForce, rb.linearVelocity.z);
            jumpBufferCounter = 0f;
            coyoteCounter = 0f;   // 한 번의 점프 기회를 소진
        }

        // 가변 점프: 상승 중에 키를 떼면 상승을 끊음
        if (!jumpHeld && rb.linearVelocity.y > 0f)
        {
            rb.linearVelocity = new Vector3(
                rb.linearVelocity.x,
                rb.linearVelocity.y * jumpCutMultiplier,
                rb.linearVelocity.z);
        }
    }

    void ApplyGravity()
    {
        if (useCustomGravity)
        {
            rb.AddForce(Vector3.up * customGravity, ForceMode.Acceleration);
        }

        // 하강 구간에만 중력을 추가로 얹어 체공을 짧게
        if (rb.linearVelocity.y < 0f && fallGravityMultiplier > 1f)
        {
            float baseGravity = useCustomGravity ? customGravity : Physics.gravity.y;
            rb.AddForce(Vector3.up * baseGravity * (fallGravityMultiplier - 1f), ForceMode.Acceleration);
        }
    }

    void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = isGrounded ? Color.green : Color.red;
            Gizmos.DrawWireSphere(groundCheck.position, groundDistance);
        }
    }

    // 외부에서 호출할 수 있는 함수들
    public void AddForce(Vector3 force)
    {
        rb.AddForce(force);
    }

    public void SetVelocity(Vector3 velocity)
    {
        rb.linearVelocity = velocity;
    }

    public bool IsGrounded()
    {
        return isGrounded;
    }

    public void Jump()
    {
        if (coyoteCounter > 0f)
        {
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, jumpForce, rb.linearVelocity.z);
            coyoteCounter = 0f;
        }
    }
}
