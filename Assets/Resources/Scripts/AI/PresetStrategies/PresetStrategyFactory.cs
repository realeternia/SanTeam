using System.Collections.Generic;
using CommonConfig;

/// <summary>
/// 预设阵容策略工厂：按 PlayerConfig.Strategy 分发到对应策略类（一种打法一个类，便于单独修改维护）。
/// 未识别/空值按 flex（只看 Like）处理，并记录告警方便发现配置拼写错误。
/// </summary>
public static class PresetStrategyFactory
{
    /// <summary>按玩家配置生成预设名单（不依赖 PlayerInfo：开局生成与 Editor 预设模拟器共用）</summary>
    public static List<int> Build(PlayerConfig playerConfig)
    {
        var strategy = Create(playerConfig != null ? playerConfig.Strategy : null);
        return strategy.Build(playerConfig);
    }

    private static PresetStrategyBase Create(string strategy)
    {
        if (strategy == AIConst.StrategyFlex || string.IsNullOrEmpty(strategy))
            return new PresetStrategyFlex();
        if (strategy == AIConst.StrategyHighQuality)
            return new PresetStrategyHighQuality();
        if (strategy == AIConst.StrategyFriendFirst)
            return new PresetStrategyFriendFirst();
        if (strategy == AIConst.StrategyKingdomFirst)
            return new PresetStrategyKingdomFirst();
        if (strategy == AIConst.StrategyJobFirst)
            return new PresetStrategyJobFirst();

        GameLog.Warn($"PresetStrategyFactory: 未知打法[{strategy}]，按 flex 处理，请检查 PlayerConfig.Strategy");
        return new PresetStrategyFlex();
    }
}
