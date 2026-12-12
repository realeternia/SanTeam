using System;
using System.Collections.Generic;
using System.Globalization;
using CommonConfig;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 七巧板小游戏全屏面板：点击「选关」呼出通用选关面板，可随时循环切换题库全部题目（与华容道一致），
/// 每题首次完成按难度发放科技点（不占每日次数）。
/// 拖动拼块，点选后用「左转 / 右转 / 翻转」按钮调整；拼块边靠近轮廓或其他拼块的边时自动磁吸对齐。
/// 静态布局来自 Resources/Prefabs/UIs/GameTangramPanel.prefab（可在 Inspector 调整），
/// 拼块与轮廓按题目数量运行时创建。
/// </summary>
public class StudentTangramView : MonoBehaviour
{
    private const int TypeLarge = 0;
    private const int TypeMedium = 1;
    private const int TypeSmall = 2;
    private const int TypeSquare = 3;
    private const int TypeParallelogram = 4;

    /// <summary>每格对应的像素大小</summary>
    private const float Unit = 50f;
    /// <summary>拼图区中心（相对屏幕中心）</summary>
    private const float BoardCenterX = -400f;
    private const float BoardCenterY = 0f;
    /// <summary>边磁吸的最大距离（像素）：边到边、端点到端点都不超过该值才吸</summary>
    private const float SnapEdgeDistance = 28f;
    /// <summary>两边判定为平行所需的方向点积</summary>
    private const float SnapEdgeParallelDot = 0.98f;
    /// <summary>吸附到目标格的最大中心距离（像素）</summary>
    private const float SnapSlotDistance = Unit * 0.6f;
    /// <summary>吸附到目标格时顶点允许误差（像素）</summary>
    private const float SnapSlotVertexTolerance = Unit * 0.35f;
    /// <summary>判定完成时的采样间距（像素）</summary>
    private const float SolveSampleStep = 6f;
    /// <summary>判定完成时允许的缝隙 / 重叠宽度的一半（像素）</summary>
    private const float SolveTolerance = 6f;

    /// <summary>全屏面板预制体路径（Resources 下）</summary>
    private const string PrefabPath = "Prefabs/UIs/GameTangramPanel";
    /// <summary>拼块底图木纹路径（Resources 下）</summary>
    private const string PieceTexturePath = "Textures/gamewood";
    /// <summary>拼块木纹着色器：用木纹亮度调制明暗，保留拼块颜色</summary>
    private const string PieceShaderName = "UI/TangramWood";

    private static Texture2D pieceTexture;
    private static bool pieceTextureLoaded;
    private static Material pieceMaterial;

    private static StudentTangramView instance;

    private Action onClosed;

    // 重心在原点的标准拼块顶点（单位：格）
    private static readonly Vector2[] CenteredLarge =
    {
        new Vector2(-4f / 3f, -4f), new Vector2(-4f / 3f, 4f), new Vector2(8f / 3f, 0f)
    };
    private static readonly Vector2[] CenteredMedium =
    {
        new Vector2(-8f / 3f, -4f / 3f), new Vector2(4f / 3f, -4f / 3f), new Vector2(4f / 3f, 8f / 3f)
    };
    private static readonly Vector2[] CenteredSmall =
    {
        new Vector2(-2f, -2f / 3f), new Vector2(2f, -2f / 3f), new Vector2(0f, 4f / 3f)
    };
    private static readonly Vector2[] CenteredSquare =
    {
        new Vector2(-2f, 0f), new Vector2(0f, -2f), new Vector2(2f, 0f), new Vector2(0f, 2f)
    };
    private static readonly Vector2[] CenteredParallelogram =
    {
        new Vector2(-3f, -1f), new Vector2(1f, -1f), new Vector2(3f, 1f), new Vector2(-1f, 1f)
    };

    // 拼块在右侧托盘的初始位置（相对屏幕中心）
    private static readonly Vector2[] TrayPositions =
    {
        new Vector2(66.7f, 0f),
        new Vector2(266.7f, 0f),
        new Vector2(553.3f, 216.7f),
        new Vector2(520f, 53.3f),
        new Vector2(520f, -86.7f),
        new Vector2(520f, -260f),
        new Vector2(50f, -320f)
    };
    private static readonly int[] PieceTypes = { TypeLarge, TypeLarge, TypeMedium, TypeSmall, TypeSmall, TypeSquare, TypeParallelogram };

    private class Slot
    {
        public int type;
        public float cx;
        public float cy;
        public float rot;
        /// <summary>目标位是否需要左右翻转</summary>
        public bool flipped;
        public bool used;
        /// <summary>当前放在该格里的拼块</summary>
        public TangramPieceView piece;
    }

