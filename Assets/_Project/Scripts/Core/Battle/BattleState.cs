using System;
using System.Collections.Generic;
using System.Linq;
using CrownlessWarband.Core.AI;
using CrownlessWarband.Core.Events;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Roguelite;

namespace CrownlessWarband.Core.Battle
{
    /// <summary>
    /// Quản lý toàn bộ trạng thái trận đấu (GDD Mục 25).
    /// Thuần C# 100%, hỗ trợ Serialize ra JSON để Save/Load, Replay và AI Simulation.
    /// </summary>
    [Serializable]
    public class BattleState
    {
        public int RunSeed;
        public int CurrentTurn = 1;
        public TurnPhase CurrentPhase = TurnPhase.Planning;

        public SquadStrategyType PlayerSquadStrategy = SquadStrategyType.Balanced;
        public SquadStrategyType EnemySquadStrategy = SquadStrategyType.DirectAssault;
        public WorldModifierType ActiveModifier = WorldModifierType.None;
        public int LastPlayerStrategyChangeTurn = -1;
        public int LastEnemyStrategyChangeTurn = -1;

        public MissionType Mission = MissionType.Assault;
        public BiomeType ActiveBiome = BiomeType.RuinedCity;
        public int FloorIndex = 0;
        public float FloorHpScale = 1.0f;
        public int EndlessBossMutation = 0; // 0 = None, 1 = Armor Shell, 2 = Fury Energy, 3 = Dark Regen

        public List<UnitState> Units = new List<UnitState>();
        public List<RelicType> ActiveRelics = new List<RelicType>();
        public MetaProgressionState ActiveMeta = new MetaProgressionState();
        public List<string> ObservedThornsUnitIds = new List<string>();
        public List<string> ObservedBacklineAttackerIds = new List<string>();
        public Dictionary<string, int> ExecutionerBonusStacks = new Dictionary<string, int>();
        public Dictionary<string, int> ChainRelayAtkStacks = new Dictionary<string, int>();
        public Dictionary<string, int> ArcaneDefBreakTurns = new Dictionary<string, int>();
        public Dictionary<string, int> ShieldPeakBeforeBreak = new Dictionary<string, int>();
        public HashSet<string> ChronoEchoUsedUnitIds = new HashSet<string>();
        public HashSet<string> AscendancyDiscountUsedUnitIds = new HashSet<string>();
        public bool PhoenixStandardUsed = false;
        public bool IronBulwarkApplied = false;
        public bool IsCheatGodModeEnabled = false;
        public int AscendancySkillCounter = 0;
        public int AscendancyStacks = 0;
        public int CombatRngCounter = 0;
        public Dictionary<RelicType, RelicCombatStat> RelicStats = new Dictionary<RelicType, RelicCombatStat>();
        public List<string> CombatLog = new List<string>();
        public Queue<CombatEvent> EventQueue = new Queue<CombatEvent>();
        public Dictionary<string, UnitAIDecisionLog> LastUnitDecisions = new Dictionary<string, UnitAIDecisionLog>();

        public int GetMetaSkillLevel(MetaSkillId id)
        {
            return ActiveMeta != null ? ActiveMeta.GetLevel(id) : 0;
        }

        /// <summary>
        /// Sinh số ngẫu nhiên xác định (0..99) theo Seed + Turn + Counter cho Chí mạng để giữ Replay & Simulation nhất quán 100%.
        /// </summary>
        public int NextCombatRollPercent()
        {
            CombatRngCounter++;
            unchecked
            {
                uint h = (uint)(RunSeed * 73856093) ^ (uint)(CurrentTurn * 19349663) ^ (uint)(CombatRngCounter * 83492791);
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return (int)(h % 100u);
            }
        }

        public bool HasObservedThorns(string unitId)
        {
            if (string.IsNullOrEmpty(unitId) || ObservedThornsUnitIds == null) return false;
            for (int i = 0; i < ObservedThornsUnitIds.Count; i++)
            {
                if (ObservedThornsUnitIds[i] == unitId) return true;
            }
            return false;
        }

