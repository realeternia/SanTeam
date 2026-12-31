using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 独立买卡商店（金铲铲式）：每个玩家拥有自己的私有商店，人类只看/买自己的 5 格，
/// 可花 2 金刷新自己 5 格；点“结束”后各 AI 依次计算并购买自己的商店，随后进入战斗。
/// AI 商店不实例化 UI，仅用 ShopOffer 数据对象承载。
/// </summary>
public class IndependentShopMode : ShopMode
{
    public override ShopModeType Type => ShopModeType.Independent;

    private const int SLOT_COUNT = 5; // 每个玩家的私有商店格数

    private bool humanPhaseDone = false;
    private int currentHumanPid = -1; // 当前正在操作私有商店的人类玩家（-1=没有）
    private readonly List<int> pendingHumanPids = new List<int>(); // 本回合还没结束选牌的人类玩家（含被玩家接管的AI）
    private readonly HashSet<int> finishedHumanPids = new HashSet<int>(); // 本回合已完成选牌的人类玩家
    private readonly Dictionary<int, List<ShopOffer>> aiShops = new Dictionary<int, List<ShopOffer>>();

    // AI 私有商店锁卡：pid → 锁定卡位；锁定时长1回合（锁定当回合结束生效，下回合结束自动解锁）
    private class AiShopLock
    {
        public int slotIndex;
        public int cardId;
        public int lockRound; // 锁定的回合：下次进入商店(year=lockRound+1)时生效
    }

    // 静态存储：商店模式对象每回合重建，锁卡记录需跨回合保留（新开一局时由 GameManager.ResetPlayersForNewGame 清空）
    private static readonly Dictionary<int, List<AiShopLock>> aiLocks = new Dictionary<int, List<AiShopLock>>();

    public static void ClearAiLocks()
    {
        aiLocks.Clear();
    }

    public override void Begin()
    {
        host.ClearCards();
        // 独立买卡商店支持卡牌锁定（每个人类玩家各自一套锁定记录）
        host.SetLockMode(true);
        humanPhaseDone = false;
        currentHumanPid = -1;
        pendingHumanPids.Clear();
        finishedHumanPids.Clear();
        aiShops.Clear();

        // 人类玩家（含被玩家接管的AI）依次操作自己的私有商店；
        // 回合进行中通过背包把AI切成人类操作时，也会在下一个选牌回合被纳入
        for (int pid = 0; pid < GameManager.Instance.players.Length; pid++)
        {
            var player = GameManager.Instance.GetPlayer(pid);
            if (!player.isEliminated && !player.isAI && player.isHumanSeat)
                pendingHumanPids.Add(pid);
        }

        // AI(未被接管的)各生成私有 5 格（无 UI，各自按本人等级概率刷牌，like 走各自收藏池；已淘汰AI不参与）
        for (int pid = 0; pid < GameManager.Instance.players.Length; pid++)
        {
            var aiPlayer = GameManager.Instance.GetPlayer(pid);
            if (aiPlayer.isEliminated || !aiPlayer.isAI)
                continue;
            aiShops[pid] = BuildAiOffers(pid, aiPlayer);
        }

        if (pendingHumanPids.Count == 0)
        {
            humanPhaseDone = true;
            host.passBtn.gameObject.SetActive(false);
            GameLog.Debug("独立买卡商店：没有可操作的人类玩家，直接进入AI购买阶段");
        }
        else
        {
            StartNextHumanTurn();
        }
    }

