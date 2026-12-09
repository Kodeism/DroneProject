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



    //small floating-point tolerance (epsilon) to prevent precision errors when checking area edges
    const float Eps = 0.01f;
    const float EdgeMargin = 10f;
    readonly List<Transform> pillars = new();
    readonly List<Transform> walls = new();
    readonly List<Transform> holedWalls = new();
    readonly List<Transform> obstacles = new();

    private EnviormentController enviormentController;

    readonly struct SpawnCandidate
    {
        public readonly Vector3 Position;
        public readonly Vector3 Size;
        public readonly Quaternion Rotation;

        public SpawnCandidate(Vector3 position, Vector3 size, Quaternion rotation)
        {
            Position = position;
            Size = size;
            Rotation = rotation;
        }
    }





    /// <summary>
    /// Called at the start of each training episode to resize pools and randomize obstacle layouts.
    /// </summary>
    public void Randomize(TraningArea area, EnviormentController env)
    {
        //adjust object pool sizes dynamically to match current curriculum learning parameters
        enviormentController = env;
        Resize(pillars, pillarPrefab, (int)env.numberOfPillars.currentValue);
        Resize(walls, wallPrefab, (int)env.numberOfWalls.currentValue);
        Resize(obstacles, pillarPrefab, (int)env.numberOfObstacles.currentValue);
        Resize(holedWalls, holedWallPrefab, (int)env.numberOfHoledWalls.currentValue);



        PlaceAll(obstacles, area, () => SampleObstacle(area, env));
        PlaceAll(pillars, area, () => SamplePillar(area));
        PlaceAll(walls, area, () => SampleWall(area));
        PlaceHoledWalls(holedWalls, area, () => SampleWall(area));
        
        //ensure all physics colliders match their new Transform positions before rendering continues (for drone spawning and target spawning)
        Physics.SyncTransforms();
    }


    /// <summary>
    /// Attempts to place each holed wall by generating a random hole configuration and checking for overlaps.
    /// </summary>
    /// <param name="pool">List of pooled holed wall Transforms.</param>
    /// <param name="area">The training area bounds and overlap checker.</param>
    /// <param name="sample">Parameterless delegate returning a tuple of (position, size, rotation).</param>
    void PlaceHoledWalls(List<Transform> pool, TraningArea area, Func<SpawnCandidate> sample)
    {
        //since walls and holed walls are the same in dimentions we simply test with the normal walls and 
        foreach (var t in pool)
        {
            WallWithHole wallScript = t.GetComponent<WallWithHole>();
            for (int i = 0; i < maxAttempts; i++)
            {
                SpawnCandidate candidate = sample();
                if (TryPlace(t, candidate.Position, candidate.Size, candidate.Rotation, area, wallScript))
                    break;
            }
        }
    }
    /// <summary>
    /// Grows or shrinks an object pool to match the target count, then deactivates all items.
    /// </summary>
    void Resize(List<Transform> pool, Transform prefab, int count)
    {
        //instantiate new objects if the curriculum requires more obstacles
        while (pool.Count < count)
            pool.Add(Instantiate(prefab, transform));
        //destroy excess objects from the end of the list if the count decreased
        while (pool.Count > count)
        {
            Destroy(pool[pool.Count - 1].gameObject);
            pool.RemoveAt(pool.Count - 1);
        }
        //hide all objects initially; only obstacles that pass TryPlace will be re-activated
        foreach (var t in pool)
            t.gameObject.SetActive(false);
    }
    /// <summary>
    /// Attempts to place standard obstacles from a pool using rejection sampling.
    /// </summary>
    void PlaceAll(List<Transform> pool, TraningArea area, Func<SpawnCandidate> sample)
    {
        foreach (var t in pool)
        {
            for (int i = 0; i < maxAttempts; i++)
            {
                SpawnCandidate candidate = sample();
                if (TryPlace(t, candidate.Position, candidate.Size, candidate.Rotation, area))
                    break;
            }
        }
    }
    /// <summary>
    /// Validates bounds and clearance, applies transforms (or builds holed wall geometry), and activates the object.
    /// </summary>
    bool TryPlace(Transform t, Vector3 pos, Vector3 size, Quaternion rot, TraningArea area, WallWithHole script = default)
    {
        //calculate the world-space Axis-Aligned Bounding Box half-extents for the rotated size
        Vector3 ext = RotatedExtents(size * 0.5f, rot);
        //reject if any rotated corner extends outside the training arena boundaries
        if (!InsideArea(pos, ext, area.AreaSize)) return false;

        //expand the obstacle's dimensions by clearRange to ensure a navigable buffer around it.
        //mathf.Sign ensures clearRange always increases the magnitude outward even if a size axis is negative.
        float clearRange = enviormentController.clearRangeObstacles.currentValue;
        Vector3 clearArea = size + Vector3.one * clearRange;

        //reject if the expanded bounding box overlaps existing obstacles, the drone, or the target
        if (area.IsBlocked(pos, clearArea, rot, layerMask, showChecks)) return false;

        if (script == null)
        {
            //standard obstacle: directly apply position, rotation, and scale
            t.SetLocalPositionAndRotation(pos, rot);
            t.localScale = size;
        }
        else
        {
            // the prefab's width runs along local X, so turn it when the wall runs along Z
            //holed wall: avoid non-uniform scaling (which warps the hole); rotate 90° if aligned along Z
            bool alongZ = size.z > size.x;
            float width = alongZ ? size.z : size.x;
            float thick = alongZ ? size.x : size.z;
            t.SetLocalPositionAndRotation(pos, alongZ ? rot * Quaternion.Euler(0, 90, 0) : rot);

            var (holeSize, holeCenter) = SampleHole(new Vector2(width, size.y));
            script.Configure(new Vector2(width, size.y), thick, holeSize, holeCenter);
        }
        t.gameObject.SetActive(true);
        //force Unity to update this collider in the physics engine immediately so the next obstacle in the loop detects it
        Physics.SyncTransforms(); 
        return true;
    }
    /// <summary>
    /// Generates a random hole size and offset guaranteed to stay completely inside the wall's outer frame.
    /// </summary>
    (Vector2, Vector2) SampleHole(Vector2 wall)
    {
        const float minHole = 4f;
        //clamp hole size between minHole (if the wall is large enough) and 50% of the wall's dimensions
        Vector2 hole = new(
            Random.Range(Mathf.Min(minHole, wall.x * 0.5f), wall.x * 0.5f),
            Random.Range(Mathf.Min(minHole, wall.y * 0.5f), wall.y * 0.5f));
        //calculate maximum center offset so the hole's edges never break through the wall's outer edges
        Vector2 maxOffset = (wall - hole) * 0.5f;
        Vector2 center = new(Random.Range(-maxOffset.x, maxOffset.x),
                             Random.Range(-maxOffset.y, maxOffset.y));
        return (hole, center);
    }
    /// <summary>
    /// Checks if a box centered at 'pos' with world-space half-extents 'ext' fits completely inside 'area'.
    /// Assumes X and Z are centered at 0, while Y starts at 0 (floor) and goes up to area.y (ceiling).
    /// </summary>
    static bool InsideArea(Vector3 pos, Vector3 ext, Vector3 area)
    {
        return 
            pos.x - ext.x >= -area.x / 2 - Eps && 
            pos.x + ext.x <= area.x / 2 + Eps && 
            pos.y - ext.y >= -Eps && 
            pos.y + ext.y <= area.y + Eps &&
            pos.z - ext.z >= -area.z / 2 - Eps && 
            pos.z + ext.z <= area.z / 2 + Eps;
    }


    /// <summary>
    /// Computes the world-space Axis-Aligned Bounding Box (AABB) half-extents of a rotated box.
    /// Projects the rotated local axes onto the world X, Y, and Z axes using absolute dot products.
    /// </summary>
    static Vector3 RotatedExtents(Vector3 half, Quaternion rot)
    {
        Vector3 x = rot * Vector3.right, y = rot * Vector3.up, z = rot * Vector3.forward;
        return new Vector3(
            Mathf.Abs(x.x) * half.x + Mathf.Abs(y.x) * half.y + Mathf.Abs(z.x) * half.z,
            Mathf.Abs(x.y) * half.x + Mathf.Abs(y.y) * half.y + Mathf.Abs(z.y) * half.z,
            Mathf.Abs(x.z) * half.x + Mathf.Abs(y.z) * half.y + Mathf.Abs(z.z) * half.z);
    }
    /// <summary>
    /// Generates random dimensions and floor-grounded position for a vertical pillar.
    /// </summary>
    SpawnCandidate SamplePillar(TraningArea area)
    {
        Vector3 a = area.AreaSize;
        var size = new Vector3(Random.Range(1f, enviormentController.maxPillarSize.currentValue), a.y * 0.5f, Random.Range(1f, enviormentController.maxPillarSize.currentValue));
        var pos = new Vector3(Random.Range(-a.x / 2 + EdgeMargin, a.x / 2 - EdgeMargin), a.y * 0.5f, Random.Range(-a.z / 2 + EdgeMargin, a.z / 2 - EdgeMargin));
        return new SpawnCandidate(pos, size, Quaternion.identity);
    }
    /// <summary>
    /// Generates a wall spanning the full X or Z width of the arena at a random height so the drone can fly over or under it.
    /// </summary>
    SpawnCandidate SampleWall(TraningArea area)
    {
        Vector3 a = area.AreaSize;
        bool alongX = Random.value < 0.5f;
        float h = Mathf.Min(Random.Range(1f, enviormentController.maxWallSize.currentValue), a.y);
        float thickness = Random.Range(1f, enviormentController.maxThickness.currentValue);

        Vector3 size = alongX ? new Vector3(a.x, h, thickness) : new Vector3(thickness, h, a.z);
        float y = Random.Range(h / 2, a.y - h / 2);   // fully inside, can float so the drone flies under/over
        Vector3 pos = alongX
            ? new Vector3(0, y, Random.Range(-a.z / 2 + EdgeMargin, a.z / 2 - EdgeMargin))
            : new Vector3(Random.Range(-a.x / 2 + EdgeMargin, a.x / 2 - EdgeMargin), y, 0);
        return new SpawnCandidate(pos, size, Quaternion.identity);
    }
    /// <summary>
    /// Generates a tilted, floating obstacle block with a position pre-clamped to its rotated bounding box.
    /// </summary>
    SpawnCandidate SampleObstacle(TraningArea area, EnviormentController env)
    {
        Vector3 a = area.AreaSize;
        var size = new Vector3(
            Random.Range(1f, env.obstacleWidth.currentValue),
            Random.Range(3f, env.obstacleHight.currentValue),
            Random.Range(1f, env.obstacleWidth.currentValue));
        float tilt = env.obstacleRotation.currentValue;
        var rot = Quaternion.Euler(Random.Range(0f, tilt), Random.Range(0f, tilt), Random.Range(0f, tilt));
        
        
        //pre-calculate rotated half-extents so the sampled position is guaranteed to be inside the arena
        Vector3 e = RotatedExtents(size * 0.5f, rot);
        var pos = new Vector3(
            Random.Range(-a.x / 2 + e.x, a.x / 2 - e.x),
            Random.Range(e.y, a.y - e.y),
            Random.Range(-a.z / 2 + e.z, a.z / 2 - e.z));
        return new SpawnCandidate(pos, size, rot);
    }
}