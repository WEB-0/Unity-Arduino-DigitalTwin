using UnityEngine;

public enum RotationAxis
{
    X,
    Y,
    Z
}

public class ServoMotorController : MonoBehaviour
{
    [Header("Servo Settings")]
    public Transform servoObject;
    public RotationAxis rotationAxis = RotationAxis.Y;
    [Tooltip("버튼을 한 번 누를 때마다 더해지는 각도")]
    public float rotationAngle = 15f;
    [Tooltip("클수록 목표 각도에 빨리 도달. 대략 1/rotationSpeed 초 안에 따라잡음")]
    public float rotationSpeed = 2f;

    [Header("Limits")]
    [Tooltip("켜면 누적 회전을 최소/최대 각도 사이로 제한")]
    public bool useLimits = false;
    public float minAngle = 0f;
    public float maxAngle = 180f;

    [Header("Debug")]
    public bool showDebugGizmos = true;

    private Quaternion initialRotation;

    // 목표 각도는 입력 즉시 갱신되고, 현재 각도가 매 프레임 그것을 따라감
    private float targetRotation = 0f;
    private float currentRotation = 0f;
    private float rotationVelocity = 0f;

    void Start()
    {
        if (servoObject == null)
        {
            Debug.LogError("ServoObject가 설정되지 않았습니다!");
            enabled = false;
            return;
        }

        initialRotation = servoObject.localRotation;
    }

    void Update()
    {
        if (servoObject == null) return;

        float smoothTime = rotationSpeed > 0f ? 1f / rotationSpeed : 0f;

        if (smoothTime <= 0f)
        {
            currentRotation = targetRotation;
        }
        else
        {
            currentRotation = Mathf.SmoothDamp(
                currentRotation, targetRotation, ref rotationVelocity, smoothTime);

            // 충분히 가까워지면 목표에 스냅해 미세한 떨림을 없앰
            if (Mathf.Abs(targetRotation - currentRotation) < 0.01f)
            {
                currentRotation = targetRotation;
                rotationVelocity = 0f;
            }
        }

        ApplyRotation(currentRotation);
    }

    public void RotateClockwise()
    {
        AddRotation(rotationAngle);
    }

    public void RotateCounterClockwise()
    {
        AddRotation(-rotationAngle);
    }

    // 회전 중에도 입력을 받아 목표 각도에 누적 — 연타가 씹히지 않음
    public void AddRotation(float angleChange)
    {
        targetRotation = ClampAngle(targetRotation + angleChange);
    }

    public void ResetRotation()
    {
        targetRotation = 0f;
    }

    // 목표 각도를 설정 (부드럽게 이동)
    public void SetRotation(float angle)
    {
        targetRotation = ClampAngle(angle);
    }

    // 목표 각도로 즉시 이동 (보간 없음)
    public void SnapToRotation(float angle)
    {
        targetRotation = ClampAngle(angle);
        currentRotation = targetRotation;
        rotationVelocity = 0f;
        ApplyRotation(currentRotation);
    }

    public float GetCurrentRotation()
    {
        return currentRotation;
    }

    public float GetTargetRotation()
    {
        return targetRotation;
    }

    public bool IsAtMin()
    {
        return useLimits && Mathf.Approximately(targetRotation, minAngle);
    }

    public bool IsAtMax()
    {
        return useLimits && Mathf.Approximately(targetRotation, maxAngle);
    }

    private float ClampAngle(float angle)
    {
        return useLimits ? Mathf.Clamp(angle, minAngle, maxAngle) : angle;
    }

    private void ApplyRotation(float angle)
    {
        // localRotation만 건드리므로 위치·스케일은 애초에 영향을 받지 않음
        servoObject.localRotation = initialRotation * Quaternion.AngleAxis(angle, GetRotationVector());
    }

    private Vector3 GetRotationVector()
    {
        switch (rotationAxis)
        {
            case RotationAxis.X:
                return Vector3.right;
            case RotationAxis.Y:
                return Vector3.up;
            case RotationAxis.Z:
                return Vector3.forward;
            default:
                return Vector3.up;
        }
    }

    void OnDrawGizmos()
    {
        if (!showDebugGizmos || servoObject == null) return;

        Vector3 worldAxisDirection = servoObject.TransformDirection(GetRotationVector());

        Gizmos.color = Color.red;
        Gizmos.DrawLine(servoObject.position, servoObject.position + worldAxisDirection * 2f);

        Vector3 perpendicular = Vector3.Cross(worldAxisDirection, Vector3.up);
        if (perpendicular.magnitude < 0.1f)
            perpendicular = Vector3.Cross(worldAxisDirection, Vector3.right);
        perpendicular = perpendicular.normalized * 1.5f;

        // 현재 각도는 초록, 아직 도달하지 않은 목표 각도는 노랑
        Gizmos.color = Color.green;
        Vector3 currentDirection = Quaternion.AngleAxis(currentRotation, worldAxisDirection) * perpendicular;
        Gizmos.DrawLine(servoObject.position, servoObject.position + currentDirection);

        if (Application.isPlaying && !Mathf.Approximately(currentRotation, targetRotation))
        {
            Gizmos.color = Color.yellow;
            Vector3 targetDirection = Quaternion.AngleAxis(targetRotation, worldAxisDirection) * perpendicular;
            Gizmos.DrawLine(servoObject.position, servoObject.position + targetDirection);
        }
    }
}
