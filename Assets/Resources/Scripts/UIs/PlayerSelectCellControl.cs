using CommonConfig;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 玩家选择面板中的单个玩家格子：显示头像与名字，点击回传玩家 Id，并由面板控制选中高亮。
/// 由 PlayerSelectPanelControl 从 Resources/Prefabs/UIs/Cells/PlayerSelectCell.prefab 实例化并 Setup。
/// </summary>
public class PlayerSelectCellControl : MonoBehaviour
{
    [SerializeField] private Image bgImg;
    [SerializeField] private Image avatarImg;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private Button button;

    public int PlayerId { get; private set; }

    /// <summary>填充玩家数据并绑定点击回调（selected 为初始选中态）</summary>
    public void Setup(int playerId, bool selected, System.Action<int> onClick)
    {
        PlayerId = playerId;

        if (!PlayerConfig.HasConfig(playerId))
        {
            GameLog.Error($"玩家选择格子 PlayerConfig 不存在 id={playerId}");
        }
        else
        {
            var cfg = PlayerConfig.GetConfig(playerId);

            var sprite = Resources.Load<Sprite>("Textures/" + cfg.Imgpath);
            if (sprite == null)
            {
                // 加载失败保留空图：用深色占位，避免显示成纯白块
                GameLog.Error($"玩家选择格子头像加载失败: Textures/{cfg.Imgpath}");
                avatarImg.color = SysColor.Theme.CellNormalDark;
            }
            else
            {
                avatarImg.sprite = sprite;
            }

            nameText.text = cfg.Name;
        }

        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClick?.Invoke(PlayerId));
        }
        else
        {
            GameLog.Error("玩家选择格子缺少 Button 引用");
        }

        SetSelected(selected);
    }

    /// <summary>设置选中高亮：选中用高亮色，否则恢复普通底色</summary>
    public void SetSelected(bool selected)
    {
        if (bgImg == null)
        {
            GameLog.Error("玩家选择格子缺少背景图引用");
            return;
        }
        bgImg.color = selected ? SysColor.Theme.CellSelected : SysColor.Theme.CellNormal;
    }
}