        public void RecordObservedThorns(string unitId)
        {
            if (string.IsNullOrEmpty(unitId) || HasObservedThorns(unitId)) return;
            ObservedThornsUnitIds.Add(unitId);
        }

        public bool HasObservedBacklineAttacker(string unitId)
        {
            if (string.IsNullOrEmpty(unitId) || ObservedBacklineAttackerIds == null) return false;
            for (int i = 0; i < ObservedBacklineAttackerIds.Count; i++)
            {
                if (ObservedBacklineAttackerIds[i] == unitId) return true;
            }
            return false;
        }

        public void RecordObservedBacklineAttacker(string unitId)
        {
            if (string.IsNullOrEmpty(unitId) || HasObservedBacklineAttacker(unitId)) return;
            ObservedBacklineAttackerIds.Add(unitId);
        }

        public int GetExecutionerStack(string unitId)
        {
            if (string.IsNullOrEmpty(unitId) || ExecutionerBonusStacks == null) return 0;
            return ExecutionerBonusStacks.TryGetValue(unitId, out int stacks) ? stacks : 0;
        }

        public void AddExecutionerStack(string unitId)
        {
            if (string.IsNullOrEmpty(unitId) || ExecutionerBonusStacks == null) return;
            ExecutionerBonusStacks[unitId] = GetExecutionerStack(unitId) + 1;
        }

        public int GetChainRelayAtkStack(string unitId)
        {
            if (string.IsNullOrEmpty(unitId) || ChainRelayAtkStacks == null) return 0;
            return ChainRelayAtkStacks.TryGetValue(unitId, out int stacks) ? stacks : 0;
        }

        public void AddChainRelayAtkStack(string unitId)
        {
            if (string.IsNullOrEmpty(unitId) || ChainRelayAtkStacks == null) return;
            ChainRelayAtkStacks[unitId] = GetChainRelayAtkStack(unitId) + 1;
        }

        public bool HasArcaneDefBreak(string unitId)
        {
            if (string.IsNullOrEmpty(unitId) || ArcaneDefBreakTurns == null) return false;
            return ArcaneDefBreakTurns.TryGetValue(unitId, out int turns) && turns > 0;
        }

        public void ApplyArcaneDefBreak(string unitId, int turns = 2)
        {
            if (string.IsNullOrEmpty(unitId) || ArcaneDefBreakTurns == null) return;
            ArcaneDefBreakTurns[unitId] = Math.Max(turns, ArcaneDefBreakTurns.TryGetValue(unitId, out int cur) ? cur : 0);
        }

        public void TickArcaneDefBreaks()
        {
            if (ArcaneDefBreakTurns == null || ArcaneDefBreakTurns.Count == 0) return;
            var keys = new List<string>(ArcaneDefBreakTurns.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                string k = keys[i];
                int rem = ArcaneDefBreakTurns[k] - 1;
                if (rem <= 0) ArcaneDefBreakTurns.Remove(k);
                else ArcaneDefBreakTurns[k] = rem;
            }
        }

        public void TrackShieldPeak(string unitId, int currentShield)
        {
            if (string.IsNullOrEmpty(unitId) || ShieldPeakBeforeBreak == null) return;
            if (currentShield <= 0) return;
            int prev = ShieldPeakBeforeBreak.TryGetValue(unitId, out int p) ? p : 0;
            if (currentShield > prev)
            {
                ShieldPeakBeforeBreak[unitId] = currentShield;
            }
        }

        public int ConsumeShieldPeak(string unitId)
        {
            if (string.IsNullOrEmpty(unitId) || ShieldPeakBeforeBreak == null) return 0;
            int peak = ShieldPeakBeforeBreak.TryGetValue(unitId, out int p) ? p : 0;
            ShieldPeakBeforeBreak.Remove(unitId);
            return peak;
        }

