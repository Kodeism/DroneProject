using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using Random = UnityEngine.Random;
/// <summary>
/// I needed a way to spawn obsticales for the drone to dodge during traning so it learns to fly under and over them to reach the target.
/// This obstacle spawner class helps spawn obsticals around the target and agent.
/// </summary>
public class ObstacleSpawner : MonoBehaviour
{
    [Header("Prefabs")]
    public Transform pillarPrefab;
    public Transform wallPrefab;
    public Transform holedWallPrefab;

    [Header("Placement")]
    [Tooltip("Layers that count as 'occupied' when placing")]
    [SerializeField] public LayerMask layerMask;
    [Min(1)] public int maxAttempts = 20;
    public bool showChecks;



    const float Eps = 0.01f;
    readonly List<Transform> pillars = new();
    readonly List<Transform> walls = new();
    readonly List<Transform> holedWalls = new();
    readonly List<Transform> obstacles = new();

    private EnviormentController enviormentController;








    /// <summary>
    /// Called each episode to randomize the spawns of the obstacles
    /// </summary>
    public void Randomize(TraningArea area, EnviormentController env)
    {
        enviormentController = env;
        Resize(pillars, pillarPrefab, (int)env.numberOfPillars.currentValue);
        Resize(walls, wallPrefab, (int)env.numberOfWalls.currentValue);
        Resize(obstacles, pillarPrefab, (int)env.numberOfObstacles.currentValue);
        Resize(holedWalls, holedWallPrefab, (int)env.numberOfHoledWalls.currentValue);

        PlaceAll(obstacles, area, () => SampleObstacle(area, env));
        PlaceAll(pillars, area, () => SamplePillar(area));
        PlaceAll(walls, area, () => SampleWall(area));
        PlaceHoledWalls(holedWalls, area, () => SampleWall(area));

        Physics.SyncTransforms();
    }
    void PlaceHoledWalls(List<Transform> pool, TraningArea area, Func<(Vector3 pos, Vector3 size, Quaternion rot)> sample)
    {
        foreach (var t in pool)
        {
            WallWithHole wallScript = t.GetComponent<WallWithHole>();
            for (int i = 0; i < maxAttempts; i++)
            {
                var (pos, size, rot) = sample();
                if (TryPlace(t, pos, size, rot, area, wallScript))
                    break;
            }
        }
    }
    void Resize(List<Transform> pool, Transform prefab, int count)
    {
        while (pool.Count < count)
            pool.Add(Instantiate(prefab, transform));
        while (pool.Count > count)
        {
            Destroy(pool[pool.Count - 1].gameObject);
            pool.RemoveAt(pool.Count - 1);
        }
        foreach (var t in pool)
            t.gameObject.SetActive(false);
    }
    void PlaceAll(List<Transform> pool, TraningArea area, Func<(Vector3 pos, Vector3 size, Quaternion rot)> sample)
    {
        foreach (var t in pool)
        {
            for (int i = 0; i < maxAttempts; i++)
            {
                var (pos, size, rot) = sample();
                if (TryPlace(t, pos, size, rot, area))
                    break;
            }
        }
    }
    bool TryPlace(Transform t, Vector3 pos, Vector3 size, Quaternion rot, TraningArea area, WallWithHole script = default)
    {
        Vector3 ext = RotatedExtents(size * 0.5f, rot);
        if (!InsideArea(pos, ext, area.AreaSize)) return false;
        float clearRange = enviormentController.clearRangeObstacles.currentValue;
        Vector3 clearArea = new Vector3(size.x + (Mathf.Sign(size.x) * clearRange), size.y + (Mathf.Sign(size.y) * clearRange), size.z + (Mathf.Sign(size.z) * clearRange));
        if (area.IsBlocked(pos, clearArea, rot, layerMask, showChecks)) return false;

        if (script == null)
        {
            t.SetLocalPositionAndRotation(pos, rot);
            t.localScale = size;
        }
        else
        {
            // the prefab's width runs along local X, so turn it when the wall runs along Z
            bool alongZ = size.z > size.x;
            float width = alongZ ? size.z : size.x;
            float thick = alongZ ? size.x : size.z;
            t.SetLocalPositionAndRotation(pos, alongZ ? rot * Quaternion.Euler(0, 90, 0) : rot);

            var (holeSize, holeCenter) = SampleHole(new Vector2(width, size.y));
            script.Configure(new Vector2(width, size.y), thick, holeSize, holeCenter);
        }
        t.gameObject.SetActive(true);
        Physics.SyncTransforms(); 
        return true;
    }