    private class Puzzle
    {
        /// <summary>题目配置 Id（用于记录首通）</summary>
        public int id;
        public string name;
        /// <summary>难度（1~5 星）</summary>
        public int difficulty;
        /// <summary>首次完成发放的科技点（取自配表）</summary>
        public int techPoints;
        public Slot[] slots;
        public float centerX;
        public float centerY;
    }

    [SerializeField] private RectTransform boardRect;
    [SerializeField] private RectTransform ghostLayer;
    [SerializeField] private RectTransform pieceLayer;
    [SerializeField] private TMP_Text progressText;
    [SerializeField] private TMP_Text levelNameText;
    [SerializeField] private TMP_Text tipText;
    [SerializeField] private Button closeBtn;
    [SerializeField] private Button levelSelectBtn;
    [SerializeField] private Button resetBtn;
    [SerializeField] private TMP_Text resetLabel;
    [SerializeField] private Button rotateLeftBtn;
    [SerializeField] private Button rotateRightBtn;
    [SerializeField] private Button flipBtn;
    public Button gmNextBtn;

    /// <summary>拼图区中心（由 prefab 中 BoardBg 的位置决定）</summary>
    private Vector2 boardCenter = new Vector2(BoardCenterX, BoardCenterY);
    /// <summary>当前题目的每格像素大小（图形太大时按比例缩小以放进拼图板）</summary>
    private float unit = Unit;

    private List<Puzzle> allPuzzles = new List<Puzzle>();
    private List<Puzzle> puzzleQueue = new List<Puzzle>();
    private Puzzle current;
    private int puzzleIndex;
    private readonly List<TangramPieceView> pieces = new List<TangramPieceView>();
    private TangramPieceView selectedPiece;
    private bool roundSolved;

    /// <summary>打开七巧板全屏面板。parent 为所在面板根节点；onClosed 在关闭时回调。</summary>
    public static void Show(Transform parent, Action onClosed)
    {
        if (parent == null)
        {
            GameLog.Error("StudentTangramView.Show: parent 为空，无法打开七巧板");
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
            GameLog.Error("StudentTangramView.Show: 预制体加载失败 " + PrefabPath);
            return;
        }

        var go = Instantiate(prefab, parent, false);
        var comp = go.GetComponent<StudentTangramView>();
        if (comp == null)
        {
            GameLog.Error("StudentTangramView.Show: 预制体缺少 StudentTangramView 组件");
            Destroy(go);
            return;
        }

        instance = comp;
        comp.onClosed = onClosed;
        comp.transform.SetAsLastSibling();
        comp.Initialize();
    }

    /// <summary>关闭当前七巧板面板（如果存在）。</summary>
    public static void Close()
    {
        if (instance != null)
            instance.CloseSelf();
    }

    private void Initialize()
    {
        if (boardRect != null)
            boardCenter = boardRect.anchoredPosition;

        if (closeBtn != null)
            closeBtn.onClick.AddListener(CloseSelf);
        if (levelSelectBtn != null)
            levelSelectBtn.onClick.AddListener(OpenLevelSelect);
        if (resetBtn != null)
            resetBtn.onClick.AddListener(OnResetOrNext);
        if (rotateLeftBtn != null)
            rotateLeftBtn.onClick.AddListener(OnRotateLeft);
        if (rotateRightBtn != null)
            rotateRightBtn.onClick.AddListener(OnRotateRight);
        if (flipBtn != null)
            flipBtn.onClick.AddListener(OnFlip);
        if (gmNextBtn != null)
        {
            gmNextBtn.gameObject.SetActive(Debug.isDebugBuild);
            gmNextBtn.onClick.AddListener(OnGmNext);
        }

        StartNewGame();
    }

    private void OnRotateLeft()
    {
        if (selectedPiece != null)
        {
            selectedPiece.RotateBy(45f);
            PlayWood();
        }
    }

    private void OnRotateRight()
    {
        if (selectedPiece != null)
        {
            selectedPiece.RotateBy(-45f);
            PlayWood();
        }
    }

    private void OnFlip()
    {
        if (selectedPiece != null)
        {
            selectedPiece.FlipPiece();
            PlayWood();
        }
    }

