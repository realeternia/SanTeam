using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CommonConfig;

public class RankPlayerCellInfo : MonoBehaviour
{
    private const float SingleAvatarX = 106f;
    private const float SingleAvatarSize = 72f;
    private const float TeamAvatar1X = 78f;
    private const float TeamAvatar2X = 138f;
    private const float TeamAvatarSize = 56f;
    private const float AvatarY = -40.4f;
    private const float SingleNameFontSize = 40f;
    private const float TeamNameFontSize = 22f;

    private const int PvpResultNone = -1;
    private const int PvpResultLose = 0;
    private const int PvpResultWin = 1;
    private const int PvpResultMixed = 2;

    // 最近 PvP 战绩图标布局：从名字右侧开始，逐个向右排列
    private const float ResultStartX = 770f;
    private const float ResultStepX = 42f;
    private const float ResultIconSize = 36f;
    private const float ResultY = -39f;

    public Image playerImg;
    public Image playerImg2;
    public TMP_Text playerName;
    public TMP_Text goldText;
    public TMP_Text powerText;
    public TMP_Text lifeText;
    public TMP_Text winRateText;

    public int playerId;
    public int gold;
    public int power;
    public int life;
    public int winRatePercent;

    private static Sprite winIcon;
    private static Sprite loseIcon;
    private static Sprite mixedIcon;
    private Image[] resultIcons;

    // Start is called before the first frame update
    void Start()
    {
        playerName.raycastTarget = false;
        goldText.raycastTarget = false;
        powerText.raycastTarget = false;
        lifeText.raycastTarget = false;
        winRateText.raycastTarget = false;
        if (playerImg2 != null)
            playerImg2.raycastTarget = false;
    }

    public void Init(PlayerInfo playerInfo)
    {
        // 设置英雄信息
        playerImg.sprite = LoadPlayerSprite(playerInfo);
        playerName.fontSize = SingleNameFontSize;
        playerName.text = playerInfo.playerConfig.Name;
        playerId = playerInfo.playerId;

        SetAvatarLayout(false);
        if (playerImg2 != null)
            playerImg2.gameObject.SetActive(false);

        gold = playerInfo.gold;
        power = playerInfo.lastFightMark;
        life = playerInfo.mark;
        winRatePercent = playerInfo.GetPvpWinRatePercent();

        goldText.text = gold.ToString();
        powerText.text = power.ToString();
        lifeText.text = life.ToString();
        winRateText.text = winRatePercent + "%";

        RefreshRecentResults(playerInfo.recentBattleResults);
    }

    /// <summary>团队模式：一个小队一行，显示两名队员头像、合计数据与合并后的最近战绩</summary>
    public void InitTeam(List<PlayerInfo> members)
    {
        if (members == null || members.Count == 0)
        {
            GameLog.Error("RankPlayerCellInfo.InitTeam: 队伍成员为空");
            return;
        }
        if (members.Count == 1)
        {
            Init(members[0]);
            return;
        }

        PlayerInfo first = members[0];
        PlayerInfo second = members[1];
        playerImg.sprite = LoadPlayerSprite(first);
        if (playerImg2 == null)
        {
            GameLog.Error("RankPlayerCellInfo.InitTeam: 预制体缺少 playerImg2，无法显示队伍第二个头像");
        }
        else
        {
            playerImg2.sprite = LoadPlayerSprite(second);
            playerImg2.gameObject.SetActive(true);
        }
        SetAvatarLayout(true);

        playerName.fontSize = TeamNameFontSize;
        playerName.text = first.playerConfig.Name + "/" + second.playerConfig.Name;
        playerId = first.playerId;

        gold = first.gold + second.gold;
        power = first.lastFightMark + second.lastFightMark;
        life = first.mark + second.mark;
        int wins = first.pvpWinCount + second.pvpWinCount;
        int loses = first.pvpLoseCount + second.pvpLoseCount;
        winRatePercent = wins + loses > 0 ? Mathf.RoundToInt(wins * 100f / (wins + loses)) : 0;

        goldText.text = gold.ToString();
        powerText.text = power.ToString();
        lifeText.text = life.ToString();
        winRateText.text = winRatePercent + "%";

        RefreshRecentResults(CombineRecentResults(members));
    }

    private void SetAvatarLayout(bool teamLayout)
    {
        SetAvatarRect(playerImg, teamLayout ? TeamAvatar1X : SingleAvatarX, teamLayout ? TeamAvatarSize : SingleAvatarSize);
        if (playerImg2 != null)
            SetAvatarRect(playerImg2, TeamAvatar2X, TeamAvatarSize);
    }

