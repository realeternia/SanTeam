using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 共享轮换商店（原商店逻辑搬迁）：8 名玩家共用一份商店，按积分低→高轮流买卡，
/// 可“跳过”，卡牌有售出倒计时与相邻刷新。
/// </summary>
public class SharedShopMode : ShopMode
{
    public override ShopModeType Type => ShopModeType.Shared;

    // 共享商店回合状态
    private bool[] playerPassed = new bool[GameConst.PlayerCount]; // 记录每个玩家是否pass过（下标=pid）
    private int passedPlayers = 0;             // 记录pass的玩家数量
    private int round = 10000;                 // 回合序号（配合 host.TurnOrder 取当前玩家）

    public override void Begin()
    {
        host.ClearCards();
        // 共享商店不支持锁定：只隐藏锁定按钮。人类私有卡位的锁定记录必须保留，
        // 否则独立买卡回合锁定的卡会在本共享回合被清掉，下次独立商店就找不回来了
        host.SetLockMode(false);

        // 全部玩家都已淘汰：没有可轮转的玩家，直接结束本商店阶段
        if (host.TurnOrder == null || host.TurnOrder.Length == 0)
        {
            GameLog.Error("共享商店：无存活玩家，直接结束商店阶段");
            host.RequestEnd();
            return;
        }

        // 进入商店第一个 round：生成共享板走第一个玩家（生命值最低者）的 like 判断
        int firstPid = host.TurnOrder[0];
        List<int> heroIds = new List<int>();
        int TOTAL_HERO_CARDS = 15;
        // 先尽量出不同英雄：卡池中某品质（第一回合恒为品质1）可售英雄可能不足15张，
        // 命中重复卡会原地打转，故用 while + 尝试上限，凑不满不重复的部分再允许重复补满（刷新逻辑本就不限制重复）。
        int maxAttempts = TOTAL_HERO_CARDS * 20;
        int attempt = 0;
        while (heroIds.Count < TOTAL_HERO_CARDS && attempt < maxAttempts)
        {
            attempt++;
            var heroId = host.GetRandomShopHeroId(firstPid);
            if (heroId == 0)
                break; // 卡池为空，无法再生成，跳出避免死循环
            if (heroIds.Contains(heroId))
                continue; // 重复卡：先重新抽取，优先保证开局牌面不重复
            heroIds.Add(heroId);
        }
        // 可售英雄不足15张：允许重复出卡补满牌面（与刷新规则一致）
        while (heroIds.Count < TOTAL_HERO_CARDS)
        {
            var heroId = host.GetRandomShopHeroId(firstPid);
            if (heroId == 0)
                break;
            heroIds.Add(heroId);
        }

        for (int i = 0; i < heroIds.Count; i++)
            host.cardViews.Add(host.CreateCardView(heroIds[i]));

        host.LayoutCards(host.cardViews, 5, 5);
        host.passBtn.gameObject.SetActive(true);
        host.SetPassButtonLabel("跳过");

        // 重置所有玩家的pass状态
        for (int i = 0; i < playerPassed.Length; i++)
            playerPassed[i] = false;
        passedPlayers = 0;

        // 每轮固定从积分最低的玩家开始（TurnOrder 已按 mark 从低到高排序）
        round = 0;

        ShowTurnPlayer(GameManager.Instance.GetPlayer(GetTurnPid()));
    }

    public override PlayerInfo GetActingPlayer()
    {
        return GameManager.Instance.GetPlayer(GetTurnPid());
    }

    public override List<ShopOffer> GetOffers(int pid)
    {
        var list = new List<ShopOffer>();
        foreach (var v in host.cardViews)
        {
            if (!v.isSold)
                list.Add(v.ToOffer());
        }
        return list;
    }

    public override void OnBought(ShopOffer offer, PlayerInfo player)
    {
        if (offer != null && offer.view != null)
            OnCardSelected(offer.view, player != null ? player.pid : GetTurnPid());
    }

