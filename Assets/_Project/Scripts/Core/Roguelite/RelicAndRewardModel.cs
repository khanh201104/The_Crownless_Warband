using System;

namespace CrownlessWarband.Core.Roguelite
{
    /// <summary>
    /// 3 bậc độ hiếm của Di vật và Mảnh Chỉ Số (Bạc -> Vàng -> Kim Cương).
    /// - Quái Thường -> Bạc
    /// - Quái Tinh Anh -> Vàng
    /// - Quái Boss -> Kim Cương
    /// </summary>
    public enum RewardTier
    {
        Silver = 0,
        Gold = 1,
        Diamond = 2
    }

    /// <summary>
    /// Hệ thống 18 Di vật (6 Bạc • 6 Vàng • 6 Kim Cương) — đã loại bỏ hoàn toàn Di vật bị nguyền.
    /// </summary>
    public enum RelicType
    {
        None = 0,

        // BẬC BẠC (6 — Rơi từ Quái Thường)
        VampiricFang = 1,
        EmergencyProtocol = 2,
        IronBulwark = 3,
        ManaWellspring = 4,
        HuntersQuiver = 5,
        BattlefieldRhythm = 6,

        // BẬC VÀNG (6 — Rơi từ Quái Tinh Anh)
        AegisThorns = 7,
        ShatterFrost = 8,
        ChainRelay = 9,
        ArcaneOverload = 10,
        ExecutionerSeal = 11,
        RadiantSanctuary = 12,

        // BẬC KIM CƯƠNG (6 — Rơi từ Quái Boss)
        AegisDetonation = 13,
        FrostbiteNexus = 14,
        ChronoEcho = 15,
        PhoenixStandard = 16,
        CrownbreakersEdge = 17,
        WarbandAscendancy = 18
    }

    /// <summary>
    /// Tra cứu bậc độ hiếm và danh sách 18 Di vật theo từng bậc (Zero-GC static arrays).
    /// </summary>
    public static class RelicTierCatalog
    {
        public static readonly RelicType[] SilverRelics =
        {
            RelicType.VampiricFang,
            RelicType.EmergencyProtocol,
            RelicType.IronBulwark,
            RelicType.ManaWellspring,
            RelicType.HuntersQuiver,
            RelicType.BattlefieldRhythm
        };

        public static readonly RelicType[] GoldRelics =
        {
            RelicType.AegisThorns,
            RelicType.ShatterFrost,
            RelicType.ChainRelay,
            RelicType.ArcaneOverload,
            RelicType.ExecutionerSeal,
            RelicType.RadiantSanctuary
        };

        public static readonly RelicType[] DiamondRelics =
        {
            RelicType.AegisDetonation,
            RelicType.FrostbiteNexus,
            RelicType.ChronoEcho,
            RelicType.PhoenixStandard,
            RelicType.CrownbreakersEdge,
            RelicType.WarbandAscendancy
        };

        public static readonly RelicType[] AllRelics =
        {
            RelicType.VampiricFang,
            RelicType.EmergencyProtocol,
            RelicType.IronBulwark,
            RelicType.ManaWellspring,
            RelicType.HuntersQuiver,
            RelicType.BattlefieldRhythm,
            RelicType.AegisThorns,
            RelicType.ShatterFrost,
            RelicType.ChainRelay,
            RelicType.ArcaneOverload,
            RelicType.ExecutionerSeal,
            RelicType.RadiantSanctuary,
            RelicType.AegisDetonation,
            RelicType.FrostbiteNexus,
            RelicType.ChronoEcho,
            RelicType.PhoenixStandard,
            RelicType.CrownbreakersEdge,
            RelicType.WarbandAscendancy
        };

        public static RewardTier GetTier(RelicType relic)
        {
            switch (relic)
            {
                case RelicType.VampiricFang:
                case RelicType.EmergencyProtocol:
                case RelicType.IronBulwark:
                case RelicType.ManaWellspring:
                case RelicType.HuntersQuiver:
                case RelicType.BattlefieldRhythm:
                    return RewardTier.Silver;

                case RelicType.AegisThorns:
                case RelicType.ShatterFrost:
                case RelicType.ChainRelay:
                case RelicType.ArcaneOverload:
                case RelicType.ExecutionerSeal:
                case RelicType.RadiantSanctuary:
                    return RewardTier.Gold;

                case RelicType.AegisDetonation:
                case RelicType.FrostbiteNexus:
                case RelicType.ChronoEcho:
                case RelicType.PhoenixStandard:
                case RelicType.CrownbreakersEdge:
                case RelicType.WarbandAscendancy:
                    return RewardTier.Diamond;

                default:
                    return RewardTier.Silver;
            }
        }

        public static RelicType[] GetPoolForTier(RewardTier tier)
        {
            switch (tier)
            {
                case RewardTier.Gold:    return GoldRelics;
                case RewardTier.Diamond: return DiamondRelics;
                default:                 return SilverRelics;
            }
        }

        public static RewardTier GetTierForNodeType(CampaignNodeType nodeType, int floorIndex = 0)
        {
            switch (nodeType)
            {
                case CampaignNodeType.Boss:        return RewardTier.Diamond;
                case CampaignNodeType.EliteCombat: return RewardTier.Gold;
                case CampaignNodeType.Event:       return RewardTier.Silver;
                default:                           return RewardTier.Silver;
            }
        }

