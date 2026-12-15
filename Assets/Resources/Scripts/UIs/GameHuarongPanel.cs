using System;
using System.Collections.Generic;
using CommonConfig;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 华容道小游戏全屏面板：4x5 棋盘，拖动武将方块，让 2x2 的曹操到达底部出口。
/// 静态布局来自 Resources/Prefabs/UIs/GameHuarongPanel.prefab（可在 Inspector 调整），
/// 关卡题库来自 GameHuarongConfig，拼块按关卡配置运行时创建；木质底图沿用七巧板的 gamewood。
/// </summary>
public class GameHuarongPanel : MonoBehaviour
{
    /// <summary>棋盘列数</summary>
    private const int BoardCols = 4;
    /// <summary>棋盘行数</summary>
    private const int BoardRows = 5;

    private const int TypeBig = 0;
    private const int TypeHorizontal = 1;
    private const int TypeVertical = 2;
    private const int TypeSmall = 3;

    /// <summary>全屏面板预制体路径（Resources 下）</summary>
    private const string PrefabPath = "Prefabs/UIs/GameHuarongPanel";
    /// <summary>木纹底图路径（Resources 下）</summary>
    private const string WoodTexturePath = "Textures/gamewood";

    private static GameHuarongPanel instance;

    private Action onClosed;
    private bool buttonsBound;

    private class Block
    {
        public int type;
        public int col;
        public int row;
        public int heroId;
    }

    private class Level
    {
        public GameHuarongConfig cfg;
        public Block[] blocks;
    }

    [SerializeField] private RectTransform boardRect;
    [SerializeField] private RectTransform goalRect;
    [SerializeField] private RectTransform pieceLayer;
    [SerializeField] private HuarongPieceView pieceTemplate;
    [SerializeField] private TMP_Text progressText;
    [SerializeField] private TMP_Text levelNameText;
    [SerializeField] private TMP_Text moveText;
    [SerializeField] private TMP_Text tipText;
    [SerializeField] private Button closeBtn;
    [SerializeField] private Button levelSelectBtn;
    [SerializeField] private Button resetBtn;
    [SerializeField] private TMP_Text resetLabel;
    [SerializeField] private Button gmNextBtn;

    private readonly List<Level> levels = new List<Level>();
    private readonly List<HuarongPieceView> pieces = new List<HuarongPieceView>();
    private int levelIndex;
    private Level currentLevel;
    private int moveCount;
    private bool solved;
    private float cellSize;
    private Vector2 boardCenter;
    private Sprite woodSprite;

    /// <summary>打开华容道全屏面板。parent 为所在面板根节点；onClosed 在关闭时回调。</summary>
    public static void Show(Transform parent, Action onClosed)
    {
        if (parent == null)
        {
            GameLog.Error("GameHuarongPanel.Show: parent 为空，无法打开华容道");
            return;
        }
        if (instance != null)
        {
            instance.onClosed = onClosed;
            instance.transform.SetAsLastSibling();
            return;
        }

        var prefab = Resources.Load<GameObject>(PrefabPath);
        if (prefab == null)
        {
            GameLog.Error("GameHuarongPanel.Show: 预制体加载失败 " + PrefabPath);
            return;
        }

        var go = Instantiate(prefab, parent, false);
        var comp = go.GetComponent<GameHuarongPanel>();
        if (comp == null)
        {
            GameLog.Error("GameHuarongPanel.Show: 预制体缺少 GameHuarongPanel 组件");
            Destroy(go);
            return;
        }

        instance = comp;
        comp.onClosed = onClosed;
        comp.transform.SetAsLastSibling();
        comp.Initialize();
    }

    /// <summary>关闭当前华容道面板（如果存在）。</summary>
    public static void Close()
    {
        if (instance != null)
            instance.CloseSelf();
    }