    public override void OnHumanBought(PlayerInfo player, ShopOffer offer)
    {
        AfterAct();
    }

    public override void OnHumanPass()
    {
        var nowPlayer = GetActingPlayer();
        if (nowPlayer == null || nowPlayer.isAI)
            return;
        if (playerPassed[nowPlayer.pid])
            return;

        host.passBtn.gameObject.SetActive(false);
        playerPassed[nowPlayer.pid] = true;
        passedPlayers++;
        nowPlayer.SetRoundOver(true);

        AfterAct();
    }

    // 玩家支付2gold立刻刷新6张牌，可多次进行，不结束自己的回合
    public override void OnHumanRefresh()
    {
        var nowPlayer = GetActingPlayer();
        if (nowPlayer == null || nowPlayer.isAI)
            return;
        if (playerPassed[nowPlayer.pid])
        {
            SystemTip.Show("你已跳过本回合，无法刷新");
            return;
        }
        if (!DivinationManager.CanRefresh(nowPlayer))
        {
            SystemTip.Show($"金币不足，刷新需要{DivinationManager.GetRefreshCost(nowPlayer)}金币");
            return;
        }

        RefreshSharedBoard(nowPlayer);
    }

    // 花 2 金刷新共享店：从未售出卡中随机取 6 张重出（不足 6 张则全刷）。人类按钮与 AI 刷新共用。
    private void RefreshSharedBoard(PlayerInfo payer)
    {
        if (!DivinationManager.TryPayRefresh(payer))
        {
            GameLog.Warn($"刷新共享商店失败：玩家{payer.pid} 金币与免费刷新次数均不足");
            return;
        }
        if (payer.goldText != null)
            payer.goldText.text = payer.gold.ToString();
        DivinationManager.OnShopRefreshed(payer);

        // 从未售出的卡牌中随机选取6张进行刷新（不足6张则全部刷新）
        var unsoldCards = host.cardViews.FindAll(x => !x.isSold);
        for (int i = 0; i < unsoldCards.Count; i++)
        {
            int j = SysRandom.Range(i, unsoldCards.Count);
            var tmp = unsoldCards[i];
            unsoldCards[i] = unsoldCards[j];
            unsoldCards[j] = tmp;
        }

        int refreshCount = Math.Min(6, unsoldCards.Count);
        var refreshedIndices = new List<int>();
        for (int i = 0; i < refreshCount; i++)
        {
            int index = host.cardViews.IndexOf(unsoldCards[i]);
            if (index < 0)
                continue;
            RefreshCard(unsoldCards[i], payer.pid);
            refreshedIndices.Add(index);
        }

        // 福袋：本次刷新按概率保底一张预设卡（随机替换本次刷新到的其中一张）
        int pityHero = RollRefreshPityCard(payer);
        if (pityHero > 0 && refreshedIndices.Count > 0)
        {
            int slot = refreshedIndices[SysRandom.Range(0, refreshedIndices.Count)];
            host.ReplaceCardAt(slot, pityHero);
            GameLog.Debug($"福袋保底：玩家{payer.pid} 刷新出预设卡 {pityHero}（卡位{slot}）");
        }

        // AI 刷新默认后台结算不播音效；需要给人类展示 AI 选牌过程时正常播放
        if (!payer.isAI || CardShopManager.AiPresentationVisible)
            GameManager.Instance.PlaySound("Sounds/page");
    }