    // 切到下一个人类的私有商店：重建可见5格并等待其点击“结束”。
    // 每次切换前重新扫描非AI玩家，确保刚被玩家接管的AI也能拿到本回合的选牌操作。
    private void StartNextHumanTurn()
    {
        if (currentHumanPid >= 0)
            finishedHumanPids.Add(currentHumanPid);
        currentHumanPid = -1;

        pendingHumanPids.Clear();
        for (int pid = 0; pid < GameManager.Instance.players.Length; pid++)
        {
            var p = GameManager.Instance.GetPlayer(pid);
            if (!p.isEliminated && !p.isAI && p.isHumanSeat && !finishedHumanPids.Contains(pid))
                pendingHumanPids.Add(pid);
        }

        if (pendingHumanPids.Count == 0)
        {
            humanPhaseDone = true;
            host.ClearCards();
            host.passBtn.gameObject.SetActive(false);
            return;
        }

        int nextPid = pendingHumanPids[0];
        var player = GameManager.Instance.GetPlayer(nextPid);
        currentHumanPid = nextPid;

        host.ClearCards();
        int level = player.level;
        for (int i = 0; i < SLOT_COUNT; i++)
        {
            // 上一商店阶段锁定的卡位在本阶段保持原卡牌与原位置（按玩家pid分别读取）
            int lockedCardId = host.GetLockedCardId(nextPid, i);
            int heroId;
            if (lockedCardId > 0 && HeroConfig.HasConfig(lockedCardId))
            {
                heroId = lockedCardId;
            }
            else
            {
                if (lockedCardId > 0)
                {
                    GameLog.Warn($"独立买卡商店：玩家{nextPid} 卡位{i}的锁定卡牌 {lockedCardId} 配置不存在，改为随机刷牌");
                    host.RemoveShopLock(nextPid, i);
                }
                heroId = RollOffer(level, nextPid).cardId;
            }

            var view = host.CreateCardView(heroId);
            view.shopSlotIndex = i;
            view.SetLocked(lockedCardId > 0 && heroId == lockedCardId);
            host.cardViews.Add(view);
        }
        host.LayoutCards(host.cardViews, SLOT_COUNT, 3);

        host.passBtn.gameObject.SetActive(true);
        host.SetPassButtonLabel("结束");

        GameManager.Instance.OnPlayerTurn(nextPid);
        host.mySelect.UpdateCards(player);
        // 切到下一个人：卡面提示（已拥有/好友/同职业）必须按该玩家重算
        host.RefreshCardEffects(player);
    }

    public override PlayerInfo GetActingPlayer()
    {
        if (!humanPhaseDone && currentHumanPid >= 0)
            return GameManager.Instance.GetPlayer(currentHumanPid);
        // AI 购买阶段没有人类在操作：返回pid0避免空引用（此时可见卡牌已清空，界面不可购买）
        return GameManager.Instance.GetPlayer(0);
    }

    public override List<ShopOffer> GetOffers(int pid)
    {
        // 当前人类玩家：可见卡位
        var acting = GetActingPlayer();
        if (acting != null && acting.pid == pid)
        {
            var list = new List<ShopOffer>();
            foreach (var v in host.cardViews)
            {
                if (!v.isSold)
                    list.Add(v.ToOffer());
            }
            return list;
        }

        // AI：隐藏商店，过滤掉已售出的报价
        if (aiShops.TryGetValue(pid, out var offers))
            return offers.Where(o => !o.sold).ToList();
        return new List<ShopOffer>();
    }

    public override void OnHumanPass()
    {
        if (humanPhaseDone)
            return;
        var acting = GetActingPlayer();
        if (acting == null || acting.isAI)
            return;
        StartNextHumanTurn();
    }

    public override void OnHumanRefresh()
    {
        if (humanPhaseDone)
            return;
        var acting = GetActingPlayer();
        if (acting == null || acting.isAI)
            return;
        if (!DivinationManager.CanRefresh(acting))
        {
            SystemTip.Show($"金币不足，刷新需要{DivinationManager.GetRefreshCost(acting)}金币");
            return;
        }
        RefreshShopFor(acting.pid);
    }

