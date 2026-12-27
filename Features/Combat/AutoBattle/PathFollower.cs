using Rogue;
using UnityEngine;
using UnityEngine.AI;

namespace CinderiaPlugin.Features.Combat.AutoBattle;

internal sealed class PathFollower
{
    private const float RepathInterval = 0.2f;
    private const float CornerReached = 0.25f;
    private const float FallbackSampleRadius = 3f;
    private const float StuckCheckInterval = 0.8f;
    private const float StuckDistance = 0.12f;

    private Vector3[] corners = new Vector3[0];
    private int cornerIndex;
    private float nextRepath;

    private bool isTrackingProgress;
    private Vector3 progressOrigin;
    private float progressTime;

    // 连续几次检查都没有前进。
    public int StuckCount { get; private set; }

    public void Reset()
    {
        corners = new Vector3[0];
        nextRepath = 0f;
        StuckCount = 0;
        StopTracking();
    }

    public void StopTracking() => isTrackingProgress = false;

    public Vector3 GetDirection(Vector3 from, Vector3 to)
    {
        if (Time.unscaledTime >= nextRepath)
        {
            nextRepath = Time.unscaledTime + RepathInterval;
            corners = FindPath(from, to);
            cornerIndex = 1;
        }

        while (cornerIndex < corners.Length && Flat(corners[cornerIndex] - from).magnitude <= CornerReached)
        {
            cornerIndex++;
        }

        var next = cornerIndex < corners.Length ? corners[cornerIndex] : to;
        return Flat(next - from).normalized;
    }

    // 每隔一段时间检查一次位移，刚好发现卡住的那一帧返回 true。
    public bool CheckStuck(Vector3 position, bool canMove)
    {
        if (!canMove)
        {
            StopTracking();
            return false;
        }

        if (!isTrackingProgress)
        {
            isTrackingProgress = true;
            progressOrigin = position;
            progressTime = Time.time;
            return false;
        }

        if (Time.time - progressTime < StuckCheckInterval)
        {
            return false;
        }

        var isStuck = Flat(position - progressOrigin).magnitude < StuckDistance;
        StuckCount = isStuck ? StuckCount + 1 : 0;
        progressOrigin = position;
        progressTime = Time.time;
        return isStuck;
    }

    private static Vector3[] FindPath(Vector3 from, Vector3 to)
    {
        // 优先走避开陷阱的路。
        if (MapUtils.Try计算完整路径(from, to, out var path))
        {
            return path.corners;
        }

        // 出口和飞行的敌人在导航网格外面，先走到离它最近的安全位置。
        if (MapUtils.TryClampToNavMesh(to, out var nearest, false, FallbackSampleRadius)
            && MapUtils.Try计算完整路径(from, nearest, out path))
        {
            return path.corners;
        }

        // 站在陷阱上，或者被陷阱隔开时，允许穿过陷阱，走不到就尽量靠近。
        path = new NavMeshPath();
        return NavMesh.SamplePosition(from, out var start, FallbackSampleRadius, NavMesh.AllAreas)
            && NavMesh.SamplePosition(to, out var end, FallbackSampleRadius, NavMesh.AllAreas)
            && NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path)
                ? path.corners
                : new Vector3[0];
    }

    private static Vector3 Flat(Vector3 vector) => new Vector3(vector.x, 0f, vector.z);
}