    public override IEnumerator Drive()
    {
        yield return new WaitForSeconds(.7f);
        host.IsShopEnd = false;
        while (!host.IsShopEnd)
        {
            // 有商店以外的面板打开（背包/排行/查看玩家等）时暂停AI选牌，等玩家关闭面板再继续
            if (IsPanelBlocked())
            {
                yield return new WaitForSeconds(0.2f);
                continue;
            }

            int currentPlayerId = GetTurnPid();
            var playerInfo = GameManager.Instance.GetPlayer(currentPlayerId);

            // AI 回合同样要有选牌过程：切到 AI 头像/卡组、逐张购买/刷新，不能后台瞬间结算。
            // AI 购买的面板刷新、金币音效、飞卡动画随之开启（人类购买本来就会表现）
            CardShopManager.AiPresentationVisible = playerInfo != null && playerInfo.isAI;
            // 托管状态可能在本回合等待期间被切换：及时同步“结束”按钮显隐
            if (playerInfo != null)
                host.passBtn.gameObject.SetActive(!playerInfo.isAI && !playerPassed[currentPlayerId]);

            yield return new WaitForSeconds(SysRandom.Range(0.3f, 0.5f));

            // 如果当前玩家已经pass，则直接进入下一回合
            if (playerPassed[currentPlayerId])
            {
                NextTurn();
                continue;
            }

            if (playerInfo.isAI)
            {
                var offers = GetOffers(currentPlayerId);
                var result = PlayerAI.AiCheckBuyCard(playerInfo, offers);

                // 买不动时：当前无可用卡（或"钱多"）且付得起刷新费就继续刷新共享店再重估；
                // 否则留钱到下回合。迭代上限按金币推算，仅作防死循环保护；
                // 剩余卡全部售出时刷新无意义（RefreshSharedBoard 只刷未售出卡），直接停止
                int guard = playerInfo.gold / CardShopManager.RefreshGoldCost + DivinationManager.GetFreeRefreshCount(playerInfo) + 10;
                while (!result && guard-- > 0
                       && PlayerAI.ShouldAiRefresh(playerInfo, offers)
                       && host.cardViews.Exists(v => !v.isSold))
                {
                    RefreshSharedBoard(playerInfo);
                    offers = GetOffers(currentPlayerId);
                    result = PlayerAI.AiCheckBuyCard(playerInfo, offers);
                }

                if (!result)
                {
                    // AI玩家放弃购买
                    playerPassed[currentPlayerId] = true;
                    passedPlayers++;
                    playerInfo.SetRoundOver(true);
                }
            }

            // 等待（不阻塞主线程），让玩家看清这一步 AI 的选牌结果
            yield return new WaitForSeconds(SysRandom.Range(0.5f, 0.8f));

            if (playerInfo.isAI)
                AfterAct();
        }

        // 商店阶段结束：恢复 AI 后台结算的默认表现
        CardShopManager.AiPresentationVisible = false;
    }

    // 切换回合界面：人类和 AI 回合都要切换头像高亮与卡组，让玩家看到 AI 的选牌过程
    private void ShowTurnPlayer(PlayerInfo turnPlayer)
    {
        if (turnPlayer == null)
            return;

        host.passBtn.gameObject.SetActive(!turnPlayer.isAI);
        GameManager.Instance.OnPlayerTurn(turnPlayer.pid);
        host.mySelect.UpdateCards(turnPlayer);
        // 只有轮换到玩家控制的玩家才切卡面提示；AI 回合维持上一个玩家控制的玩家的判定
        if (!turnPlayer.isAI)
            host.RefreshCardEffects(turnPlayer);
    }

    // 当前回合序号对应的玩家pid（回合顺序按生命值低到高，仅包含存活玩家）
    private int GetTurnPid()
    {
        if (host.TurnOrder == null || host.TurnOrder.Length == 0)
            return -1;
        return host.TurnOrder[round % host.TurnOrder.Length];
    }

    private void NextTurn()
    {
        GameLog.Debug("NextTurn");
        // 最多绕一圈：找下一个还没pass的展示组成员；全部pass过则由 AfterAct 结束本阶段
        for (int i = 0; i < host.TurnOrder.Length; i++)
        {
            round++;
            var pid = GetTurnPid();
            if (pid >= 0 && pid < playerPassed.Length && !playerPassed[pid])
            {
                ShowTurnPlayer(GameManager.Instance.GetPlayer(pid));
                return;
            }
        }
    }