        private static readonly int[] ShopSilverOdds = { 100, 90, 85, 79, 68, 65, 62, 59, 56, 53, 50 };
        private static readonly int[] ShopGoldOdds   = {   0, 10, 15, 20, 30, 31, 32, 33, 34, 35, 35 };
        private static readonly int[] ShopDiamondOdds= {   0,  0,  0,  1,  2,  4,  6,  8, 10, 12, 15 };

        public static void GetShopLevelAndOdds(
            int bossesDefeated,
            out int shopLevel,
            out int silverPct,
            out int goldPct,
            out int diamondPct)
        {
            shopLevel = Math.Min(10, Math.Max(0, bossesDefeated));
            silverPct = ShopSilverOdds[shopLevel];
            goldPct = ShopGoldOdds[shopLevel];
            diamondPct = ShopDiamondOdds[shopLevel];
        }

        public static int GetShopRelicGoldPrice(RewardTier tier)
        {
            switch (tier)
            {
                case RewardTier.Diamond: return 260;
                case RewardTier.Gold:    return 165;
                default:                 return 95;
            }
        }

        public static int GetShopStatShardGoldPrice(RewardTier tier)
        {
            switch (tier)
            {
                case RewardTier.Diamond: return 160;
                case RewardTier.Gold:    return 100;
                default:                 return 55;
            }
        }

        public static int GetShopTeamHealGoldPrice() => 50;

        public static int GetShopReviveHeroGoldPrice() => 90;

        public const int ShopTeamAllStatsPercent = 10;

        /// <summary>
        /// Giá Mảnh Cường Hóa Chiến Đoàn ở Kệ 2: Khởi điểm 120 Vàng, gấp đôi sau mỗi lần mua trong cùng 1 Run (120 -> 240 -> 480 -> 960...).
        /// </summary>
        public static int GetShopTeamAllStatsGoldPrice(int purchaseCount)
        {
            int clamped = Math.Min(Math.Max(0, purchaseCount), 12);
            return 120 * (1 << clamped);
        }

        /// <summary>
        /// Reroll bảng chọn phần thưởng sau trận: Lượt 1 miễn phí (0 Vàng), từ lượt 2 tăng theo cấp số nhân (25 -> 50 -> 100 -> 200...).
        /// </summary>
        public static int GetRewardRerollGoldCost(int rerollCount)
        {
            if (rerollCount <= 0) return 0;
            return 25 * (1 << Math.Min(rerollCount - 1, 10));
        }

        /// <summary>
        /// Reroll Kệ 1 trong Shop trong một lần ghé thăm: tăng tuyến tính (25 -> 45 -> 65 -> 85...).
        /// </summary>
        public static int GetShopRerollGoldCost(int shopRerollCount)
        {
            return 25 + (Math.Max(0, shopRerollCount) * 20);
        }
    }

    /// <summary>
    /// Thống kê tác động thực tế của một Di vật trong trận chiến (hiển thị khi người chơi nhấn vào icon Di vật).
    /// </summary>
    [Serializable]
    public class RelicCombatStat
    {
        public int TriggerCount;
        public int DamageContribution;
        public int HealContribution;
        public int ShieldContribution;
        public int EnergyContribution;

        public void Add(int damage = 0, int heal = 0, int shield = 0, int energy = 0, int triggers = 1)
        {
            TriggerCount += triggers;
            DamageContribution += damage;
            HealContribution += heal;
            ShieldContribution += shield;
            EnergyContribution += energy;
        }
    }

    /// <summary>
    /// Phần thưởng nâng cấp trong Run (10 Mảnh Chỉ Số đơn tướng + GrantRelic — đã bỏ Mảnh Chỉ Số toàn đội).
    /// Tất cả gói chỉ số reset khi bắt đầu Run mới.
    /// </summary>
    public enum UpgradeRewardType
    {
        TeamHeal30Percent = 0,
        BoostGuardianDefense = 1,
        BoostGuardianMaxHp = 2,
        BoostVanguardAttack = 3,
        BoostVanguardMaxHp = 4,
        BoostMageAttack = 5,
        BoostMageEnergy = 6,
        BoostRangerAttack = 7,
        BoostRangerSpeed = 8,
        BoostMedicHealPower = 9,
        BoostMedicMaxHp = 10,
        GrantRelic = 11,
        ReviveFallenHero = 12,
        BoostTeamAllStats = 13
    }

    /// <summary>
    /// Tùy chọn phần thưởng sau trận hoặc vật phẩm trong Shop (Vàng).
    /// </summary>
    [Serializable]
    public class RewardOption
    {
        public string RewardId;
        public string Title;
        public string Description;
        public UpgradeRewardType RewardType;
        public RelicType GrantedRelic;
        public RewardTier Tier = RewardTier.Silver;
        public int HpCostPercent = 0;
        public int GoldCost = 0;

        public RewardOption() { }

        public RewardOption(
            string rewardId,
            string title,
            string description,
            UpgradeRewardType rewardType,
            RelicType grantedRelic = RelicType.None,
            int hpCostPercent = 0,
            RewardTier tier = RewardTier.Silver,
            int goldCost = 0)
        {
            RewardId = rewardId;
            Title = title;
            Description = description;
            RewardType = rewardType;
            GrantedRelic = grantedRelic;
            HpCostPercent = hpCostPercent;
            GoldCost = goldCost;
            Tier = grantedRelic != RelicType.None ? RelicTierCatalog.GetTier(grantedRelic) : tier;
        }
    }
}
