using Spine;
using UnityEngine;

namespace CinderiaPlugin.Features.Visual;

// 只统计实际可见的部件。Skeleton.GetBounds 和网格包围盒会把透明部件与发光特效也算进去，结果偏大。
internal sealed class SkeletonBounds
{
    private const float MinVisibleAlpha = 0.1f;

    private float[] vertices = new float[8];

    public bool TryMeasure(Skeleton skeleton, out Rect rect)
    {
        var min = Vector2.positiveInfinity;
        var max = Vector2.negativeInfinity;

        var slots = skeleton.DrawOrder.AppliedPose;
        for (var i = 0; i < slots.Count; i++)
        {
            var count = ReadVisibleVertices(skeleton, slots.Items[i]);
            for (var v = 0; v < count; v += 2)
            {
                var point = new Vector2(vertices[v], vertices[v + 1]);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
        }

        rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return min.x < max.x && min.y < max.y;
    }

    private int ReadVisibleVertices(Skeleton skeleton, Slot slot)
    {
        // 游戏通过 GetAppliedColor 把被遮罩的部件透明度置零，必须读它而不是姿态中的原始颜色。
        var alpha = slot.GetAppliedColor().a;
        if (!slot.Bone.Active || slot.Data.BlendMode == BlendMode.Additive || alpha < MinVisibleAlpha)
        {
            return 0;
        }

        switch (slot.AppliedPose.Attachment)
        {
            case RegionAttachment region when alpha * region.GetColor().a >= MinVisibleAlpha:
                region.ComputeWorldVertices(slot, region.GetOffsets(slot.AppliedPose), vertices, 0);
                return 8;

            case MeshAttachment mesh when alpha * mesh.GetColor().a >= MinVisibleAlpha:
                var count = mesh.WorldVerticesLength;
                if (vertices.Length < count)
                {
                    vertices = new float[count];
                }

                mesh.ComputeWorldVertices(skeleton, slot, 0, count, vertices, 0);
                return count;

            default:
                return 0;
        }
    }
}
