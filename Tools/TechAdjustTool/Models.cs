using System;
using System.Collections.Generic;
using System.Text;

namespace TechAdjustTool
{
    /// <summary>ItemConfig_s.cs 中的一件装备（供方形图纸节点下拉选择）。</summary>
    public sealed class ItemInfo
    {
        public int Id;
        public string Name = "";
        public string Des = "";

        public override string ToString()
        {
            return string.Format("{0} · {1}（{2}）", Id, Name, Des);
        }
    }

    /// <summary>科技表（StudentTalentConfig_s.cs）中的一个天赋节点。</summary>
    public sealed class TechNode
    {
        public int Order;
        public int Id;
        public string Name = "";
        public string Des = "";
        public int Shape;
        public string Category = "";
        public int Cost;
        public string EffectAttr = "";
        public int TargetType;
        public string TargetValue = "";
        public int Value;
        public int ItemId;
        public string Prerequisites = "";
        public int PosX;
        public int PosY;

        /// <summary>解析前置 Id 列表（忽略空项与非法项，调用方需要校验时用 ParsePrerequisitesChecked）。</summary>
        public List<int> GetPrerequisiteIds()
        {
            var list = new List<int>();
            foreach (string part in Prerequisites.Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int id;
                if (int.TryParse(part.Trim(), out id))
                    list.Add(id);
            }
            return list;
        }

        public bool HasPrerequisite(int id)
        {
            return GetPrerequisiteIds().Contains(id);
        }

        public override string ToString()
        {
            return string.Format("{0}  {1}", Id, Name);
        }
    }

    /// <summary>一次加载得到的科技树数据与待保存状态。</summary>
    public sealed class TechStore
    {
        public string RootDir;
        public string ConfigPath;
        public List<TechNode> Nodes = new List<TechNode>();
        public Dictionary<int, TechNode> ById = new Dictionary<int, TechNode>();
        public HashSet<int> DirtyIds = new HashSet<int>();
        /// <summary>可选的装备道具（ItemConfig 中 Effect=attr 的条目）。</summary>
        public List<ItemInfo> EquipmentItems = new List<ItemInfo>();

        public bool IsDirty
        {
            get { return DirtyIds.Count > 0; }
        }

        public TechNode Get(int id)
        {
            TechNode node;
            return ById.TryGetValue(id, out node) ? node : null;
        }

        public void MarkDirty(int id)
        {
            DirtyIds.Add(id);
        }

        /// <summary>所有把 id 作为前置的节点（即 id 的下游）。</summary>
        public List<TechNode> GetDownstream(int id)
        {
            var list = new List<TechNode>();
            foreach (TechNode node in Nodes)
            {
                if (node.Id != id && node.HasPrerequisite(id))
                    list.Add(node);
            }
            return list;
        }

        public static string JoinIds(List<int> ids)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < ids.Count; i++)
            {
                if (i > 0)
                    sb.Append(',');
                sb.Append(ids[i]);
            }
            return sb.ToString();
        }
    }
}
