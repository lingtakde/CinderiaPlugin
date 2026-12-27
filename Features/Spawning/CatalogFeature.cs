using System;
using System.Collections.Generic;
using System.Linq;
using Rogue;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;

namespace CinderiaPlugin.Features.Spawning;

internal abstract class CatalogFeature<T> : IFeature where T : class
{
    private const float RetryInterval = 1f;

    private IReadOnlyList<T> items = Array.Empty<T>();
    private ExcelData loadedFrom;
    private float nextLoadTime;

    public abstract string Name { get; }

    // 数据表加载完成或被游戏换掉后重新查询，其余时候一直返回同一个数组。
    public IReadOnlyList<T> Items
    {
        get
        {
            var excel = GameAccess.Excel;
            if (!ReferenceEquals(excel, loadedFrom) && Time.unscaledTime >= nextLoadTime) Load(excel);
            return items;
        }
    }

    public virtual void Update()
    {
    }

    protected abstract IEnumerable<T> Query(ExcelData excel);

    private void Load(ExcelData excel)
    {
        nextLoadTime = Time.unscaledTime + RetryInterval;
        try
        {
            if (!excel)
            {
                LogBus.Warn($"{Name}: 游戏数据表尚未加载");
                return;
            }

            items = Query(excel).ToArray();
            loadedFrom = excel;
            LogBus.Info($"{Name}: 已加载 {items.Count} 项");
        }
        catch (Exception ex)
        {
            LogBus.Error($"{Name}: 加载失败: {ex}");
        }
    }
}
