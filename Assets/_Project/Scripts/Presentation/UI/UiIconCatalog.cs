using System.Collections.Generic;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Roguelite;
using UnityEngine;

namespace CrownlessWarband.Presentation.UI
{
    /// <summary>
    /// Nạp và cache toàn bộ bộ icon pixel-art (16 Skill Tree, 9 Relic, 7 Single-Stat, 16 Combat Skills, Status, HUD &amp; Misc) từ Resources/UI/Icons/.
    /// </summary>
    public static class UiIconCatalog
    {
        private const string SkillsRoot = "UI/Icons/Skills/";
        private const string CombatSkillsRoot = "UI/Icons/CombatSkills/";
        private const string StatusRoot = "UI/Icons/Status/";
        private const string HudRoot = "UI/Icons/Hud/";
        private const string SocketsRoot = "UI/Icons/Sockets/";
        private const string MapTypesRoot = "UI/Icons/MapTypes/";
        private const string SummaryRoot = "UI/Icons/Summary/";
        private const string RelicsRoot = "UI/Icons/Relics/";
        private const string StatsRoot = "UI/Icons/Stats/";
        private const string ShopRoot = "UI/Icons/Shop/";
        private const string MiscRoot = "UI/Icons/Misc/";
        private const string SkillTreeRoot = "UI/SkillTree/";

        private static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>(40);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCaches()
        {
            _cache.Clear();
        }

        public static Sprite GetSkillIcon(MetaSkillId id)
        {
            MetaSkillDefinition def = MetaSkillCatalog.Get(id);
            if (def == null || string.IsNullOrEmpty(def.Code))
            {
                return null;
            }
            return LoadCachedPixelSprite($"{SkillsRoot}Skill_{def.Code}");
        }

        public static Sprite GetRelicIcon(RelicType relic)
        {
            if (relic == RelicType.None) return null;
            return LoadCachedPixelSprite($"{RelicsRoot}Relic_{relic}");
        }

        public static Sprite GetStatUpgradeIcon(UpgradeRewardType rewardType)
        {
            switch (rewardType)
            {
                case UpgradeRewardType.BoostGuardianMaxHp:
                case UpgradeRewardType.BoostVanguardMaxHp:
                case UpgradeRewardType.BoostMedicMaxHp:
                    return LoadCachedPixelSprite($"{StatsRoot}Stat_MaxHp");

                case UpgradeRewardType.BoostVanguardAttack:
                case UpgradeRewardType.BoostMageAttack:
                case UpgradeRewardType.BoostRangerAttack:
                    return LoadCachedPixelSprite($"{StatsRoot}Stat_Attack");

                case UpgradeRewardType.BoostGuardianDefense:
                    return LoadCachedPixelSprite($"{StatsRoot}Stat_Defense");

                case UpgradeRewardType.BoostMageEnergy:
                    return LoadCachedPixelSprite($"{StatsRoot}Stat_Energy");

                case UpgradeRewardType.BoostRangerSpeed:
                    return LoadCachedPixelSprite($"{StatsRoot}Stat_Speed");

                case UpgradeRewardType.BoostMedicHealPower:
                    return LoadCachedPixelSprite($"{StatsRoot}Stat_HealPower");

                case UpgradeRewardType.TeamHeal30Percent:
                    return LoadCachedPixelSprite($"{StatsRoot}Stat_TeamHeal");

                default:
                    return null;
            }
        }

        public static Sprite GetStatShardIcon(RewardTier tier)
        {
            switch (tier)
            {
                case RewardTier.Diamond: return LoadCachedPixelSprite($"{StatsRoot}StatShard_Diamond");
                case RewardTier.Gold:    return LoadCachedPixelSprite($"{StatsRoot}StatShard_Gold");
                default:                 return LoadCachedPixelSprite($"{StatsRoot}StatShard_Silver");
            }
        }