    private static void SetAvatarRect(Image image, float x, float size)
    {
        if (image == null)
            return;
        RectTransform rt = image.rectTransform;
        rt.anchoredPosition = new Vector2(x, AvatarY);
        rt.sizeDelta = new Vector2(size, size);
    }

    private static Sprite LoadPlayerSprite(PlayerInfo playerInfo)
    {
        if (playerInfo == null || playerInfo.playerConfig == null)
            return null;
        Sprite sprite = Resources.Load<Sprite>(playerInfo.imgPath);
        if (sprite == null && playerInfo.playerImage != null)
            sprite = playerInfo.playerImage.sprite;
        if (sprite == null)
            GameLog.Warn("RankPlayerCellInfo: 玩家头像加载失败 pid=" + playerInfo.pid);
        return sprite;
    }

    // 队伍最近战绩：同一场次两人都胜=胜，都负=负，一胜一负=黄横（混合）
    private static int[] CombineRecentResults(List<PlayerInfo> members)
    {
        int count = GameConst.PvpRecentCount;
        int[] combined = new int[count];
        for (int i = 0; i < count; i++)
            combined[i] = PvpResultNone;

        for (int i = 0; i < count; i++)
        {
            bool any = false;
            bool hasWin = false;
            bool hasLose = false;
            for (int m = 0; m < members.Count; m++)
            {
                PlayerInfo member = members[m];
                if (member == null || member.recentBattleResults == null || i >= member.recentBattleResults.Length)
                    continue;
                int result = member.recentBattleResults[i];
                if (result < 0)
                    continue;
                any = true;
                if (result == PvpResultWin)
                    hasWin = true;
                else
                    hasLose = true;
            }
            if (!any)
                combined[i] = PvpResultNone;
            else if (hasWin && hasLose)
                combined[i] = PvpResultMixed;
            else if (hasWin)
                combined[i] = PvpResultWin;
            else
                combined[i] = PvpResultLose;
        }
        return combined;
    }

    // 最近 PvP 战绩：1=胜（绿圈） 0=负（红叉） 2=一胜一负（黄横） -1=无记录（隐藏）
    private void RefreshRecentResults(int[] results)
    {
        EnsureResultIcons();

        if (winIcon == null)
            winIcon = LoadSystemIcon("pvpwin");
        if (loseIcon == null)
            loseIcon = LoadSystemIcon("pvplose");
        if (mixedIcon == null)
            mixedIcon = LoadSystemIcon("pvpmix");

        for (int i = 0; i < resultIcons.Length; i++)
        {
            int result = (results != null && i < results.Length) ? results[i] : PvpResultNone;
            Image icon = resultIcons[i];

            if (result == PvpResultWin && winIcon != null)
            {
                icon.sprite = winIcon;
                icon.gameObject.SetActive(true);
            }
            else if (result == PvpResultLose && loseIcon != null)
            {
                icon.sprite = loseIcon;
                icon.gameObject.SetActive(true);
            }
            else if (result == PvpResultMixed && mixedIcon != null)
            {
                icon.sprite = mixedIcon;
                icon.gameObject.SetActive(true);
            }
            else
            {
                icon.gameObject.SetActive(false);
            }
        }
    }

    // 单元格第一次绑定时创建 10 个战绩图标槽位（循环列表复用后不再重复创建）
    private void EnsureResultIcons()
    {
        if (resultIcons != null)
            return;

        resultIcons = new Image[GameConst.PvpRecentCount];
        for (int i = 0; i < resultIcons.Length; i++)
        {
            var go = new GameObject("PvpResult_" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(ResultStartX + i * ResultStepX, ResultY);
            rt.sizeDelta = new Vector2(ResultIconSize, ResultIconSize);

            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            resultIcons[i] = img;
        }
    }

    // 通过 SystemAttrConfig 的 name 找到图标文件名，再统一走 IconLoader 加载
    private static Sprite LoadSystemIcon(string name)
    {
        SystemAttrConfig cfg = SystemAttrConfig.GetConfigByname(name);
        if (cfg == null || string.IsNullOrEmpty(cfg.Icon))
        {
            GameLog.Error("RankPlayerCellInfo LoadSystemIcon: SystemAttrConfig 缺少图标 name=" + name);
            return null;
        }
        return IconLoader.LoadSprite(cfg.Icon);
    }

    // Update is called once per frame
    void Update()
    {

    }
}
