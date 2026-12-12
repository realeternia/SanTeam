using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CommonConfig;

// 游戏结算面板：显示本局最终名次（人类出局后由后台模拟定出）与人类玩家全部上阵武将头像，点关闭直接退出游戏
public class GameResultPanelManager : MonoBehaviour
{
    public TMP_Text resultTxt;
    public GameObject heroIcons;
    public Button closeBtn;

    private const float HeroIconSize = 90f; // 武将头像尺寸
    private const float HeroIconSpacing = 100f; // 武将头像横向间距

    void Start()
    {
        closeBtn.onClick.AddListener(() =>
        {
            GameManager.Instance.PlaySound("Sounds/click");
            // 本局存档已在游戏结束时删除（不能继续玩），这里只退出游戏
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        });
    }

    public void OnShow()
    {
        // 结算面板切到游戏开始 BGM
        BGMPlayer.Instance.PlaySound("BGMs/start");
        AwardStudentTechPoints();
        ShowRankText();
        ShowHeroIcons();
    }

    // 场外科技点：按本局名次发放（每局仅一次，重复打开结算面板不重复发）
    private void AwardStudentTechPoints()
    {
        if (GameManager.Instance == null || GameManager.Instance.studentRunRewardGranted)
            return;
        GameManager.Instance.studentRunRewardGranted = true;

        // 场外科技点/战绩按席位归属的存档玩家账号发放（同一账号本局只发一次）
        var rewardedAccounts = new HashSet<int>();
        foreach (var player in GameManager.Instance.players)
        {
            if (player == null || player.playerConfig == null || player.playerConfig.SavePlayerId <= 0)
                continue;

            int accountId = player.playerConfig.SavePlayerId;
            if (!rewardedAccounts.Add(accountId))
                continue;

            // 名次优先取游戏结束时的最终名次（后台模拟得出）；缺省时按当前存活玩家数推算
            int rank;
            if (!GameManager.Instance.finalRanks.TryGetValue(player.pid, out rank) || rank <= 0)
            {
                int aliveOthers = 0;
                foreach (var other in GameManager.Instance.players)
                {
                    if (other != null && other != player && !other.isEliminated)
                        aliveOthers++;
                }
                rank = aliveOthers + 1;
            }
            int points = StudentManager.AwardRunPoints(accountId, rank);
            StudentManager.RecordRunResult(accountId, rank);
            GameLog.Info($"场外结算：账号{accountId} 本局第{rank}名，获得科技点{points}");
        }
    }

    public void OnHide()
    {
    }

    // 名次优先取游戏结束时的最终名次（后台模拟得出）；缺省时按当前存活玩家数+1
    private void ShowRankText()
    {
        int rank;
        if (!GameManager.Instance.finalRanks.TryGetValue(0, out rank) || rank <= 0)
        {
            int aliveOthers = 0;
            foreach (var player in GameManager.Instance.players)
            {
                if (player != null && player.pid != 0 && !player.isEliminated)
                    aliveOthers++;
            }
            rank = aliveOthers + 1;
        }
        resultTxt.text = $"第{rank}名";
    }

    // 横向铺开人类玩家所有上阵武将的头像
    private void ShowHeroIcons()
    {
        foreach (Transform child in heroIcons.transform)
            Destroy(child.gameObject);

        var heros = GameManager.Instance.GetPlayer(0)
            .GetBattleCardList()
            .Where(x => x != null)
            .ToList();
        if (heros.Count == 0)
        {
            GameLog.Warn("游戏结算：人类玩家没有上阵武将，头像列表为空");
            return;
        }

        for (int i = 0; i < heros.Count; i++)
        {
            var heroCfg = HeroConfig.GetConfig(heros[i].Item1);
            if (heroCfg == null)
            {
                GameLog.Error($"游戏结算：武将配置不存在 id={heros[i].Item1}");
                continue;
            }
            var sprite = Resources.Load<Sprite>("Textures/Skins/" + heroCfg.Icon);
            if (sprite == null)
                GameLog.Warn($"游戏结算：武将{heroCfg.Name}(id{heroCfg.Id})头像加载失败: Textures/Skins/{heroCfg.Icon}");

            var go = new GameObject(heroCfg.Name, typeof(RectTransform), typeof(Image));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(heroIcons.transform, false);
            rect.sizeDelta = new Vector2(HeroIconSize, HeroIconSize);
            rect.anchoredPosition = new Vector2((i - (heros.Count - 1) * 0.5f) * HeroIconSpacing, 0f);

            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }
    }
}
