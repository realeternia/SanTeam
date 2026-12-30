using System;
using System.Collections.Generic;
using UnityEngine;

public static class SysRandom
{
    // 用指定种子从候选列表无放回抽取 count 个（不影响全局随机序列，供固定种子抽取用）
    public static List<int> SampleDistinct(IList<int> source, int count, int seed)
    {
        var result = new List<int>();
        if (source == null || source.Count == 0 || count <= 0)
            return result;
        var pool = new List<int>(source);
        var rnd = new System.Random(seed);
        int take = Math.Min(count, pool.Count);
        for (int i = 0; i < take; i++)
        {
            int idx = rnd.Next(pool.Count);
            result.Add(pool[idx]);
            pool.RemoveAt(idx);
        }
        return result;
    }

    private static System.Random _random = new System.Random();

    public static void Seed(int seed)
    {
        _random = new System.Random(seed);
    }

    public static int Range(int min, int max)
    {
        return _random.Next(min, max);
    }

    public static float Range(float min, float max)
    {
        return (float)_random.NextDouble() * (max - min) + min;
    }

    public static float Value
    {
        get { return (float)_random.NextDouble(); }
    }

    public static int Next(int max)
    {
        return _random.Next(max);
    }

    public static Vector2 InsideUnitCircle
    {
        get
        {
            double angle = _random.NextDouble() * Math.PI * 2;
            double radius = Math.Sqrt(_random.NextDouble());
            return new Vector2((float)(Math.Cos(angle) * radius), (float)(Math.Sin(angle) * radius));
        }
    }
}
