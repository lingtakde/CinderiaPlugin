using Rogue.Units;
using UnityEngine;
using CinderiaPlugin.Core;

namespace CinderiaPlugin.Features.Visual;

// 一个敌人在画面里的位置。内部存世界坐标，敌人死后镜头继续移动，方框也会留在原地。
internal sealed class EspTarget
{
    private const float GrowRate = 25f;
    private const float ShrinkRate = 6f;
    private const float YieldDuration = 0.15f;
    private const float IconHalfHeight = 0.55f;
    private const float MaxBarDistance = 10f;

    private Matrix4x4 pose;
    private Rect body;

    // 血条和 Buff 图标的上沿，相对敌人的位置。
    private Vector3 head;

    // 名牌给血条和 Buff 图标让位的程度，0 到 1。
    private float barYield;
    private float iconYield;

    public EspTarget(double now, float seed)
    {
        AppearedAt = now;
        Seed = seed;
        SeenAt = double.NegativeInfinity;
    }

    public string Name { get; private set; }
    public double AppearedAt { get; }
    public double SeenAt { get; private set; }

    // 0 到 1，各个敌人不同，让方框上的流光错开。
    public float Seed { get; }

    // 以下由 Project 更新，单位是像素，原点在屏幕左上角。
    public Rect Box { get; private set; }
    public float Depth { get; private set; }

    // 名牌底边的中点。头顶有血条时在血条上方，否则在方框上方。
    public Vector2 Above { get; private set; }

    private Vector3 Position => pose.GetColumn(3);

    // measured 是模型在骨架坐标里的范围。smooth 为假时各个数值直接到位。
    public void Follow(Creep enemy, Rect measured, double now, bool smooth)
    {
        // 第一次看到时间隔是无穷大，同样直接到位。
        var elapsed = smooth ? (float)(now - SeenAt) : float.PositiveInfinity;
        SeenAt = now;
        Name = enemy.data.GetDisplayName();
        pose = enemy.animation.transform.localToWorldMatrix;
        body = Rect.MinMaxRect(
            Settle(body.xMin, measured.xMin, measured.xMin < body.xMin, elapsed),
            Settle(body.yMin, measured.yMin, measured.yMin < body.yMin, elapsed),
            Settle(body.xMax, measured.xMax, measured.xMax > body.xMax, elapsed),
            Settle(body.yMax, measured.yMax, measured.yMax > body.yMax, elapsed));

        // 游戏不显示血条时，会停用它或把它移到很远的地方。
        var bar = enemy.health;
        var hasBar = bar && bar.gameObject.activeInHierarchy
            && Vector3.Distance(bar.transform.position, enemy.transform.position) < MaxBarDistance;
        barYield = Yield(barYield, hasBar, elapsed);
        if (!hasBar) return;

        // Buff 图标挂在血条上方。
        iconYield = Yield(iconYield, bar.buffs.childCount > 0, elapsed);
        head = Vector3.Lerp(
            bar.黑底.transform.TransformPoint(0f, bar.黑底.size.y / 2f, 0f),
            bar.buffs.TransformPoint(0f, IconHalfHeight, 0f),
            iconYield) - Position;
    }

    // 算出屏幕上的位置，不在画面内时返回 false。
    public bool Project(Camera camera, float scale)
    {
        var min = Vector2.positiveInfinity;
        var max = Vector2.negativeInfinity;
        for (var corner = 0; corner < 4; corner++)
        {
            // 敌人是朝镜头倾斜的平面，必须在它自身的平面内测量后再投影；世界轴对齐包围盒会明显偏大且偏移。
            var point = ToScreen(camera, pose.MultiplyPoint3x4(new Vector3(
                (corner & 1) == 0 ? body.xMin : body.xMax,
                (corner & 2) == 0 ? body.yMin : body.yMax)));
            if (point.z <= 0f) return false;

            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }

        // 对齐到整数像素，否则细线会发虚。先定尺寸再定位置，移动时宽高不会来回跳。
        var center = (min + max) / 2f;
        var width = Mathf.Round((max.x - min.x) * scale);
        var height = Mathf.Round((max.y - min.y) * scale);
        Box = new Rect(Mathf.Round(center.x - width / 2f), Mathf.Round(center.y - height / 2f), width, height);
        Depth = ToScreen(camera, Position).z;

        Above = new Vector2(Box.center.x, Box.yMin);
        if (barYield > 0f)
        {
            var top = ToScreen(camera, Position + head);
            Above = Vector2.Lerp(Above, new Vector2(top.x, Mathf.Min(top.y, Box.yMin)), barYield);
        }

        return Box.Overlaps(new Rect(0f, 0f, Screen.width, Screen.height));
    }

    // 挥动武器会让范围忽大忽小：变大时很快跟上，变小时慢慢收回。
    private static float Settle(float shown, float actual, bool grows, float elapsed) =>
        Mathf.Lerp(actual, shown, Mathf.Exp(-(grows ? GrowRate : ShrinkRate) * elapsed));

    private static float Yield(float current, bool shown, float elapsed) =>
        Mathf.MoveTowards(current, shown ? 1f : 0f, elapsed / YieldDuration);

    private static Vector3 ToScreen(Camera camera, Vector3 world)
    {
        var point = camera.WorldToViewportPoint(world);
        return new Vector3(point.x * Screen.width, (1f - point.y) * Screen.height, point.z);
    }
}
