using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements.Experimental;

[RequireComponent(typeof(Rigidbody))]
public class FPV_Drone_Level2 : MonoBehaviour
{
    Rigidbody rb;

    [Header("Motor Power")]
    public float maxThrust = 12f;

    [Header("Control Input")]
    float throttle;
    float pitchInput;
    float rollInput;
    float yawInput;

    [Header("Target Rates (deg/sec)")]
    public float maxRate = 180f;

    [Header("PID")]
    public float P = 6f;
    public float I = 0.5f;
    public float D = 2f;

    Vector3 integral;
    Vector3 lastError;

    float hoverThrottle;

    void Start()
    {
        rb = GetComponent<Rigidbody>();

        rb.useGravity = true;
        rb.linearDamping = 0.05f;
        rb.angularDamping = 0.3f;

        hoverThrottle = (rb.mass * Physics.gravity.magnitude) / maxThrust;
    }

    void Update()
    {
        // THROTTLE
        if (Keyboard.current.spaceKey.isPressed)
            throttle += Time.deltaTime * 0.5f;

        if (Keyboard.current.leftCtrlKey.isPressed)
            throttle -= Time.deltaTime * 0.5f;

        throttle = Mathf.Clamp(throttle, 0f, 2f);

        // 🎯 TARGET ANGLES (а не raw input)
        float pitchTarget = 0f;
        float rollTarget = 0f;
        float yawTarget = 0f;

        // W = вперёд (наклон вперёд)
        if (Keyboard.current.wKey.isPressed) pitchTarget = 1f;

        // S = назад
        if (Keyboard.current.sKey.isPressed) pitchTarget = -1f;

        // A/D roll
        if (Keyboard.current.aKey.isPressed) rollTarget = -1f;
        if (Keyboard.current.dKey.isPressed) rollTarget = 1f;

        // Q/E yaw
        if (Keyboard.current.qKey.isPressed) yawTarget = -1f;
        if (Keyboard.current.eKey.isPressed) yawTarget = 1f;

        // 💡 сглаживание (очень важно для FPV)
        pitchInput = Mathf.Lerp(pitchInput, pitchTarget, Time.deltaTime * 5f);
        rollInput = Mathf.Lerp(rollInput, rollTarget, Time.deltaTime * 5f);
        yawInput = Mathf.Lerp(yawInput, yawTarget, Time.deltaTime * 5f);
    }

    void FixedUpdate()
    {
        ApplyMotorForce();
        ApplyPIDStabilization();
    }

    void ApplyMotorForce()
    {
        float thrust = throttle * hoverThrottle * maxThrust;
        rb.AddForce(transform.up * thrust);
    }

    void ApplyPIDStabilization()
    {
        Vector3 targetRate = new Vector3(pitchInput, yawInput, -rollInput) * maxRate;

        // ИСПРАВЛЕНО: Используем InverseTransformVector — он работает с физическими величинами намного точнее,
        // игнорируя масштаб (scale) объекта, который мог искажать данные.
        Vector3 currentRate = transform.InverseTransformVector(rb.angularVelocity) * Mathf.Rad2Deg;

        Vector3 error = targetRate - currentRate;

        // Защита от "разгона" интегральной ошибки (Integral Windup)
        // Если дрон долго не может повернуться, интеграл не должен расти бесконечно, иначе будет тряска!
        if (error.magnitude < 10f)
        {
            integral += error * Time.fixedDeltaTime;
        }
        else
        {
            integral = Vector3.zero; // Сбрасываем, если ошибка слишком огромная
        }

        Vector3 derivative = (error - lastError) / Time.fixedDeltaTime;
        lastError = error;

        Vector3 torque = (error * P) + (integral * I) + (derivative * D);

        rb.AddRelativeTorque(torque);
    }
}