    private void AfterAct()
    {
        NextTurn();

        // 只有一轮选牌：所有存活玩家都跳过时，选牌阶段结束进入战斗
        if (passedPlayers >= host.TurnOrder.Length)
            host.RequestEnd();
    }

    // 玩家选中（购买）一张卡：该卡保持售出状态并设置售出倒计时；相邻卡 round-1，归0立即刷新；每次有其他卡售出，所有已售出卡的倒计时-1，归0刷新
    private void OnCardSelected(CardViewControl ctr, int pid)
    {
        // 需要刷新（roundLeft归0）的卡先收集，遍历结束后再统一刷新，避免遍历中修改cardViews
        var toRefresh = new List<CardViewControl>();

        // 相邻未售出卡 round-1，归0立即刷新
        foreach (var adj in GetAdjacentCards(ctr))
        {
            if (adj.isSold)
                continue;
            adj.roundLeft--;
            if (adj.roundLeft <= 0)
                toRefresh.Add(adj);
            else
                adj.UpdateRoundLeft();
        }

        // 刚售出的卡设置售出倒计时
        ctr.roundLeft = CardShopManager.SOLD_REMAIN_ROUNDS;
        ctr.UpdateRoundLeft();

        // 每次有其他卡售出，所有已售出卡的倒计时-1，归0刷新
        foreach (var card in host.cardViews)
        {
            if (!card.isSold || card == ctr)
                continue;
            card.roundLeft--;
            if (card.roundLeft <= 0)
                toRefresh.Add(card);
            else
                card.UpdateRoundLeft();
        }

        foreach (var card in toRefresh)
            RefreshCard(card, pid);
    }

    // 刷新卡位：重新加载prefab生成一张随机新卡（防止复用旧对象导致样式/尺寸残留）；按 pid 使用该玩家自己的 like 判断
    private void RefreshCard(CardViewControl ctr, int pid)
    {
        int index = host.cardViews.IndexOf(ctr);
        if (index < 0)
            return;

        if (!ctr.isHeroCard)
        {
            // 物品仅掉落获得，不参与商店，刷新后不补物品卡
            return;
        }

        // 按当前品质概率随机刷新，允许重复；每张卡有 LikeCardRefreshRate 概率替换为收藏卡
        var heroId = host.GetRandomShopHeroId(pid);
        host.ReplaceCardAt(index, heroId);
    }

    // 获取一张卡的相邻卡：英雄卡在3列网格中算上下左右
    private List<CardViewControl> GetAdjacentCards(CardViewControl ctr)
    {
        var result = new List<CardViewControl>();
        int index = host.cardViews.IndexOf(ctr);
        if (index < 0)
            return result;

        if (ctr.isHeroCard)
        {
            const int CARDS_PER_ROW = 3;
            int row = index / CARDS_PER_ROW;
            int col = index % CARDS_PER_ROW;
            TryAddAdjacent(result, row - 1, col);
            TryAddAdjacent(result, row + 1, col);
            TryAddAdjacent(result, row, col - 1);
            TryAddAdjacent(result, row, col + 1);
        }
        else
        {
            if (index - 1 >= 0 && !host.cardViews[index - 1].isHeroCard)
                result.Add(host.cardViews[index - 1]);
            if (index + 1 < host.cardViews.Count && !host.cardViews[index + 1].isHeroCard)
                result.Add(host.cardViews[index + 1]);
        }
        return result;
    }

    private void TryAddAdjacent(List<CardViewControl> result, int row, int col)
    {
        if (row < 0 || col < 0 || row > 4 || col > 2)
            return;
        int i = row * 3 + col;
        if (i < host.cardViews.Count && host.cardViews[i].isHeroCard)
            result.Add(host.cardViews[i]);
    }
}