        public static Sprite GetTierSocketSprite(RewardTier tier)
        {
            Vector4 socketBorder = new Vector4(34f, 34f, 34f, 34f);
            switch (tier)
            {
                case RewardTier.Diamond: return LoadCachedPixelSprite($"{SocketsRoot}Socket_RelicDiamond", FilterMode.Bilinear, socketBorder);
                case RewardTier.Gold:    return LoadCachedPixelSprite($"{SocketsRoot}Socket_RelicGold", FilterMode.Bilinear, socketBorder);
                default:                 return LoadCachedPixelSprite($"{SocketsRoot}Socket_RelicSilver", FilterMode.Bilinear, socketBorder);
            }
        }

        public static Sprite GetSupplySocketSprite()
        {
            return LoadCachedPixelSprite($"{SocketsRoot}Socket_SupplyPurple", FilterMode.Bilinear, new Vector4(34f, 34f, 34f, 34f));
        }

        public static Sprite GetGoldCoinIcon()
        {
            return LoadCachedPixelSprite($"{ShopRoot}Icon_GoldCoin", FilterMode.Bilinear);
        }

        public static Sprite GetShopMerchantPortrait()
        {
            return LoadCachedPixelSprite($"{ShopRoot}Shop_Merchant", FilterMode.Bilinear);
        }

        public static Sprite GetShopTeamHealIcon()
        {
            return LoadCachedPixelSprite($"{ShopRoot}Shop_TeamHeal", FilterMode.Bilinear);
        }

        public static Sprite GetShopReviveHeroIcon()
        {
            return LoadCachedPixelSprite($"{ShopRoot}Shop_ReviveHero", FilterMode.Bilinear);
        }

        public static Sprite GetShopTeamStatShardIcon()
        {
            return LoadCachedPixelSprite($"{ShopRoot}Shop_TeamStatShard", FilterMode.Bilinear);
        }

        public static Sprite GetUpgradeRewardIcon(RewardOption option)
        {
            if (option == null) return null;
            if (option.RewardType == UpgradeRewardType.GrantRelic || option.GrantedRelic != RelicType.None)
            {
                return GetRelicIcon(option.GrantedRelic);
            }
            if (option.RewardType == UpgradeRewardType.TeamHeal30Percent)
            {
                return GetShopTeamHealIcon() ?? GetStatUpgradeIcon(option.RewardType);
            }
            if (option.RewardType == UpgradeRewardType.ReviveFallenHero)
            {
                return GetShopReviveHeroIcon() ?? GetStatUpgradeIcon(UpgradeRewardType.TeamHeal30Percent);
            }
            if (option.RewardType == UpgradeRewardType.BoostTeamAllStats)
            {
                return GetShopTeamStatShardIcon() ?? GetStatShardIcon(RewardTier.Diamond);
            }
            return GetStatShardIcon(option.Tier) ?? GetStatUpgradeIcon(option.RewardType);
        }

        public static Sprite GetCrownShardIcon()
        {
            return LoadCachedPixelSprite($"{MiscRoot}Icon_CrownShard");
        }

        public static Sprite GetFormationIcon()
        {
            return LoadCachedPixelSprite($"{MiscRoot}Icon_Formation");
        }

        public static Sprite GetSkillTreeBackdrop()
        {
            return LoadCachedPixelSprite($"{SkillTreeRoot}SkillTree_Backdrop");
        }