    private void Initialize()
    {
        if (boardRect == null || pieceLayer == null || pieceTemplate == null)
        {
            GameLog.Error("GameHuarongPanel.Initialize: 预制体缺少必要控件（boardRect/pieceLayer/pieceTemplate）");
            return;
        }

        boardCenter = boardRect.anchoredPosition;
        cellSize = Mathf.Min(boardRect.rect.width / BoardCols, boardRect.rect.height / BoardRows);
        if (cellSize <= 0f)
        {
            GameLog.Error("GameHuarongPanel.Initialize: 棋盘尺寸无效");
            return;
        }

        woodSprite = Resources.Load<Sprite>(WoodTexturePath);
        if (woodSprite == null)
            GameLog.Error("GameHuarongPanel.Initialize: 木纹底图加载失败 " + WoodTexturePath);

        BindButtons();
        BuildLevels();
        StartLevel(0);
    }

    private void BindButtons()
    {
        if (buttonsBound)
            return;
        buttonsBound = true;
        if (closeBtn != null) closeBtn.onClick.AddListener(CloseSelf);
        if (resetBtn != null) resetBtn.onClick.AddListener(OnResetOrNext);
        if (levelSelectBtn != null) levelSelectBtn.onClick.AddListener(OpenLevelSelect);
        if (gmNextBtn != null)
        {
            gmNextBtn.gameObject.SetActive(Debug.isDebugBuild);
            gmNextBtn.onClick.AddListener(OnGmNext);
        }
    }

    /// <summary>呼出通用选关面板：列出全部关卡、难度与通关状态，选中后切关。</summary>
    private void OpenLevelSelect()
    {
        if (levels.Count == 0)
            return;

        var items = new System.Collections.Generic.List<MinigameLevelSelectPanel.LevelItem>(levels.Count);
        for (int i = 0; i < levels.Count; i++)
        {
            var cfg = levels[i].cfg;
            items.Add(new MinigameLevelSelectPanel.LevelItem
            {
                name = cfg.Name,
                difficulty = cfg.Difficulty,
                cleared = StudentManager.IsHuarongCleared(cfg.Id)
            });
        }
        var parent = transform.parent != null ? transform.parent : transform;
        MinigameLevelSelectPanel.Show(parent, "选择华容道关卡", items, levelIndex, StartLevel);
    }

    /// <summary>GM：仅调试构建可用，直接切到下一关</summary>
    private void OnGmNext()
    {
        StartLevel(levelIndex + 1);
    }

    private void CloseSelf()
    {
        if (onClosed != null)
            onClosed();
        if (instance == this)
            instance = null;
        Destroy(gameObject);
    }

    private void ResetLevel()
    {
        StartLevel(levelIndex);
    }

    /// <summary>重来按钮：本关未通过时重开本关，已通过时进入下一关。</summary>
    private void OnResetOrNext()
    {
        if (solved)
            StartLevel(levelIndex + 1);
        else
            ResetLevel();
    }

    /// <summary>刷新重来按钮：未通过为“重来”常态色，已通过为“下一关”明亮绿色。</summary>
    private void RefreshResetButton(bool levelSolved)
    {
        if (resetBtn == null)
            return;

        var image = resetBtn.targetGraphic as Image;
        if (image != null)
            image.color = levelSolved ? SysColor.LevelSelect.NextBtn : SysColor.LevelSelect.ResetBtn;
        if (resetLabel != null)
            resetLabel.text = levelSolved ? "下一关" : "重来";
    }

    // ---------------- 关卡 ----------------

    private void BuildLevels()
    {
        levels.Clear();
        var cfgs = new List<GameHuarongConfig>(GameHuarongConfig.ConfigList);
        cfgs.Sort((a, b) => a.Id.CompareTo(b.Id));
        for (int i = 0; i < cfgs.Count; i++)
        {
            var cfg = cfgs[i];
            if (cfg == null)
                continue;
            var blocks = ParseBlocks(cfg.Blocks);
            if (blocks == null || blocks.Length == 0)
            {
                GameLog.Error("华容道关卡配置无效，已跳过 id=" + cfg.Id);
                continue;
            }
            levels.Add(new Level { cfg = cfg, blocks = blocks });
        }
    }

