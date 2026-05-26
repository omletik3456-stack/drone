using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;

[RequireComponent(typeof(Rigidbody))]
public class DroneAgent : Agent
{
    Rigidbody rb;

    [Header("Motor Power")]
    public float maxThrust = 12f;

    [Header("Control Input (Read Only)")]
    float throttle;
    float pitchInput;
    float rollInput;
    float yawInput;

    [Header("Target Rates (deg/sec)")]
    public float maxRate = 600f; // Высокая скорость для быстрых разворотов

    [Header("PID Stabilizer (Pitch & Roll)")]
    public float P = 3f;
    public float I = 0.5f;
    public float D = 4f;

    Vector3 integral;
    Vector3 lastError;
    float hoverThrottle;

    [Header("ML-Agents Settings")]
    public Transform target;
    public Transform spawnPoint;
    public TargetCarMover targetCar;
    public Transform cameraTransform;

    [Header("Жесткие ограничения (Анти-Чит)")]
    public float minHeight = 1.0f; // Ниже - провал
    public float maxHeight = 6.0f; // Сильно опустили потолок

    [Header("Идеальная дистанция")]
    public float idealDistanceMin = 4.0f;
    public float idealDistanceMax = 10.0f;

    public override void Initialize()
    {
        rb = GetComponent<Rigidbody>();

        // Оптимальные параметры физики устанавливаются через код
        rb.useGravity = true;
        rb.mass = 0.5f;
        rb.linearDamping = 0.05f;
        rb.angularDamping = 0.1f;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        hoverThrottle = (rb.mass * Physics.gravity.magnitude) / maxThrust;

        if (cameraTransform == null)
        {
            cameraTransform = transform;
        }
    }

    public override void OnEpisodeBegin()
    {
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        transform.position = spawnPoint.position;
        transform.rotation = spawnPoint.rotation;

        integral = Vector3.zero;
        lastError = Vector3.zero;

        if (targetCar != null)
        {
            targetCar.ResetCar();
        }
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        Vector3 relativePos = target.position - transform.position;
        sensor.AddObservation(relativePos.normalized); // 3 
        sensor.AddObservation(relativePos.magnitude);  // 1

        sensor.AddObservation(rb.linearVelocity);      // 3

        sensor.AddObservation(cameraTransform.forward);// 3
        sensor.AddObservation(cameraTransform.up);     // 3

        float dotProduct = Vector3.Dot(cameraTransform.forward, relativePos.normalized);
        sensor.AddObservation(dotProduct);             // 1

        // ВАЖНО: Сумма = 14 наблюдений. (В инспекторе Space Size = 14)
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        float rawThrottle = actions.ContinuousActions[0];
        throttle = Mathf.Clamp(rawThrottle + 1f, 0f, 2f);

        pitchInput = actions.ContinuousActions[1];
        rollInput = actions.ContinuousActions[2];
        yawInput = actions.ContinuousActions[3];

        ApplyMotorForce();
        ApplyPIDStabilization();

        // --- УЖЕСТОЧЕННАЯ СИСТЕМА НАГРАД ---
        float distanceToTarget = Vector3.Distance(transform.position, target.position);
        Vector3 directionToTarget = (target.position - transform.position).normalized;
        float lookAtTargetMatch = Vector3.Dot(cameraTransform.forward, directionToTarget);

        // 1. Штраф за неправильную дистанцию
        if (distanceToTarget >= idealDistanceMin && distanceToTarget <= idealDistanceMax)
        {
            AddReward(0.02f);
        }
        else
        {
            AddReward(-0.01f); // Заставляет дрона двигаться за машиной, а не просто висеть
        }

        // 2. Жесткий контроль фокуса (DotProduct > 0.85 это узкий угол обзора)
        if (lookAtTargetMatch > 0.85f)
        {
            AddReward(0.04f * lookAtTargetMatch); // Большая награда за точность
        }
        else
        {
            AddReward(-0.03f); // Суровый штраф за то, что машина не по центру
        }

        // 3. Базовый штраф времени
        AddReward(-0.001f);

        // --- ПРОВАЛ И ПЕРЕЗАПУСК ---
        if (transform.position.y < minHeight ||
            transform.position.y > maxHeight ||
            distanceToTarget > (idealDistanceMax + 10f))
        {
            SetReward(-2f);
            EndEpisode();
        }
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var continuousActions = actionsOut.ContinuousActions;

        // Сброс всех действий
        for (int i = 0; i < continuousActions.Length; i++) continuousActions[i] = 0f;

        // Используем только InputSystem.Keyboard (это часть New Input System)
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard == null) return;

        // Газ: Пробел (1) или LeftCtrl (-1)
        if (keyboard.spaceKey.isPressed) continuousActions[0] = 1f;
        else if (keyboard.leftCtrlKey.isPressed) continuousActions[0] = -1f;

        // Наклон: W (1) или S (-1)
        if (keyboard.wKey.isPressed) continuousActions[1] = 1f;
        else if (keyboard.sKey.isPressed) continuousActions[1] = -1f;

        // Крен: A (-1) или D (1)
        if (keyboard.aKey.isPressed) continuousActions[2] = -1f;
        else if (keyboard.dKey.isPressed) continuousActions[2] = 1f;

        // ПОВОРОТ (Yaw): Q (-1) или E (1)
        if (keyboard.qKey.isPressed) continuousActions[3] = -1f;
        else if (keyboard.eKey.isPressed) continuousActions[3] = 1f;
    }

    void ApplyMotorForce()
    {
        float thrust = throttle * hoverThrottle * maxThrust;
        rb.AddForce(transform.up * thrust);
    }

    void ApplyPIDStabilization()
    {
        // PID-регулятор работает только для наклонов (Pitch и Roll)
        Vector3 targetRate = new Vector3(pitchInput, 0f, -rollInput) * maxRate;
        Vector3 currentRate = transform.InverseTransformVector(rb.angularVelocity) * Mathf.Rad2Deg;

        Vector3 error = targetRate - currentRate;

        if (error.magnitude < 10f)
        {
            integral.x += error.x * Time.fixedDeltaTime;
            integral.z += error.z * Time.fixedDeltaTime;
        }
        else
        {
            integral = Vector3.zero;
        }

        Vector3 derivative = (error - lastError) / Time.fixedDeltaTime;
        lastError = error;

        Vector3 torque = (error * P) + (integral * I) + (derivative * D);

        // Вращение (Yaw) управляется напрямую, чтобы избежать самоблокировки PID
        torque.y = yawInput * maxRate * 0.1f;

        rb.AddRelativeTorque(torque);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Obstacle") || collision.gameObject == target.gameObject)
        {
            SetReward(-2f);
            EndEpisode();
        }
    }
}