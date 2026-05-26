using UnityEngine;

public class TargetCarMover : MonoBehaviour
{
    [Header("Настройки маршрутов")]
    [Tooltip("Перетащи сюда пустые объекты-родители, внутри которых лежат точки маршрута")]
    public Transform[] routes;

    [Header("Настройки движения")]
    public float speed = 15f;
    public float rotationSpeed = 5f;

    private Transform[] currentWaypoints;
    private int currentWaypointIndex = 0;

    void Start()
    {
        // При старте игры выбираем случайный маршрут
        SelectRandomRoute();
    }

    void Update()
    {
        // Если маршрутов нет, ничего не делаем
        if (currentWaypoints == null || currentWaypoints.Length == 0) return;

        Transform targetWaypoint = currentWaypoints[currentWaypointIndex];

        // 1. Движение без физики (строго по координатам)
        transform.position = Vector3.MoveTowards(transform.position, targetWaypoint.position, speed * Time.deltaTime);

        // 2. Плавный поворот капотом в сторону следующей точки
        Vector3 direction = (targetWaypoint.position - transform.position).normalized;
        // Игнорируем разницу по высоте, чтобы машина не "клевала" носом вверх-вниз
        direction.y = 0;

        if (direction != Vector3.zero)
        {
            Quaternion lookRotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, rotationSpeed * Time.deltaTime);
        }

        // 3. Проверяем, доехали ли мы до текущей точки (с небольшой погрешностью)
        if (Vector3.Distance(transform.position, targetWaypoint.position) < 0.5f)
        {
            currentWaypointIndex++;

            // Если мы проехали все точки этого маршрута — генерируем новый
            if (currentWaypointIndex >= currentWaypoints.Length)
            {
                SelectRandomRoute();
            }
        }
    }

    // Эту функцию будет вызывать твой ML-Agent при старте новой попытки (эпизода)
    public void ResetCar()
    {
        SelectRandomRoute();
    }

    private void SelectRandomRoute()
    {
        if (routes.Length == 0) return;

        // Выбираем случайный маршрут из списка
        Transform selectedRouteParent = routes[Random.Range(0, routes.Length)];

        // Автоматически собираем все дочерние точки этого маршрута в массив
        currentWaypoints = new Transform[selectedRouteParent.childCount];
        for (int i = 0; i < selectedRouteParent.childCount; i++)
        {
            currentWaypoints[i] = selectedRouteParent.GetChild(i);
        }

        currentWaypointIndex = 0;

        // Телепортируем машину на первую точку нового маршрута
        if (currentWaypoints.Length > 0)
        {
            transform.position = currentWaypoints[0].position;

            // Сразу поворачиваем машину ко второй точке, чтобы она не стартовала боком
            if (currentWaypoints.Length > 1)
            {
                Vector3 startDir = (currentWaypoints[1].position - currentWaypoints[0].position).normalized;
                startDir.y = 0;
                if (startDir != Vector3.zero)
                {
                    transform.rotation = Quaternion.LookRotation(startDir);
                }
            }
        }
    }
}