    /// <summary>解析 "类型,列,行,英雄Id;..." 形式的拼块列表。</summary>
    private static Block[] ParseBlocks(string text)
    {
        if (string.IsNullOrEmpty(text))
            return null;

        string[] parts = text.Split(';');
        var result = new List<Block>();
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i].Trim();
            if (part.Length == 0)
                continue;

            string[] values = part.Split(',');
            int type, col, row, heroId;
            if (values.Length != 4
                || !int.TryParse(values[0], out type)
                || !int.TryParse(values[1], out col)
                || !int.TryParse(values[2], out row)
                || !int.TryParse(values[3], out heroId)
                || type < TypeBig || type > TypeSmall)
            {
                GameLog.Error("华容道拼块格式错误：" + part);
                return null;
            }

            result.Add(new Block { type = type, col = col, row = row, heroId = heroId });
        }
        return result.ToArray();
    }

    private void StartLevel(int index)
    {
        if (levels.Count == 0)
        {
            GameLog.Error("GameHuarongPanel.StartLevel: 华容道题库为空");
            if (tipText != null)
            {
                tipText.text = "关卡配置为空";
                tipText.color = SysColor.Huarong.Tip;
            }
            return;
        }

        levelIndex = ((index % levels.Count) + levels.Count) % levels.Count;
        currentLevel = levels[levelIndex];
        moveCount = 0;
        solved = false;
        RefreshResetButton(false);

        ClearPieces();
        UpdateGoal();
        CreatePieces();

        if (progressText != null)
            RefreshProgressText();
        if (levelNameText != null)
            levelNameText.text = string.Format("{0} {1}", currentLevel.cfg.Id, currentLevel.cfg.Name);
        if (moveText != null)
            moveText.text = "步数：0";
        if (tipText != null)
        {
            tipText.text = "拖动方块移动，让曹操到达底部出口";
            tipText.color = SysColor.Huarong.Tip;
        }
    }

    /// <summary>刷新关卡进度文本：已通关的关卡追加“已通关”。</summary>
    private void RefreshProgressText()
    {
        if (progressText == null || currentLevel == null)
            return;
        string text = string.Format("难度 {0} 星", currentLevel.cfg.Difficulty);
        if (StudentManager.IsHuarongCleared(currentLevel.cfg.Id))
            text += "   已通关";
        progressText.text = text;
    }

    private void ClearPieces()
    {
        for (int i = 0; i < pieces.Count; i++)
        {
            if (pieces[i] == null)
                continue;
            pieces[i].gameObject.SetActive(false);
            Destroy(pieces[i].gameObject);
        }
        pieces.Clear();
    }

    private void UpdateGoal()
    {
        if (goalRect == null)
            return;

        float width = 2f * cellSize - HuarongPieceView.PieceGap;
        goalRect.sizeDelta = new Vector2(width, width);
        goalRect.anchoredPosition = CellCenter(currentLevel.cfg.GoalCol, currentLevel.cfg.GoalRow, 2, 2);

        var image = goalRect.GetComponent<Image>();
        if (image != null)
            image.color = SysColor.Huarong.Goal;
    }

    private void CreatePieces()
    {
        // 1x1 方块统一换成随机蜀国低品质武将，按关卡 Id 作为种子，保证同一关每次都抽到相同的人
        var smallHeroes = BuildSmallHeroQueue(currentLevel.cfg.Id);
        int smallIndex = 0;
        for (int i = 0; i < currentLevel.blocks.Length; i++)
        {
            var block = currentLevel.blocks[i];
            int width = block.type == TypeBig || block.type == TypeHorizontal ? 2 : 1;
            int height = block.type == TypeBig || block.type == TypeVertical ? 2 : 1;

            int heroId = block.heroId;
            if (block.type == TypeSmall && smallHeroes.Count > 0)
                heroId = smallHeroes[smallIndex++ % smallHeroes.Count];

            var piece = Instantiate(pieceTemplate, pieceLayer, false);
            piece.gameObject.name = "Piece_" + i;
            piece.gameObject.SetActive(true);
            piece.Setup(block.type, width, height, cellSize, GetPieceColor(block.type), woodSprite, LoadHeroSprite(heroId));
            piece.SetCell(block.col, block.row, CellCenter(block.col, block.row, width, height));
            piece.ClampDelta = ClampPieceMove;
            piece.OnMoved = OnPieceMoved;
            pieces.Add(piece);
        }
    }

    // ---------------- 1x1 方块随机武将 ----------------

    private static List<int> shuLowHeroes;

    /// <summary>品质 1~2 的蜀国英雄 Id 池（按 Id 升序，保证顺序稳定）</summary>
    private static List<int> GetShuLowHeroes()
    {
        if (shuLowHeroes != null)
            return shuLowHeroes;

        shuLowHeroes = new List<int>();
        foreach (var cfg in HeroConfig.ConfigList)
        {
            if (cfg == null)
                continue;
            if (IsShuLowQuality(cfg.Scenario1) || IsShuLowQuality(cfg.Scenario2) || IsShuLowQuality(cfg.Scenario3) || IsShuLowQuality(cfg.Scenario4))
                shuLowHeroes.Add(cfg.Id);
        }
        shuLowHeroes.Sort();
        if (shuLowHeroes.Count == 0)
            GameLog.Error("华容道：未找到品质1~2的蜀国英雄配置");
        return shuLowHeroes;
    }

    /// <summary>判断剧本字段是否为“品质1~2:蜀”，如 "1:蜀"、"2:蜀"</summary>
    private static bool IsShuLowQuality(string scenario)
    {
        if (string.IsNullOrEmpty(scenario))
            return false;
        int idx = scenario.IndexOf(':');
        if (idx <= 0 || idx >= scenario.Length - 1)
            return false;
        int quality;
        if (!int.TryParse(scenario.Substring(0, idx), out quality))
            return false;
        return (quality == 1 || quality == 2) && scenario.Substring(idx + 1).Trim() == "蜀";
    }

    /// <summary>用关卡 Id 作为确定性种子洗牌，得到本关 1x1 方块的武将顺序</summary>
    private static List<int> BuildSmallHeroQueue(int levelId)
    {
        var pool = new List<int>(GetShuLowHeroes());
        uint state = (uint)levelId;
        for (int i = pool.Count - 1; i > 0; i--)
        {
            state = state * 1664525u + 1013904223u;
            int j = (int)(state % (uint)(i + 1));
            int tmp = pool[i];
            pool[i] = pool[j];
            pool[j] = tmp;
        }
        return pool;
    }

    // ---------------- 拖动与判定 ----------------

    /// <summary>把拼块请求的格位移裁剪为合法位移：不能越界、不能与其他拼块重叠。</summary>
    private Vector2Int ClampPieceMove(HuarongPieceView piece, Vector2Int requested)
    {
        if (piece == null || solved)
            return Vector2Int.zero;

        if (requested.x != 0)
        {
            int sign = requested.x > 0 ? 1 : -1;
            int max = 0;
            while (CanOccupy(piece, piece.Col + sign * (max + 1), piece.Row))
                max++;
            if (max == 0)
                return Vector2Int.zero;
            int allowed = sign > 0 ? Mathf.Min(requested.x, max) : Mathf.Max(requested.x, -max);
            return new Vector2Int(allowed, 0);
        }

        if (requested.y != 0)
        {
            int sign = requested.y > 0 ? 1 : -1;
            int max = 0;
            while (CanOccupy(piece, piece.Col, piece.Row + sign * (max + 1)))
                max++;
            if (max == 0)
                return Vector2Int.zero;
            int allowed = sign > 0 ? Mathf.Min(requested.y, max) : Mathf.Max(requested.y, -max);
            return new Vector2Int(0, allowed);
        }

        return Vector2Int.zero;
    }

    private bool CanOccupy(HuarongPieceView self, int col, int row)
    {
        int width = self.WidthCells;
        int height = self.HeightCells;
        if (col < 0 || row < 0 || col + width > BoardCols || row + height > BoardRows)
            return false;

        for (int i = 0; i < pieces.Count; i++)
        {
            var other = pieces[i];
            if (other == null || other == self)
                continue;
            if (col < other.Col + other.WidthCells && col + width > other.Col &&
                row < other.Row + other.HeightCells && row + height > other.Row)
                return false;
        }
        return true;
    }

    private void OnPieceMoved(HuarongPieceView piece, Vector2Int delta)
    {
        if (solved)
            return;

        moveCount++;
        if (moveText != null)
            moveText.text = "步数：" + moveCount;
        if (GameManager.Instance != null)
            GameManager.Instance.PlaySound("Sounds/wood");

        CheckSolved();
    }

    private void CheckSolved()
    {
        if (solved || currentLevel == null)
            return;

        var big = FindBigPiece();
        if (big == null)
            return;
        if (big.Col != currentLevel.cfg.GoalCol || big.Row != currentLevel.cfg.GoalRow)
            return;

        solved = true;
        RefreshResetButton(true);
        for (int i = 0; i < pieces.Count; i++)
        {
            if (pieces[i] != null)
                pieces[i].Lock();
        }

        if (goalRect != null)
        {
            var image = goalRect.GetComponent<Image>();
            if (image != null)
                image.color = SysColor.Huarong.GoalSolved;
        }
        int points = StudentManager.SubmitHuarongLevel(currentLevel.cfg.Id, currentLevel.cfg.TechPoints);
        if (tipText != null)
        {
            tipText.text = points > 0
                ? string.Format("过关！首次通关获得科技点 +{0}，点击“选关”切换关卡", points)
                : "过关！点击“选关”切换关卡";
            tipText.color = SysColor.UI.NextLv;
        }
        RefreshProgressText();
        if (GameManager.Instance != null)
            GameManager.Instance.PlaySound("Sounds/click");
    }

    private HuarongPieceView FindBigPiece()
    {
        for (int i = 0; i < pieces.Count; i++)
        {
            if (pieces[i] != null && pieces[i].PieceType == TypeBig)
                return pieces[i];
        }
        return null;
    }

    // ---------------- 坐标与资源 ----------------

    private Vector2 CellCenter(int col, int row, int width, int height)
    {
        return new Vector2(
            boardCenter.x + (col + width * 0.5f - BoardCols * 0.5f) * cellSize,
            boardCenter.y + (BoardRows * 0.5f - row - height * 0.5f) * cellSize);
    }

    private static Color GetPieceColor(int type)
    {
        switch (type)
        {
            case TypeBig: return SysColor.Huarong.BigPiece;
            case TypeHorizontal: return SysColor.Huarong.HorizontalPiece;
            case TypeVertical: return SysColor.Huarong.VerticalPiece;
            default: return SysColor.Huarong.SmallPiece;
        }
    }

    private static Sprite LoadHeroSprite(int heroId)
    {
        if (!HeroConfig.HasConfig(heroId))
        {
            GameLog.Error("华容道：英雄配置不存在 id=" + heroId);
            return null;
        }
        var cfg = HeroConfig.GetConfig(heroId);
        var sprite = Resources.Load<Sprite>("Textures/Skins/" + cfg.Icon);
        if (sprite == null)
            GameLog.Error(string.Format("华容道：英雄[{0}]头像加载失败 Textures/Skins/{1}", cfg.Name, cfg.Icon));
        return sprite;
    }
}
