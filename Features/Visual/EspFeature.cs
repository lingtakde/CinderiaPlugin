using System.Collections.Generic;
using Rogue.Units;
using UnityEngine;
using CinderiaPlugin.Core;

namespace CinderiaPlugin.Features.Visual;

// 算出每个敌人的方框位置，外观由 EspOverlay 绘制。
internal sealed class EspFeature : IFeature
{
    public const float LeaveDuration = 0.3f;

    // 敌人完全隐身或潜地时没有可见部件，用固定大小的框标出位置（骨架坐标，原点在脚底）。
    private static readonly Rect HiddenBody = new Rect(-0.3f, 0f, 0.6f, 0.6f);

    private readonly SkeletonBounds skeletonBounds = new SkeletonBounds();
    private readonly Dictionary<Creep, EspTarget> targets = new Dictionary<Creep, EspTarget>();
    private readonly List<EspTarget> visible = new List<EspTarget>();
    private readonly List<Creep> gone = new List<Creep>();
    private Camera camera;
    private int serial;

    public string Name => "视觉";

    public void Update()
    {
    }

    // 每帧绘制时调用一次，返回画面里的敌人，由远到近。smooth 为真时方框平滑跟随，敌人死后还会保留 LeaveDuration 秒。
    public List<EspTarget> Track(double now, bool smooth)
    {
        visible.Clear();
        var game = Rogue.Game.Inst;
        var view = CheatApp.Config.EspEnabled.Value && game ? game.mainCamera : null;
        // 换场景后原来的位置都已失效。
        if (view != camera) targets.Clear();
        camera = view;
        if (!view) return visible;

        foreach (var enemy in GameAccess.GetEnemies())
        {
            if (!enemy.animation || enemy.animation.Skeleton == null) continue;
            if (!skeletonBounds.TryMeasure(enemy.animation.Skeleton, out var body)) body = HiddenBody;
            if (!targets.TryGetValue(enemy, out var target)) targets.Add(enemy, target = new EspTarget(now, serial++ * 0.618f % 1f));
            target.Follow(enemy, body, now, smooth);
        }

        gone.Clear();
        foreach (var pair in targets)
        {
            if (now - pair.Value.SeenAt > (smooth ? LeaveDuration : 0f)) gone.Add(pair.Key);
            else if (pair.Value.Project(view, CheatApp.Config.EspBoxScale.Value)) visible.Add(pair.Value);
        }

        foreach (var enemy in gone) targets.Remove(enemy);
        visible.Sort((a, b) => b.Depth.CompareTo(a.Depth));
        return visible;
    }
}