        public void RecordRelicImpact(RelicType relic, int damage = 0, int heal = 0, int shield = 0, int energy = 0, int triggers = 1)
        {
            if (relic == RelicType.None) return;
            if (RelicStats == null) RelicStats = new Dictionary<RelicType, RelicCombatStat>();
            if (!RelicStats.TryGetValue(relic, out var stat) || stat == null)
            {
                stat = new RelicCombatStat();
                RelicStats[relic] = stat;
            }
            stat.Add(damage, heal, shield, energy, triggers);
        }

        public RelicCombatStat GetRelicStat(RelicType relic)
        {
            if (relic == RelicType.None || RelicStats == null) return null;
            return RelicStats.TryGetValue(relic, out var stat) ? stat : null;
        }

        /// <summary>
        /// Kiểm tra phe người chơi có sở hữu một Di vật nhất định không (không dùng LINQ)
        /// </summary>
        public bool HasRelic(RelicType relic)
        {
            if (ActiveRelics == null) return false;
            for (int i = 0; i < ActiveRelics.Count; i++)
            {
                if (ActiveRelics[i] == relic) return true;
            }
            return false;
        }

        // --- Các hàm truy vấn nhanh cho AI Observation (GDD Mục 15) ---

        public IEnumerable<UnitState> GetAliveUnits(TeamSide team)
        {
            return Units.Where(u => u.Team == team && u.IsAlive);
        }

        public IEnumerable<UnitState> GetEnemiesOf(UnitState unit)
        {
            TeamSide enemySide = unit.Team == TeamSide.Player ? TeamSide.Enemy : TeamSide.Player;
            return GetAliveUnits(enemySide);
        }

        public IEnumerable<UnitState> GetAlliesOf(UnitState unit, bool includeSelf = false)
        {
            return GetAliveUnits(unit.Team).Where(u => includeSelf || u.InstanceId != unit.InstanceId);
        }

        /// <summary>
        /// Kiểm tra xem hàng Front của một phe còn ai sống sót để che chắn cho hàng sau không (GDD Mục 9)
        /// Không dùng LINQ để tránh GC Allocation trong vòng lặp lọc mục tiêu
        /// </summary>
        public bool HasAliveFrontline(TeamSide team)
        {
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u != null && u.Team == team && u.IsAlive && u.Position.Row == RowType.Front)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Tìm hàng đầu tiên còn kẻ địch sống sót của phe địch (Front -> Mid -> Back).
        /// Trả về false nếu phe địch không còn ai sống.
        /// </summary>
        public bool TryGetFrontmostOccupiedRow(TeamSide targetTeam, out RowType frontmostRow)
        {
            frontmostRow = RowType.Front;
            int minRow = int.MaxValue;
            if (Units == null) return false;

            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u != null && u.Team == targetTeam && u.IsAlive)
                {
                    int r = (int)u.Position.Row;
                    if (r < minRow)
                    {
                        minRow = r;
                    }
                }
            }