    public override IEnumerator Drive()
    {
        host.IsShopEnd = false;

        // 所有人类依次自由购买/刷新，直到各自点击“结束”；期间开启AI托管的玩家自动跳过其人类回合
        while (!humanPhaseDone)
        {
            if (currentHumanPid >= 0)
            {
                var cur = GameManager.Instance.GetPlayer(currentHumanPid);
                if (cur == null || cur.isAI)
                {
                    GameLog.Debug($"独立买卡商店：玩家{currentHumanPid} 已开启AI托管，自动进入下一位人类");
                    StartNextHumanTurn();
                    continue;
                }
            }
            yield return new WaitForSeconds(0.2f);
        }

        // 人类全部结束后：未被接管的 AI 依次计算并购买自己的私有商店（可刷新）
        for (int pid = 0; pid < GameManager.Instance.players.Length; pid++)
        {
            while (IsPanelBlocked())
                yield return new WaitForSeconds(0.2f);

            var player = GameManager.Instance.GetPlayer(pid);
            if (player.isEliminated || player.nextSkip || !player.isAI)
                continue;

            // 回合中途被开启AI托管的人类席位：补建其私有AI商店，保证自动买卡正常进行
            if (!aiShops.ContainsKey(pid))
                aiShops[pid] = BuildAiOffers(pid, player);

            // 后台组的买卡没有任何界面表现，不需要逐个等待节奏
            bool background = GameManager.Instance.IsBackgroundPlayer(pid);

            // 买卡/刷新循环：刷新次数不设上限，金币花光（付不起刷新费）自然结束；
            // 迭代上限按初始金币推算（每次买卡或刷新至少消耗 RefreshGoldCost），仅作防死循环保护
            int guard = player.gold / CardShopManager.RefreshGoldCost + DivinationManager.GetFreeRefreshCount(player) + 10;
            while (guard-- > 0)
            {
                // 每次购买后重新拉取报价：AI 隐藏商店买入会把报价标记为已售出，需过滤，避免重复买同一张
                var offers = GetOffers(pid);

                // 买得动就继续买（复用共享模式同一套 AI 评分/购买）
                if (PlayerAI.AiCheckBuyCard(player, offers))
                    continue;

                // 买不动：当前无可用卡（或"钱多"）且付得起刷新费就继续刷新，否则留钱到下回合
                if (PlayerAI.ShouldAiRefresh(player, offers))
                {
                    RefreshShopFor(pid);
                    continue;
                }
                break;
            }

            // 回合末锁卡：只把"本回合买不起的预设卡"锁到下回合（非预设卡不锁），下回合结束自动解锁
            TryLockAiCard(pid, player);

            // 逐个 AI 结算之间保留一点节奏，避免 AI 选牌一瞬间全部结算完、商店立刻结束（后台组不等）
            if (!background)
                yield return new WaitForSeconds(SysRandom.Range(0.25f, 0.5f));
        }

        host.RequestEnd();
    }

    // 买卡阶段结束后判定是否锁卡：每个 AI 最多锁 AiLockMaxPerShop 个卡位
    private void TryLockAiCard(int pid, PlayerInfo player)
    {
        var activeLocks = GetActiveLocks(pid);
        if (activeLocks != null && activeLocks.Count >= AIConst.AiLockMaxPerShop)
            return;

        if (!PlayerAI.TryAiLockCard(player, GetOffers(pid), out int lockHeroId))
            return;

        if (!aiShops.TryGetValue(pid, out var offers))
        {
            GameLog.Warn($"AI玩家{pid} 锁卡失败：私有商店不存在");
            return;
        }

        int slot = offers.FindIndex(o => o.cardId == lockHeroId && !o.sold);
        if (slot < 0)
        {
            GameLog.Warn($"AI玩家{pid} 锁卡失败：商店中找不到英雄 {lockHeroId} 的可售卡位");
            return;
        }

        aiLocks[pid] = new List<AiShopLock>
        {
            new AiShopLock { slotIndex = slot, cardId = lockHeroId, lockRound = GameManager.Instance.year }
        };
        GameLog.Debug($"AI玩家{pid} 锁定卡位{slot}(英雄{lockHeroId})，下回合保留，下回合结束后自动解锁");
    }

    // 当前回合有效的锁定记录（上回合锁定、本回合生效）；过期锁定直接清除
    private static List<AiShopLock> GetActiveLocks(int pid)
    {
        if (!aiLocks.TryGetValue(pid, out var locks))
            return null;

        int year = GameManager.Instance.year;
        locks.RemoveAll(l => l.lockRound + 1 != year); // 只锁1回合：过了下回合即失效
        if (locks.Count == 0)
        {
            aiLocks.Remove(pid);
            return null;
        }
        return locks;
    }

    // 生成 AI 私有商店，并保留本回合有效的锁定卡（位置不变）
    private List<ShopOffer> BuildAiOffers(int pid, PlayerInfo player)
    {
        var list = BuildOffers(player.level, SLOT_COUNT, pid);
        var locks = GetActiveLocks(pid);
        if (locks == null)
            return list;

        foreach (var l in locks)
        {
            if (l.slotIndex < 0 || l.slotIndex >= list.Count)
            {
                GameLog.Warn($"AI玩家{pid} 锁定卡位 {l.slotIndex} 超出商店范围，忽略该锁定");
                continue;
            }
            if (!HeroConfig.HasConfig(l.cardId))
            {
                GameLog.Warn($"AI玩家{pid} 锁定卡牌 {l.cardId} 配置不存在，忽略该锁定");
                continue;
            }
            var heroCfg = HeroConfig.GetConfig(l.cardId);
            // 锁定卡在该玩家手里已满级(Lv5)：买入无收益，忽略该锁定，保留本回合新刷的卡
            int lockedExp;
            if (player.cards.TryGetValue(l.cardId, out lockedExp) && HeroSelectionTool.IsHeroCardMaxLevel(lockedExp))
            {
                GameLog.Debug($"AI玩家{pid} 锁定卡{l.cardId}已满级，忽略该锁定");
                continue;
            }
            list[l.slotIndex] = new ShopOffer
            {
                cardId = l.cardId,
                isHero = true,
                price = HeroSelectionTool.GetPrice(heroCfg),
            };
        }
        return list;
    }