    /// <summary>拼块移动/旋转/翻转音效</summary>
    private static void PlayWood()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.PlaySound("Sounds/wood");
    }

    // ---------------- 出题流程 ----------------

    private void StartNewGame()
    {
        allPuzzles = BuildPuzzles();
        // 小游戏可反复挑战全部题目，按配置顺序依次进行（首通奖励与顺序无关）
        puzzleQueue = new List<Puzzle>(allPuzzles);

        puzzleIndex = 0;
        StartRound();
    }

    private void StartRound()
    {
        if (puzzleQueue == null || puzzleQueue.Count == 0)
        {
            GameLog.Error("StudentTangramView.StartRound: 七巧板题库为空");
            return;
        }

        current = puzzleQueue[puzzleIndex];
        ComputePuzzleCenter(current);
        unit = ComputeFitUnit(current);
        roundSolved = false;

        if (levelNameText != null)
            levelNameText.text = string.Format("{0} {1}", current.id, current.name);

        SelectPiece(null);
        ClearLayer(ghostLayer, null);
        ClearLayer(pieceLayer, pieces);

        for (int i = 0; i < current.slots.Length; i++)
        {
            var slot = current.slots[i];
            slot.used = false;
            slot.piece = null;
        }
        CreateGhost();
        CreatePieces();
        SelectNextUnplaced(null);

        if (resetBtn != null) resetBtn.gameObject.SetActive(true);
        RefreshResetButton(false);
        if (tipText != null)
        {
            tipText.text = "拖动拼块靠近轮廓会自动吸附，选中后可用按钮旋转 / 翻转";
            tipText.color = SysColor.Tangram.Tip;
        }
        if (progressText != null)
            RefreshProgressText();
    }

    private void ResetRound()
    {
        if (current == null)
            return;
        StartRound();
    }

    /// <summary>重来按钮：本题未拼成时重开本题，已拼成时进入下一题。</summary>
    private void OnResetOrNext()
    {
        if (roundSolved)
            StartRoundAt(puzzleIndex + 1);
        else
            ResetRound();
    }

    /// <summary>刷新重来按钮：未拼成为“重来”常态色，已拼成为“下一关”明亮绿色。</summary>
    private void RefreshResetButton(bool roundIsSolved)
    {
        if (resetBtn == null)
            return;

        var image = resetBtn.targetGraphic as Image;
        if (image != null)
            image.color = roundIsSolved ? SysColor.LevelSelect.NextBtn : SysColor.LevelSelect.ResetBtn;
        if (resetLabel != null)
            resetLabel.text = roundIsSolved ? "下一关" : "重来";
    }

    /// <summary>切到指定题（选关回调），越界循环。</summary>
    private void StartRoundAt(int index)
    {
        if (puzzleQueue == null || puzzleQueue.Count == 0)
            return;
        puzzleIndex = ((index % puzzleQueue.Count) + puzzleQueue.Count) % puzzleQueue.Count;
        StartRound();
    }

    /// <summary>呼出通用选关面板：列出全部题目、难度与通关状态，选中后切题。</summary>
    private void OpenLevelSelect()
    {
        if (puzzleQueue == null || puzzleQueue.Count == 0)
            return;

        var items = new List<MinigameLevelSelectPanel.LevelItem>(puzzleQueue.Count);
        for (int i = 0; i < puzzleQueue.Count; i++)
        {
            var puzzle = puzzleQueue[i];
            items.Add(new MinigameLevelSelectPanel.LevelItem
            {
                name = puzzle.name,
                difficulty = puzzle.difficulty,
                cleared = StudentManager.IsTangramCleared(puzzle.id)
            });
        }
        MinigameLevelSelectPanel.Show(GetOverlayParent(), "选择七巧板关卡", items, puzzleIndex, StartRoundAt);
    }

    /// <summary>选关面板与面板挂同一父节点，保证叠在面板上方。</summary>
    private Transform GetOverlayParent()
    {
        return transform.parent != null ? transform.parent : transform;
    }

    /// <summary>GM：仅调试构建可用。把当前题换成配置表里的下一题（换一关）；全部结束后重新开始一轮</summary>
    private void OnGmNext()
    {
        if (puzzleQueue == null || puzzleQueue.Count == 0 || allPuzzles == null || allPuzzles.Count == 0)
            return;

        if (puzzleIndex >= puzzleQueue.Count)
        {
            StartNewGame();
            return;
        }

        int idx = allPuzzles.FindIndex(p => ReferenceEquals(p, puzzleQueue[puzzleIndex]));
        if (idx < 0)
            return;

        int next = (idx + 1) % allPuzzles.Count;
        puzzleQueue[puzzleIndex] = allPuzzles[next];
        StartRound();
    }

    private void ClearLayer(Transform layer, List<TangramPieceView> list)
    {
        if (layer != null)
        {
            for (int i = layer.childCount - 1; i >= 0; i--)
            {
                var child = layer.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }
        if (list != null)
            list.Clear();
    }

    // ---------------- 拼块与轮廓 ----------------

    /// <summary>创建整题的目标轮廓：七块合并成同一个网格，相邻块之间不会露出底色缝。</summary>
    private void CreateGhost()
    {
        var go = new GameObject("Ghost", typeof(RectTransform), typeof(CanvasRenderer), typeof(TangramPolygonGraphic));
        go.transform.SetParent(ghostLayer, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;

        var polys = new Vector2[current.slots.Length][];
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < current.slots.Length; i++)
        {
            polys[i] = GetSlotPanelPoints(current.slots[i]);
            IncludeBounds(polys[i], ref minX, ref minY, ref maxX, ref maxY);
        }
        rt.sizeDelta = new Vector2(maxX - minX + 40f, maxY - minY + 40f);

        var graphic = go.GetComponent<TangramPolygonGraphic>();
        graphic.color = SysColor.Tangram.Ghost;
        graphic.raycastTarget = false;
        graphic.SetPolygons(polys);
    }

    private void CreatePieces()
    {
        var woodTexture = LoadPieceTexture();
        var woodMaterial = LoadPieceMaterial();
        for (int i = 0; i < PieceTypes.Length; i++)
        {
            int type = PieceTypes[i];
            var go = new GameObject("Piece_" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(TangramPolygonGraphic), typeof(TangramPieceView));
            go.transform.SetParent(pieceLayer, false);

            var view = go.GetComponent<TangramPieceView>();
            view.Setup(type, GetCenteredPoints(type), unit, GetPieceColor(type), woodTexture);
            if (woodMaterial != null)
                view.Graphic.material = woodMaterial;
            view.Rect.anchoredPosition = TrayPositions[i];
            view.OnSelected = SelectPiece;
            view.OnChanged = OnPieceChanged;
            view.OnDragStarted = OnPieceDragStarted;
            view.OnDragFinished = OnPieceDragFinished;
            pieces.Add(view);
        }
    }

    // ---------------- 选中与按钮 ----------------

    private void SelectPiece(TangramPieceView piece)
    {
        if (selectedPiece == piece)
            return;
        if (selectedPiece != null)
            selectedPiece.SetSelected(false);
        selectedPiece = piece;
        if (selectedPiece != null)
            selectedPiece.SetSelected(true);
    }

    /// <summary>选中下一块不在目标格里的拼块</summary>
    private void SelectNextUnplaced(TangramPieceView exclude)
    {
        for (int i = 0; i < pieces.Count; i++)
        {
            var piece = pieces[i];
            if (piece != null && piece != exclude && !IsInSlot(piece))
            {
                SelectPiece(piece);
                return;
            }
        }
        SelectPiece(null);
    }

    private bool IsInSlot(TangramPieceView piece)
    {
        if (current == null)
            return false;
        for (int i = 0; i < current.slots.Length; i++)
        {
            if (current.slots[i].piece == piece)
                return true;
        }
        return false;
    }

    /// <summary>拼块被拖动、旋转或翻转时离开目标格，目标格恢复可用并重新显示轮廓。</summary>
    private void ReleaseSlot(TangramPieceView piece)
    {
        if (current == null)
            return;
        for (int i = 0; i < current.slots.Length; i++)
        {
            var slot = current.slots[i];
            if (slot.piece != piece)
                continue;
            slot.piece = null;
            slot.used = false;
        }
    }

    private void OnPieceChanged(TangramPieceView piece)
    {
        // 旋转/翻转后离开目标格，再重新尝试吸附
        if (piece == null || piece.Placed)
            return;
        ReleaseSlot(piece);
        SnapPiece(piece);
    }

    /// <summary>开始拖动时如果拼块原本在目标格里，立即释放该格并恢复灰色轮廓。</summary>
    private void OnPieceDragStarted(TangramPieceView piece)
    {
        if (piece == null || piece.Placed)
            return;
        ReleaseSlot(piece);
        SelectPiece(piece);
    }

    private void OnPieceDragFinished(TangramPieceView piece)
    {
        if (piece == null || piece.Placed)
            return;
        PlayWood();
        ReleaseSlot(piece);
        SelectPiece(piece);
        SnapPiece(piece);
    }

    // ---------------- 吸附 ----------------

    /// <summary>离目标格很近时直接放入目标格；否则做边磁吸。之后判定本题是否拼成。</summary>
    private void SnapPiece(TangramPieceView piece)
    {
        if (piece == null || piece.Placed || current == null)
            return;

        var slot = FindSlotToSnap(piece);
        if (slot != null)
        {
            PlacePiece(piece, slot);
            return;
        }

        Vector2 offset;
        if (TryGetEdgeSnapOffset(piece, out offset) && offset.sqrMagnitude > 0.0001f)
            piece.Rect.anchoredPosition += offset;

        CheckSolved();
    }

    /// <summary>
    /// 找到可吸附的目标格：类型相同、未使用、形状（旋转/翻转后）与目标格仅差一个平移，
    /// 且所需平移量不超过 SnapSlotDistance。返回后由调用方精确落位。
    /// </summary>
    private Slot FindSlotToSnap(TangramPieceView piece)
    {
        if (current == null)
            return null;

        var points = piece.GetCurrentPoints();
        Vector2 pieceMean = Mean(points);
        Slot best = null;
        float bestDist = SnapSlotDistance;

        for (int i = 0; i < current.slots.Length; i++)
        {
            var slot = current.slots[i];
            if (slot.used || slot.type != piece.PieceType)
                continue;

            var target = GetSlotPanelPoints(slot);
            Vector2 translation = Mean(target) - pieceMean;
            float dist = translation.magnitude;
            if (dist > bestDist)
                continue;
            if (!PolygonEqualTranslated(points, target, translation, SnapSlotVertexTolerance))
                continue;

            best = slot;
            bestDist = dist;
        }
        return best;
    }

    private static Vector2 Mean(Vector2[] points)
    {
        if (points == null || points.Length == 0)
            return Vector2.zero;
        Vector2 sum = Vector2.zero;
        for (int i = 0; i < points.Length; i++)
            sum += points[i];
        return sum / points.Length;
    }

    private static bool PolygonEqualTranslated(Vector2[] a, Vector2[] b, Vector2 translation, float tolerance)
    {
        if (a == null || b == null || a.Length != b.Length)
            return false;
        bool[] used = new bool[b.Length];
        for (int i = 0; i < a.Length; i++)
        {
            Vector2 p = a[i] + translation;
            bool found = false;
            for (int j = 0; j < b.Length; j++)
            {
                if (used[j])
                    continue;
                if ((p - b[j]).sqrMagnitude <= tolerance * tolerance)
                {
                    used[j] = true;
                    found = true;
                    break;
                }
            }
            if (!found)
                return false;
        }
        return true;
    }

    private void PlacePiece(TangramPieceView piece, Slot slot)
    {
        piece.PlaceAt(SlotPanelPos(slot), slot.rot, slot.flipped);
        slot.used = true;
        slot.piece = piece;

        SelectNextUnplaced(piece);
        CheckSolved();
    }

    /// <summary>
    /// 计算把拼块某条边贴合到最近目标边所需的平移量。目标边取未使用目标格的轮廓边或其他拼块的边；
    /// 两边贴合后若端点也接近，则沿边再对齐端点，使拼块顶点与参照顶点重合。
    /// </summary>
    private bool TryGetEdgeSnapOffset(TangramPieceView piece, out Vector2 offset)
    {
        offset = Vector2.zero;
        if (current == null)
            return false;

        var match = new EdgeMatch { distance = SnapEdgeDistance };
        var points = piece.GetCurrentPoints();
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 p0 = points[i];
            Vector2 p1 = points[(i + 1) % points.Length];

            for (int s = 0; s < current.slots.Length; s++)
            {
                var slot = current.slots[s];
                if (!slot.used)
                    MatchEdge(p0, p1, GetSlotPanelPoints(slot), match);
            }

            for (int k = 0; k < pieces.Count; k++)
            {
                if (pieces[k] != piece)
                    MatchEdge(p0, p1, pieces[k].GetCurrentPoints(), match);
            }
        }

        if (!match.found)
            return false;

        offset = match.normal * match.perp;
        float slide = Vector2.Dot(match.targetVertex - match.pieceVertex, match.dir);
        if (Mathf.Abs(slide) <= SnapEdgeDistance)
            offset += match.dir * slide;
        return true;
    }

    /// <summary>边磁吸的当前最佳匹配</summary>
    private class EdgeMatch
    {
        public float distance;
        public bool found;
        public Vector2 normal;
        public Vector2 dir;
        public float perp;
        public Vector2 pieceVertex;
        public Vector2 targetVertex;
    }

    /// <summary>用拼块边 p0→p1 与目标多边形的每条边比较，垂直距离更近时更新 match。</summary>
    private static void MatchEdge(Vector2 p0, Vector2 p1, Vector2[] target, EdgeMatch match)
    {
        Vector2 edge = p1 - p0;
        float pLen = edge.magnitude;
        if (pLen < 1f)
            return;

        for (int j = 0; j < target.Length; j++)
        {
            Vector2 q0 = target[j];
            Vector2 q1 = target[(j + 1) % target.Length];
            Vector2 qEdge = q1 - q0;
            float qLen = qEdge.magnitude;
            if (qLen < 1f)
                continue;

            Vector2 qDir = qEdge / qLen;
            if (Mathf.Abs(Vector2.Dot(edge, qDir)) / pLen < SnapEdgeParallelDot)
                continue;

            // 沿边方向要有重叠，避免吸附到远处同一直线上的边
            float a0 = Vector2.Dot(p0 - q0, qDir);
            float a1 = Vector2.Dot(p1 - q0, qDir);
            float overlap = Mathf.Min(Mathf.Max(a0, a1), qLen) - Mathf.Max(Mathf.Min(a0, a1), 0f);
            if (overlap < Mathf.Min(pLen, qLen) * 0.25f)
                continue;

            Vector2 normal = new Vector2(-qDir.y, qDir.x);
            float perp = Vector2.Dot(q0 - p0, normal);
            if (Mathf.Abs(perp) > match.distance)
                continue;

            match.distance = Mathf.Abs(perp);
            match.found = true;
            match.normal = normal;
            match.dir = qDir;
            match.perp = perp;

            // 记录沿边方向最接近的端点对
            Vector2 bestP = p0, bestQ = q0;
            float bestSlide = Mathf.Abs(Vector2.Dot(p0 - q0, qDir));
            ConsiderVertex(p0, q1, qDir, ref bestSlide, ref bestP, ref bestQ);
            ConsiderVertex(p1, q0, qDir, ref bestSlide, ref bestP, ref bestQ);
            ConsiderVertex(p1, q1, qDir, ref bestSlide, ref bestP, ref bestQ);
            match.pieceVertex = bestP;
            match.targetVertex = bestQ;
        }
    }

    private static void ConsiderVertex(Vector2 p, Vector2 q, Vector2 dir,
        ref float bestSlide, ref Vector2 bestP, ref Vector2 bestQ)
    {
        float slide = Mathf.Abs(Vector2.Dot(p - q, dir));
        if (slide >= bestSlide)
            return;
        bestSlide = slide;
        bestP = p;
        bestQ = q;
    }

    // ---------------- 完成判定 ----------------

    /// <summary>
    /// 判定本题是否拼成：按网格采样，拼块之间不能重叠，目标位内部不能留空。
    /// 七块总面积等于题目轮廓面积，所以"不重叠 + 不留空"即恰好铺满，不限定必须按轮廓提示的摆法；
    /// 轮廓可以是凹图形（例如带缺口的飞机、人形）。
    /// </summary>
    private void CheckSolved()
    {
        if (roundSolved || current == null)
            return;

        int count = pieces.Count;
        int slotCount = current.slots.Length;
        var targetPolys = new Vector2[slotCount][];
        var piecePolys = new Vector2[count][];
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < slotCount; i++)
        {
            targetPolys[i] = ToCounterClockwise(GetSlotPanelPoints(current.slots[i]));
            IncludeBounds(targetPolys[i], ref minX, ref minY, ref maxX, ref maxY);
        }
        for (int i = 0; i < count; i++)
            piecePolys[i] = ToCounterClockwise(pieces[i].GetCurrentPoints());

        // 只在题目轮廓范围内采样，托盘里的拼块不影响判定
        minX -= SolveTolerance;
        minY -= SolveTolerance;
        maxX += SolveTolerance;
        maxY += SolveTolerance;

        for (float x = minX; x <= maxX; x += SolveSampleStep)
        {
            for (float y = minY; y <= maxY; y += SolveSampleStep)
            {
                Vector2 p = new Vector2(x, y);

                int inPieces = 0;
                for (int i = 0; i < count; i++)
                {
                    if (MinEdgeDistance(p, piecePolys[i]) > SolveTolerance)
                        inPieces++;
                }
                if (inPieces >= 2)
                    return;

                if (inPieces == 0)
                {
                    for (int i = 0; i < slotCount; i++)
                    {
                        if (MinEdgeDistance(p, targetPolys[i]) > SolveTolerance)
                            return;
                    }
                }
            }
        }

        roundSolved = true;
        for (int i = 0; i < count; i++)
            pieces[i].Lock();
        OnRoundSolved();
    }

    private static void IncludeBounds(Vector2[] points, ref float minX, ref float minY, ref float maxX, ref float maxY)
    {
        for (int i = 0; i < points.Length; i++)
        {
            minX = Mathf.Min(minX, points[i].x);
            minY = Mathf.Min(minY, points[i].y);
            maxX = Mathf.Max(maxX, points[i].x);
            maxY = Mathf.Max(maxY, points[i].y);
        }
    }

    /// <summary>点到逆时针多边形各边的最小有向距离，正值表示在多边形内部。</summary>
    private static float MinEdgeDistance(Vector2 p, Vector2[] poly)
    {
        float min = float.MaxValue;
        for (int i = 0; i < poly.Length; i++)
        {
            Vector2 a = poly[i];
            Vector2 edge = poly[(i + 1) % poly.Length] - a;
            min = Mathf.Min(min, Cross(edge, p - a) / edge.magnitude);
        }
        return min;
    }

    private static Vector2[] ToCounterClockwise(Vector2[] points)
    {
        if (PolygonArea(points) >= 0f)
            return points;
        var result = new Vector2[points.Length];
        for (int i = 0; i < points.Length; i++)
            result[i] = points[points.Length - 1 - i];
        return result;
    }

    /// <summary>多边形面积的正负号表示方向：逆时针为正。</summary>
    private static float PolygonArea(Vector2[] points)
    {
        float sum = 0f;
        for (int i = 0; i < points.Length; i++)
            sum += Cross(points[i], points[(i + 1) % points.Length]);
        return sum * 0.5f;
    }

    private static float Cross(Vector2 a, Vector2 b)
    {
        return a.x * b.y - a.y * b.x;
    }

    private void OnRoundSolved()
    {
        int points = current != null ? StudentManager.SubmitTangramPuzzle(current.id, current.techPoints) : 0;
        if (tipText != null)
        {
            tipText.text = points > 0
                ? string.Format("完成! 首次通关获得科技点 +{0}，点击选关切换题目", points)
                : "完成! 点击选关切换题目";
            tipText.color = SysColor.UI.NextLv;
        }
        // 已完成本题：重来按钮切换为“下一关”，避免误点打乱已拼好的图形
        RefreshResetButton(true);
        RefreshProgressText();
    }

    /// <summary>刷新题目进度文本：已通关的题目追加“已通关”。</summary>
    private void RefreshProgressText()
    {
        if (progressText == null || current == null)
            return;
        string text = string.Format("难度{0}星", current.difficulty);
        if (StudentManager.IsTangramCleared(current.id))
            text += "   已通关";
        progressText.text = text;
    }

    // ---------------- 几何计算 ----------------

    private void ComputePuzzleCenter(Puzzle puzzle)
    {
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < puzzle.slots.Length; i++)
        {
            var pts = GetSlotGridPoints(puzzle.slots[i]);
            for (int j = 0; j < pts.Length; j++)
            {
                if (pts[j].x < minX) minX = pts[j].x;
                if (pts[j].x > maxX) maxX = pts[j].x;
                if (pts[j].y < minY) minY = pts[j].y;
                if (pts[j].y > maxY) maxY = pts[j].y;
            }
        }
        puzzle.centerX = (minX + maxX) * 0.5f;
        puzzle.centerY = (minY + maxY) * 0.5f;
    }

    /// <summary>图形超出拼图板时缩小每格像素，保证整题能放进板内。</summary>
    private float ComputeFitUnit(Puzzle puzzle)
    {
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < puzzle.slots.Length; i++)
        {
            var pts = GetSlotGridPoints(puzzle.slots[i]);
            for (int j = 0; j < pts.Length; j++)
            {
                if (pts[j].x < minX) minX = pts[j].x;
                if (pts[j].x > maxX) maxX = pts[j].x;
                if (pts[j].y < minY) minY = pts[j].y;
                if (pts[j].y > maxY) maxY = pts[j].y;
            }
        }

        float width = (maxX - minX) * Unit;
        float height = (maxY - minY) * Unit;
        float scale = 1f;
        if (boardRect != null)
        {
            if (width > 1f)
                scale = Mathf.Min(scale, boardRect.rect.width * 0.9f / width);
            if (height > 1f)
                scale = Mathf.Min(scale, boardRect.rect.height * 0.9f / height);
        }
        return Unit * scale;
    }

    private Vector2 SlotPanelPos(Slot slot)
    {
        return GridToPanel(slot.cx, slot.cy);
    }

    private Vector2 GridToPanel(float x, float y)
    {
        return new Vector2(
            boardCenter.x + (x - current.centerX) * unit,
            boardCenter.y + (y - current.centerY) * unit);
    }

    private Vector2[] GetSlotPanelPoints(Slot slot)
    {
        var grid = GetSlotGridPoints(slot);
        var result = new Vector2[grid.Length];
        for (int i = 0; i < grid.Length; i++)
            result[i] = GridToPanel(grid[i].x, grid[i].y);
        return result;
    }

    /// <summary>目标格顶点（格坐标，已含旋转与翻转）。</summary>
    private static Vector2[] GetSlotGridPoints(Slot slot)
    {
        var centered = GetCenteredPoints(slot.type);
        if (slot.flipped)
            centered = MirrorX(centered);
        var result = new Vector2[centered.Length];
        for (int i = 0; i < centered.Length; i++)
            result[i] = Rotate(centered[i], slot.rot) + new Vector2(slot.cx, slot.cy);
        return result;
    }

    private static Vector2[] MirrorX(Vector2[] points)
    {
        var result = new Vector2[points.Length];
        for (int i = 0; i < points.Length; i++)
            result[i] = new Vector2(-points[i].x, points[i].y);
        return result;
    }

    private static Vector2 Rotate(Vector2 p, float deg)
    {
        float rad = deg * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector2(p.x * cos - p.y * sin, p.x * sin + p.y * cos);
    }

    private static Vector2[] GetCenteredPoints(int type)
    {
        switch (type)
        {
            case TypeLarge: return CenteredLarge;
            case TypeMedium: return CenteredMedium;
            case TypeSmall: return CenteredSmall;
            case TypeSquare: return CenteredSquare;
            default: return CenteredParallelogram;
        }
    }

    /// <summary>加载拼块底图木纹纹理（只加载一次）。</summary>
    private static Texture2D LoadPieceTexture()
    {
        if (pieceTextureLoaded)
            return pieceTexture;

        pieceTextureLoaded = true;
        var sprite = Resources.Load<Sprite>(PieceTexturePath);
        if (sprite == null)
        {
            GameLog.Error("StudentTangramView: 拼块木纹加载失败 " + PieceTexturePath);
            return null;
        }
        pieceTexture = sprite.texture;
        return pieceTexture;
    }

    /// <summary>创建拼块木纹材质（只创建一次）；着色器缺失时返回 null，回退为默认材质。</summary>
    private static Material LoadPieceMaterial()
    {
        if (pieceMaterial != null)
            return pieceMaterial;

        var shader = Shader.Find(PieceShaderName);
        if (shader == null)
        {
            GameLog.Error("StudentTangramView: 拼块木纹着色器缺失 " + PieceShaderName);
            return null;
        }
        pieceMaterial = new Material(shader);
        pieceMaterial.hideFlags = HideFlags.DontSave;
        return pieceMaterial;
    }

    private static Color GetPieceColor(int type)
    {
        switch (type)
        {
            case TypeLarge: return SysColor.Tangram.LargePiece;
            case TypeMedium: return SysColor.Tangram.MediumPiece;
            case TypeSmall: return SysColor.Tangram.SmallPiece;
            case TypeSquare: return SysColor.Tangram.SquarePiece;
            default: return SysColor.Tangram.ParallelogramPiece;
        }
    }

    // ---------------- 题库 ----------------

    /// <summary>从配置表 GameTangramConfig 读取题库，每行一道题。</summary>
    private static List<Puzzle> BuildPuzzles()
    {
        var list = new List<Puzzle>();
        foreach (var cfg in GameTangramConfig.ConfigList)
        {
            if (cfg == null)
            {
                GameLog.Error("七巧板题目配置为空，已跳过");
                continue;
            }

            string[] texts =
            {
                cfg.Slot1, cfg.Slot2, cfg.Slot3, cfg.Slot4, cfg.Slot5, cfg.Slot6, cfg.Slot7
            };
            var slots = new Slot[texts.Length];
            bool ok = true;
            for (int i = 0; i < texts.Length; i++)
            {
                slots[i] = ParseSlot(texts[i]);
                if (slots[i] == null)
                {
                    GameLog.Error(string.Format("七巧板题目 {0} 的第 {1} 块配置无效，已跳过", cfg.Id, i + 1));
                    ok = false;
                    break;
                }
            }
            if (!ok)
                continue;

            list.Add(new Puzzle { id = cfg.Id, name = cfg.Name, difficulty = cfg.Difficulty, techPoints = cfg.TechPoints, slots = slots });
        }
        return list;
    }

    /// <summary>解析单块目标位 "类型,x,y,旋转[,翻转]"，格式错误时记录日志并返回 null。</summary>
    private static Slot ParseSlot(string text)
    {
        if (string.IsNullOrEmpty(text))
            return null;

        string[] parts = text.Split(',');
        int type;
        int flipped = 0;
        float cx, cy, rot;
        if ((parts.Length != 4 && parts.Length != 5)
            || !int.TryParse(parts[0], out type)
            || !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out cx)
            || !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out cy)
            || !float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out rot)
            || (parts.Length == 5 && !int.TryParse(parts[4], out flipped)))
        {
            GameLog.Error("七巧板目标位格式错误：" + text);
            return null;
        }
        return new Slot { type = type, cx = cx, cy = cy, rot = rot, flipped = flipped != 0 };
    }

    private void CloseSelf()
    {
        if (onClosed != null)
            onClosed();
        if (instance == this)
            instance = null;
        Destroy(gameObject);
    }
}