        public static Sprite GetCombatSkillIcon(SkillInstance skill)
        {
            if (skill == null) return null;

            if (!string.IsNullOrEmpty(skill.SkillId))
            {
                Sprite direct = LoadCachedPixelSprite($"{CombatSkillsRoot}CombatSkill_{skill.SkillId}");
                if (direct != null) return direct;
            }

            switch (skill.EffectType)
            {
                case SkillEffectType.ProtectAlly:
                    return LoadCachedPixelSprite($"{CombatSkillsRoot}CombatSkill_p_g_s1");
                case SkillEffectType.Shield:
                    return LoadCachedPixelSprite($"{CombatSkillsRoot}CombatSkill_p_g_s2");
                case SkillEffectType.Heal:
                    return LoadCachedPixelSprite($"{CombatSkillsRoot}CombatSkill_p_med_s1");
                case SkillEffectType.Mark:
                    return LoadCachedPixelSprite($"{CombatSkillsRoot}CombatSkill_p_r_s1");
                case SkillEffectType.Stun:
                    return LoadCachedPixelSprite(skill.CanTargetBackline
                        ? $"{CombatSkillsRoot}CombatSkill_p_m_s1"
                        : $"{CombatSkillsRoot}CombatSkill_p_v_s1");
                case SkillEffectType.ExecuteDamage:
                    return LoadCachedPixelSprite(skill.CanTargetBackline
                        ? $"{CombatSkillsRoot}CombatSkill_p_r_ult"
                        : $"{CombatSkillsRoot}CombatSkill_p_v_basic");
                default:
                    if (skill.TargetType == SkillTargetType.AllEnemies)
                    {
                        return LoadCachedPixelSprite($"{CombatSkillsRoot}CombatSkill_p_m_ult");
                    }
                    if (!skill.CanTargetBackline)
                    {
                        return LoadCachedPixelSprite($"{CombatSkillsRoot}CombatSkill_generic_melee");
                    }
                    if (!string.IsNullOrEmpty(skill.SkillId) &&
                        (skill.SkillId.IndexOf("_m", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                         skill.SkillId.IndexOf("_c", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                         skill.SkillId.IndexOf("void", System.StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        return LoadCachedPixelSprite($"{CombatSkillsRoot}CombatSkill_generic_magic");
                    }
                    return LoadCachedPixelSprite($"{CombatSkillsRoot}CombatSkill_generic_ranged");
            }
        }

        public static Sprite GetStatusIcon(string statusKey)
        {
            if (string.IsNullOrEmpty(statusKey)) return null;
            return LoadCachedPixelSprite($"{StatusRoot}Status_{statusKey}");
        }

        public static Sprite GetHudButtonIcon(string buttonKey)
        {
            if (string.IsNullOrEmpty(buttonKey)) return null;
            return LoadCachedPixelSprite($"{HudRoot}Btn_{buttonKey}");
        }

        public static Sprite GetSocketFrame(string socketKey)
        {
            if (string.IsNullOrEmpty(socketKey)) return null;
            return LoadCachedPixelSprite($"{SocketsRoot}Socket_{socketKey}");
        }

        public static Sprite GetMapNodeTypeIcon(CampaignNodeType nodeType)
        {
            switch (nodeType)
            {
                case CampaignNodeType.Combat:      return LoadCachedPixelSprite($"{MapTypesRoot}MapType_Combat");
                case CampaignNodeType.EliteCombat: return LoadCachedPixelSprite($"{MapTypesRoot}MapType_Elite");
                case CampaignNodeType.Shop:        return LoadCachedPixelSprite($"{MapTypesRoot}MapType_Shop");
                case CampaignNodeType.Event:       return LoadCachedPixelSprite("UI/CampaignMap/Nodes/MapNode_Event");
                case CampaignNodeType.Recovery:    return LoadCachedPixelSprite($"{MapTypesRoot}MapType_Recovery");
                case CampaignNodeType.Boss:        return LoadCachedPixelSprite($"{MapTypesRoot}MapType_Boss");
                default:                           return LoadCachedPixelSprite($"{MapTypesRoot}MapType_Shop");
            }
        }

        public static Sprite GetSummaryStatIcon(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            return LoadCachedPixelSprite($"{SummaryRoot}{key}");
        }

        private static Sprite LoadCachedPixelSprite(string resourcePath, FilterMode filterMode = FilterMode.Point, Vector4 border = default)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;

            Sprite cached;
            if (_cache.TryGetValue(resourcePath, out cached) && cached != null)
            {
                return cached;
            }

            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null || tex.width <= 0 || tex.height <= 0)
            {
                Sprite directSprite = Resources.Load<Sprite>(resourcePath);
                if (directSprite != null)
                {
                    _cache[resourcePath] = directSprite;
                    return directSprite;
                }
                return null;
            }

            tex.filterMode = filterMode;
            tex.wrapMode = TextureWrapMode.Clamp;

            Sprite created = border != Vector4.zero
                ? Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0u,
                    SpriteMeshType.FullRect,
                    border)
                : Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f);
            created.name = $"IconSprite_{tex.name}";
            _cache[resourcePath] = created;
            return created;
        }
    }
}