            if (minRow == int.MaxValue) return false;
            frontmostRow = (RowType)minRow;
            return true;
        }

        /// <summary>
        /// Lấy toàn bộ kẻ địch còn sống nằm ở hàng đầu tiên có quân (Front -> Mid -> Back).
        /// Dùng cho kỹ năng quét hàng như Crimson Cleave của Roy.
        /// </summary>
        public List<UnitState> GetFrontmostEnemyRowTargets(TeamSide attackerTeam)
        {
            var results = new List<UnitState>();
            TeamSide enemyTeam = attackerTeam == TeamSide.Player ? TeamSide.Enemy : TeamSide.Player;
            if (!TryGetFrontmostOccupiedRow(enemyTeam, out RowType frontRow))
            {
                return results;
            }

            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u != null && u.Team == enemyTeam && u.IsAlive && u.Position.Row == frontRow)
                {
                    results.Add(u);
                }
            }
            return results;
        }

        /// <summary>
        /// Kiểm tra một mục tiêu có đang bị đồng đội còn sống che chắn ở phía trước trong cùng làn (Column) hay không.
        /// Quy tắc lưới 3x3: RowType.Front (0) đứng trước Mid (1) đứng trước Back (2).
        /// Không dùng LINQ để tránh cấp phát bộ nhớ trong vòng lặp AI.
        /// </summary>
        public bool IsBlockedByFrontAlly(UnitState target)
        {
            if (target == null || Units == null) return false;

            int targetRow = (int)target.Position.Row;
            int targetCol = target.Position.Column;
            for (int i = 0; i < Units.Count; i++)
            {
                var other = Units[i];
                if (other != null &&
                    other.IsAlive &&
                    other.Team == target.Team &&
                    other.InstanceId != target.InstanceId &&
                    other.Position.Column == targetCol &&
                    (int)other.Position.Row < targetRow)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Tìm đồng đội còn sống đứng ở vị trí đầu làn nhất (Row nhỏ nhất) đang che chắn phía trước mục tiêu cùng Column.
        /// Trả về null nếu không có ai che chắn phía trước.
        /// </summary>
        public UnitState GetBlockerInFront(UnitState target)
        {
            if (target == null || Units == null) return null;

            int targetRow = (int)target.Position.Row;
            int targetCol = target.Position.Column;
            UnitState frontMostBlocker = null;
            int minRow = int.MaxValue;

            for (int i = 0; i < Units.Count; i++)
            {
                var other = Units[i];
                if (other != null &&
                    other.IsAlive &&
                    other.Team == target.Team &&
                    other.InstanceId != target.InstanceId &&
                    other.Position.Column == targetCol)
                {
                    int otherRow = (int)other.Position.Row;
                    if (otherRow < targetRow && otherRow < minRow)
                    {
                        minRow = otherRow;
                        frontMostBlocker = other;
                    }
                }
            }

            return frontMostBlocker;
        }

        /// <summary>
        /// Đếm số đồng đội còn sống đứng phía sau unit này trong cùng làn (Column).
        /// Đồng thời xác định xem phía sau có đơn vị ưu tiên cao (Medic, Mage, Ranger hoặc đứng ở RowType.Back) hay không.
        /// </summary>
        public int CountProtectedTeammatesBehind(UnitState unit, out bool protectsPriorityBackliner)
        {
            protectsPriorityBackliner = false;
            if (unit == null || !unit.IsAlive || Units == null) return 0;

            int unitRow = (int)unit.Position.Row;
            int unitCol = unit.Position.Column;
            int count = 0;

            for (int i = 0; i < Units.Count; i++)
            {
                var other = Units[i];
                if (other != null &&
                    other.IsAlive &&
                    other.Team == unit.Team &&
                    other.InstanceId != unit.InstanceId &&
                    other.Position.Column == unitCol &&
                    (int)other.Position.Row > unitRow)
                {
                    count++;
                    if (other.Position.Row == RowType.Back ||
                        other.Role == UnitRole.Medic ||
                        other.Role == UnitRole.Mage ||
                        other.Role == UnitRole.Ranger)
                    {
                        protectsPriorityBackliner = true;
                    }
                }
            }

            return count;
        }

        /// <summary>
        /// Lấy thứ tự hành động trong Phase 2 dựa theo Speed từ cao xuống thấp
        /// </summary>
        public List<UnitState> GetTurnOrderQueue()
        {
            var queue = new List<UnitState>();
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u != null && u.IsAlive)
                {
                    queue.Add(u);
                }
            }

            queue.Sort((a, b) =>
            {
                int speedCmp = b.Speed.CompareTo(a.Speed);
                if (speedCmp != 0) return speedCmp;
                return a.Team.CompareTo(b.Team); // Ưu tiên Player nếu đồng tốc
            });

            return queue;
        }

        public void AppendLog(string message)
        {
            CombatLog.Add($"[T{CurrentTurn}] {message}");
        }

        public void EnqueueEvent(CombatEvent evt)
        {
            if (evt == null) return;
            EventQueue.Enqueue(evt);
            if (!string.IsNullOrEmpty(evt.Description))
            {
                AppendLog(evt.Description);
            }
        }

        public string GetObjectiveSummary()
        {
            return "ASSAULT (Eliminate all enemies)";
        }
    }
}