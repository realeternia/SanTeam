using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class BattleResultCellControl : MonoBehaviour
{
    private const float SingleFontSize = 36f;
    private const float TeamNameFontSize = 22f;
    private const float TeamMarkFontSize = 24f;
    private const float SingleNameX = 196.2f;
    private const float SingleNameWidth = 140f;
    private const float SingleMarkX = 393.2f;
    private const float SingleMarkWidth = 200f;
    private const float TeamNameX = 250f;
    private const float TeamNameWidth = 160f;
    private const float TeamMarkX = 415f;
    private const float TeamMarkWidth = 160f;

    public TMP_Text playerName;
    public TMP_Text playerMark;
    public TMP_Text playerRank;

    public Image playerIcon;
    public Image playerIcon2;


    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void SetData(PlayerInfo player, int rank, int killMark)
    {
        playerName.fontSize = SingleFontSize;
        playerMark.fontSize = SingleFontSize;
        playerName.rectTransform.anchoredPosition = new Vector2(SingleNameX, playerName.rectTransform.anchoredPosition.y);
        playerName.rectTransform.sizeDelta = new Vector2(SingleNameWidth, playerName.rectTransform.sizeDelta.y);
        playerMark.rectTransform.anchoredPosition = new Vector2(SingleMarkX, playerMark.rectTransform.anchoredPosition.y);
        playerMark.rectTransform.sizeDelta = new Vector2(SingleMarkWidth, playerMark.rectTransform.sizeDelta.y);
        playerName.text = player.playerNameText.text;

        playerRank.text = rank.ToString(); // 按生命值(mark)由高到低排序的名次
        // mark 现为生命值：失败扣血后直接显示剩余生命，本回合扣血量用红色标注（生命≤0 表示已淘汰）
        playerMark.text = player.lastDamage > 0
            ? $"HP <color=white>{player.mark}</color> <color=red>(-{player.lastDamage})</color>"
            : $"HP <color=white>{player.mark}</color>";


        playerIcon.sprite = player.playerImage.sprite;
        if (playerIcon2 != null)
            playerIcon2.gameObject.SetActive(false);
    }

    /// <summary>团队模式：一个小队一行，显示两名队员头像与双方生命值/合计扣血</summary>
    public void SetTeamData(List<PlayerInfo> members, int rank, int killMark)
    {
        if (members == null || members.Count == 0)
        {
            GameLog.Error("BattleResultCellControl.SetTeamData: 队伍成员为空");
            return;
        }
        if (members.Count == 1)
        {
            SetData(members[0], rank, killMark);
            return;
        }

        PlayerInfo first = members[0];
        PlayerInfo second = members[1];
        playerName.fontSize = TeamNameFontSize;
        playerMark.fontSize = TeamMarkFontSize;
        playerName.rectTransform.anchoredPosition = new Vector2(TeamNameX, playerName.rectTransform.anchoredPosition.y);
        playerName.rectTransform.sizeDelta = new Vector2(TeamNameWidth, playerName.rectTransform.sizeDelta.y);
        playerMark.rectTransform.anchoredPosition = new Vector2(TeamMarkX, playerMark.rectTransform.anchoredPosition.y);
        playerMark.rectTransform.sizeDelta = new Vector2(TeamMarkWidth, playerMark.rectTransform.sizeDelta.y);
        playerName.text = first.playerName + "/" + second.playerName;
        playerRank.text = rank.ToString();

        // 团队均值扣血下两名队员生命值恒定相等，只显示一份 HP
        int hp = first.mark;
        int damage = Mathf.Max(first.lastDamage, second.lastDamage);
        playerMark.text = damage > 0
            ? $"HP <color=white>{hp}</color> <color=red>(-{damage})</color>"
            : $"HP <color=white>{hp}</color>";

        playerIcon.sprite = LoadPlayerSprite(first);
        if (playerIcon2 == null)
        {
            GameLog.Error("BattleResultCellControl.SetTeamData: 预制体缺少 playerIcon2，无法显示队伍第二个头像");
        }
        else
        {
            playerIcon2.sprite = LoadPlayerSprite(second);
            playerIcon2.gameObject.SetActive(true);
        }
    }

    private static Sprite LoadPlayerSprite(PlayerInfo player)
    {
        if (player == null || player.playerConfig == null)
            return null;
        Sprite sprite = Resources.Load<Sprite>(player.imgPath);
        if (sprite == null && player.playerImage != null)
            sprite = player.playerImage.sprite;
        if (sprite == null)
            GameLog.Warn("BattleResultCellControl: 玩家头像加载失败 pid=" + player.pid);
        return sprite;
    }
}