    // 花 2 金重掷某玩家自己的全部 5 格（占卜可提供免费刷新次数/刷新费用修正）
    private void RefreshShopFor(int pid)
    {
        var player = GameManager.Instance.GetPlayer(pid);
        if (!DivinationManager.TryPayRefresh(player))
        {
            GameLog.Warn($"刷新商店失败：玩家{pid} 金币与免费刷新次数均不足");
            return;
        }
        if (player.goldText != null)
            player.goldText.text = player.gold.ToString();
        DivinationManager.OnShopRefreshed(player);

        var acting = GetActingPlayer();
        if (acting != null && acting.pid == pid)
        {
            // 福袋：本次刷新按概率保底一张预设卡（随机落在本次刷新的某个未锁定卡位）
            int pityHero = RollRefreshPityCard(player);
            int pitySlot = -1;
            if (pityHero > 0)
            {
                var freeSlots = new List<int>();
                for (int i = 0; i < host.cardViews.Count; i++)
                {
                    if (!host.cardViews[i].isLocked)
                        freeSlots.Add(i);
                }
                if (freeSlots.Count > 0)
                    pitySlot = freeSlots[SysRandom.Range(0, freeSlots.Count)];
            }

            for (int i = 0; i < host.cardViews.Count; i++)
            {
                // 锁定的卡位刷新时保持原卡牌，位置也不变
                if (host.cardViews[i].isLocked)
                    continue;

                int heroId = i == pitySlot ? pityHero : RollOffer(player.level, pid).cardId;
                host.ReplaceCardAt(i, heroId);
                // 新卡位重新登记槽位索引，锁定状态才可存档
                host.cardViews[i].shopSlotIndex = i;
            }
            if (pitySlot >= 0)
                GameLog.Debug($"福袋保底：玩家{pid} 刷新出预设卡 {pityHero}（卡位{pitySlot}）");
        }
        else if (aiShops.ContainsKey(pid))
        {
            aiShops[pid] = BuildAiOffers(pid, player);
            // 福袋：AI 私有商店同样按概率保底一张预设卡
            int pityHero = RollRefreshPityCard(player);
            if (pityHero > 0)
                ApplyAiRefreshPity(pid, pityHero);
        }

        // AI 刷新在后台进行，不播刷新音效
        if (!player.isAI)
            GameManager.Instance.PlaySound("Sounds/page");
    }

    // 福袋：把 AI 私有商店的一个未锁定卡位替换成预设卡（本回合锁定的卡位保持不动）
    private void ApplyAiRefreshPity(int pid, int heroId)
    {
        if (!aiShops.TryGetValue(pid, out var offers) || offers.Count == 0)
            return;

        var locks = GetActiveLocks(pid);
        var freeSlots = new List<int>();
        for (int i = 0; i < offers.Count; i++)
        {
            if (locks != null && locks.Exists(l => l.slotIndex == i))
                continue;
            freeSlots.Add(i);
        }
        if (freeSlots.Count == 0)
            return;

        int slot = freeSlots[SysRandom.Range(0, freeSlots.Count)];
        offers[slot] = new ShopOffer
        {
            cardId = heroId,
            isHero = true,
            price = HeroSelectionTool.GetPrice(HeroConfig.GetConfig(heroId)),
        };
        GameLog.Debug($"福袋保底：玩家{pid} 私有商店卡位{slot} 刷出预设卡 {heroId}");
    }

    // 随机一条英雄报价（按玩家等级品质概率 + 该玩家自己的收藏池）
    private ShopOffer RollOffer(int level, int pid)
    {
        var heroId = host.GetRandomShopHeroIdByLevel(level, pid);
        var price = HeroSelectionTool.GetPrice(HeroConfig.GetConfig(heroId));
        return new ShopOffer
        {
            cardId = heroId,
            isHero = true,
            price = price,
        };
    }

    private List<ShopOffer> BuildOffers(int level, int n, int pid)
    {
        var list = new List<ShopOffer>();
        for (int i = 0; i < n; i++)
            list.Add(RollOffer(level, pid));
        return list;
    }
}
