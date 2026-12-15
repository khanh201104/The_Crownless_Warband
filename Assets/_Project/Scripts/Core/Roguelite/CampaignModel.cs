using System;
using System.Collections.Generic;
using CrownlessWarband.Core.AI;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Meta;

namespace CrownlessWarband.Core.Roguelite
{
    /// <summary>
    /// Các loại Node trên bản đồ phân nhánh Campaign (GDD Section 4, 30, 31).
    /// </summary>
    public enum CampaignNodeType
    {
        Combat,
        EliteCombat,
        Event,
        Recovery,
        Boss,
        Shop
    }

    /// <summary>
    /// Đại diện cho một điểm dừng (Node) trên bản đồ Campaign theo tầng (Floor & Lane).
    /// </summary>
    [Serializable]
    public class CampaignNode
    {
        public int FloorIndex; // 0 to 4 cho MVP run 5 tầng
        public int LaneIndex;  // 0 hoặc 1 cho nhánh rẽ
        public string NodeId;  // Ví dụ: "F0_L0", "F1_L1"
        public CampaignNodeType NodeType;
        public string Title;
        public int ThreatLevel;
        public bool IsCompleted;
        public WorldModifierType Modifier = WorldModifierType.None;
        public BiomeType Biome = BiomeType.RuinedCity;
        public MissionType Mission = MissionType.Assault;
        public List<string> NextNodeIds = new List<string>();

        public CampaignNode() { }

        public CampaignNode(int floorIndex, int laneIndex, string nodeId, CampaignNodeType nodeType, string title, int threatLevel)
        {
            FloorIndex = floorIndex;
            LaneIndex = laneIndex;
            NodeId = nodeId;
            NodeType = nodeType;
            Title = title;
            ThreatLevel = threatLevel;
            IsCompleted = false;
        }

        public override string ToString()
        {
            return $"[{NodeId}] {Title} ({NodeType} | {Biome}, Threat: {ThreatLevel})";
        }
    }

    /// <summary>
    /// Trạng thái toàn bộ lượt chơi Roguelite (GDD Section 4, 5, 6, 30, 31, 35, 36).
    /// Thuần C#, hỗ trợ Serialize ra JSON để Save/Load giữa chừng.
    /// </summary>
    [Serializable]
    public class RunState
    {
        public const int CurrentSchemaVersion = 2;

        public int SchemaVersion = CurrentSchemaVersion;
        public int Seed;
        public int CurrentFloor = 0;
        public int CorruptionLevel = 0; // 0% đến 100%, tăng 15% mỗi tầng (GDD Section 36)
        public int BattlesWon = 0;
        public int BossesDefeated = 0; // Số Boss đã hạ trong Run hiện tại (dùng cho Cấp Shop; reset về 0 khi bắt đầu Run mới)
        public bool IsRunCompleted = false;
        public bool IsRunFailed = false;
        public string CurrentNodeId;
        public int EndlessFloorDepth = 0; // Số tầng Endless đã mở rộng sau khi hạ Boss tầng 4 (GDD Section 40)
        public int ShardsEarnedThisRun = 0;
        public bool ShardsBankedForRun = false;
        public int Gold = 0; // Tiền tệ trong 1 Run (từ thắng trận & rương map), reset khi bắt đầu Run mới
        public int LastGoldEarned = 0;
        public int RewardRerollCount = 0; // 0 = còn lượt roll miễn phí sau trận; >=1 = tăng theo cấp số nhân
        public CampaignNodeType PendingRewardSourceNodeType = CampaignNodeType.Combat;
        public int ShopRerollCount = 0; // Số lần reroll trong lần vào Shop hiện tại (tăng tuyến tính)
        public bool ShopBoughtMainShelf = false; // Tối đa 1 vật phẩm ở Kệ 1 (Di vật / Mảnh chỉ số) mỗi lần vào Shop
        public bool ShopBoughtSupportShelf = false; // Tối đa 1 vật phẩm ở Kệ 2 (Tiếp tế / Cường hóa toàn đội) mỗi lần vào Shop
        public int ShopTeamStatShardBuyCount = 0; // Số lần đã mua Mảnh Cường Hóa Chiến Đoàn trong Run hiện tại (giá x2 mỗi lần mua)
        public int MageBonusStartingEnergy = 0;
        public MetaProgressionState MetaSnapshot = new MetaProgressionState();
        public PlayerBehaviorProfile BehaviorProfile = new PlayerBehaviorProfile(); // Hồ sơ hành vi người chơi (GDD Section 41)

        public List<CampaignNode> Nodes = new List<CampaignNode>();
        public List<UnitState> PlayerRoster = new List<UnitState>();
        public List<RelicType> CollectedRelics = new List<RelicType>();
        public List<RewardOption> PendingRewards = new List<RewardOption>();
        public List<RewardOption> PendingShopOffers = new List<RewardOption>();
        public List<RewardOption> PendingShopSupportOffers = new List<RewardOption>();

        public CampaignNode GetCurrentNode()
        {
            return GetNode(CurrentNodeId);
        }

        public CampaignNode GetNode(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId) || Nodes == null) return null;
            for (int i = 0; i < Nodes.Count; i++)
            {
                if (Nodes[i].NodeId == nodeId)
                {
                    return Nodes[i];
                }
            }
            return null;
        }

        public bool HasRelic(RelicType relic)
        {
            if (CollectedRelics == null) return false;
            for (int i = 0; i < CollectedRelics.Count; i++)
            {
                if (CollectedRelics[i] == relic) return true;
            }
            return false;
        }

        public int CountCompletedBossNodes()
        {
            if (Nodes == null) return 0;
            int count = 0;
            for (int i = 0; i < Nodes.Count; i++)
            {
                var node = Nodes[i];
                if (node != null && node.NodeType == CampaignNodeType.Boss && node.IsCompleted)
                {
                    count++;
                }
            }
            return count;
        }
    }
}