    (Vector2, Vector2) SampleHole(Vector2 wall)
    {
        const float minHole = 4f;   // roughly 3-4x drone size; later drive this from a curriculum parameter
        Vector2 hole = new(
            Random.Range(Mathf.Min(minHole, wall.x * 0.5f), wall.x * 0.5f),
            Random.Range(Mathf.Min(minHole, wall.y * 0.5f), wall.y * 0.5f));
        Vector2 maxOffset = (wall - hole) * 0.5f;
        Vector2 center = new(Random.Range(-maxOffset.x, maxOffset.x),
                             Random.Range(-maxOffset.y, maxOffset.y));
        return (hole, center);
    }
    static bool InsideArea(Vector3 pos, Vector3 ext, Vector3 area) =>
    pos.x - ext.x >= -area.x / 2 - Eps && pos.x + ext.x <= area.x / 2 + Eps &&
    pos.y - ext.y >= -Eps && pos.y + ext.y <= area.y + Eps &&
    pos.z - ext.z >= -area.z / 2 - Eps && pos.z + ext.z <= area.z / 2 + Eps;

    static Vector3 RotatedExtents(Vector3 half, Quaternion rot)
    {
        Vector3 x = rot * Vector3.right, y = rot * Vector3.up, z = rot * Vector3.forward;
        return new Vector3(
            Mathf.Abs(x.x) * half.x + Mathf.Abs(y.x) * half.y + Mathf.Abs(z.x) * half.z,
            Mathf.Abs(x.y) * half.x + Mathf.Abs(y.y) * half.y + Mathf.Abs(z.y) * half.z,
            Mathf.Abs(x.z) * half.x + Mathf.Abs(y.z) * half.y + Mathf.Abs(z.z) * half.z);
    }

    (Vector3, Vector3, Quaternion) SamplePillar(TraningArea area)
    {
        Vector3 a = area.AreaSize;
        var size = new Vector3(Random.Range(1f, enviormentController.maxPillarSize.currentValue), a.y * 0.5f, Random.Range(1f, enviormentController.maxPillarSize.currentValue));
        var pos = new Vector3(Random.Range(-a.x / 2 + 10, a.x / 2 - 10), a.y * 0.5f, Random.Range(-a.z / 2 + 10, a.z / 2 - 10));
        return (pos, size, Quaternion.identity);
    }
    (Vector3, Vector3, Quaternion) SampleWall(TraningArea area)
    {
        Vector3 a = area.AreaSize;
        bool alongX = Random.value < 0.5f;
        float h = Mathf.Min(Random.Range(1f, enviormentController.maxWallSize.currentValue), a.y);
        float thickness = Random.Range(1f, enviormentController.maxThickness.currentValue);

        Vector3 size = alongX ? new Vector3(a.x, h, thickness) : new Vector3(thickness, h, a.z);
        float y = Random.Range(h / 2, a.y - h / 2);   // fully inside, can float so the drone flies under/over
        Vector3 pos = alongX
            ? new Vector3(0, y, Random.Range(-a.z / 2 + 10, a.z / 2 - 10))
            : new Vector3(Random.Range(-a.x / 2 + 10, a.x / 2 - 10), y, 0);
        return (pos, size, Quaternion.identity);
    }
    (Vector3, Vector3, Quaternion) SampleObstacle(TraningArea area, EnviormentController env)
    {
        Vector3 a = area.AreaSize;
        var size = new Vector3(
            Random.Range(1f, env.obstacleWidth.currentValue),
            Random.Range(3f, env.obstacleHight.currentValue),
            Random.Range(1f, env.obstacleWidth.currentValue));
        float tilt = env.obstacleRotation.currentValue;
        var rot = Quaternion.Euler(Random.Range(0f, tilt), Random.Range(0f, tilt), Random.Range(0f, tilt));

        Vector3 e = RotatedExtents(size * 0.5f, rot);
        var pos = new Vector3(
            Random.Range(-a.x / 2 + e.x, a.x / 2 - e.x),
            Random.Range(e.y, a.y - e.y),
            Random.Range(-a.z / 2 + e.z, a.z / 2 - e.z));
        return (pos, size, rot);
    }
}