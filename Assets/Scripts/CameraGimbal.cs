using UnityEngine;

public class CameraGimbal : MonoBehaviour
{
    [Header("К кому привязана камера")]
    public Transform droneBody;

    [Header("Настройки плавности (Gimbal)")]
    // Чем выше скорость, тем жестче камера следует за дроном (оптимально 10-20)
    public float followSpeed = 15.0f;
    public float rotationSmoothing = 10.0f;

    public Vector3 offset = new Vector3(0f, -0.2f, -0.5f);
    private float tiltAngle = 22.0f; // Наклон вниз

    private Rigidbody cameraRb;

    void Start()
    {
        // Добавляем Rigidbody на саму камеру, чтобы управлять ей через физику
        cameraRb = GetComponent<Rigidbody>();
        if (cameraRb == null)
        {
            cameraRb = gameObject.AddComponent<Rigidbody>();
        }

        // Отключаем гравитацию и влияние коллизий на камеру
        cameraRb.useGravity = false;
        cameraRb.isKinematic = true;
    }

    void FixedUpdate() // Работает строго в такт с физикой дрона!
    {
        if (droneBody == null) return;

        // Расчет идеальной позиции за дроном
        Vector3 targetPosition = droneBody.position + (droneBody.rotation * offset);

        // Плавно перемещаем камеру в физическом пространстве
        transform.position = Vector3.Lerp(transform.position, targetPosition, followSpeed * Time.fixedDeltaTime);

        // Плавно сглаживаем вращение
        Quaternion targetRotation = droneBody.rotation * Quaternion.Euler(tiltAngle, 0, 0);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSmoothing * Time.fixedDeltaTime);
    }
}