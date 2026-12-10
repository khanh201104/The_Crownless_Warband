using System;
using CrownlessWarband.Core.AI;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Roguelite;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CrownlessWarband.Presentation.UI
{
    /// <summary>
    /// Component bắt sự kiện hover pointer gọn nhẹ (zero-GC) cho Tooltip trên Battle HUD.
    /// </summary>
    public sealed class UiHoverTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action OnEnter;
        public Action OnExit;

        public void OnPointerEnter(PointerEventData eventData)
        {
            OnEnter?.Invoke();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            OnExit?.Invoke();
        }
    }

    /// <summary>
    /// Kho mô tả tiếng Việt chuẩn xác cho Kỹ năng, Di vật (giữ tên riêng tiếng Anh), Trạng thái và Vai trò.
    /// </summary>
    public static class BattleUiDescriptions
    {
        public static string GetSkillCategoryLabelVi(SkillInstance skill)
        {
            if (skill == null) return string.Empty;
            switch (skill.Category)
            {
                case SkillCategory.Support: return "Hỗ trợ";
                case SkillCategory.Ranged:  return "Tầm xa";
                default:                    return "Cận chiến";
            }
        }

        public static string GetSkillCategoryRichBadgeVi(SkillInstance skill)
        {
            if (skill == null) return string.Empty;
            switch (skill.Category)
            {
                case SkillCategory.Support: return "<color=#66EE88><b>[Hỗ trợ]</b></color>";
                case SkillCategory.Ranged:  return "<color=#62E0FF><b>[Tầm xa]</b></color>";
                default:                    return "<color=#F2994A><b>[Cận chiến]</b></color>";
            }
        }

        public static string GetSkillRangeRuleShortVi(SkillInstance skill)
        {
            if (skill == null) return string.Empty;
            switch (skill.Category)
            {
                case SkillCategory.Support:
                    if (skill.TargetType == SkillTargetType.Self) return "Áp dụng lên bản thân";
                    if (skill.TargetType == SkillTargetType.AllAllies) return "Áp dụng lên toàn bộ đồng đội còn sống";
                    return "Áp dụng lên đồng đội cùng phe";
                case SkillCategory.Ranged:
                    return skill.TargetType == SkillTargetType.AllEnemies
                        ? "Nhắm toàn bộ kẻ địch trên lưới 3×3"
                        : "Nhắm một mục tiêu địch trên lưới 3×3";
                default:
                    return skill.TargetType == SkillTargetType.EnemyRow
                        ? "Quét toàn bộ hàng đầu tiên còn kẻ địch (Trước → Giữa → Sau)"
                        : "Đánh một mục tiêu trực diện";
            }
        }

        public static string GetSkillDescriptionVi(SkillInstance skill)
        {
            if (skill == null) return string.Empty;
            string badge = GetSkillCategoryRichBadgeVi(skill);
            return $"{badge} {GetSkillDescriptionBodyVi(skill)}";
        }

        public static string GetSkillDescriptionBodyVi(SkillInstance skill)
        {
            if (skill == null) return string.Empty;

            switch (skill.SkillId)
            {
                case "p_g_basic":
                    return "Đánh một mục tiêu trực diện, gây <color=#FFD144>100% ATK</color> sát thương & hồi <color=#FFD144>+20 EN</color>.";
                case "p_g_s1":
                    return "Chắn đòn hộ đồng đội yếu nhất (ưu tiên đồng đội lộ tuyến) trong <color=#62E0FF>2 lượt</color>.";
                case "p_g_s2":
                    return "Tạo <color=#62E0FF>Giáp bằng 200% ATK</color> cho bản thân.";
                case "p_v_basic":
                    return "Đánh một mục tiêu trực diện, gây <color=#FFD144>100% ATK</color> sát thương & hồi <color=#FFD144>+20 EN</color>.";
                case "p_v_s1":
                    return "Đánh một mục tiêu trực diện, gây <color=#FFD144>120% ATK</color> sát thương & <color=#FFCC44>Choáng 1 lượt</color>.";
                case "p_v_ult":
                    return "Quét toàn bộ <color=#FF7866>hàng đầu tiên còn địch</color> (Trước → Giữa → Sau), gây <color=#FFD144>150% ATK</color> sát thương & hồi <color=#66EE88>35% sát thương gây ra</color> thành HP.";
                case "p_m_basic":
                    return "Bắn phép tới một mục tiêu địch trên lưới 3×3, gây <color=#FFD144>100% ATK</color> sát thương & hồi <color=#FFD144>+20 EN</color>.";
                case "p_m_s1":
                    return "Nhắm một mục tiêu trên lưới 3×3 địch, gây <color=#FFD144>130% ATK</color> sát thương & <color=#FFCC44>Choáng 1 lượt</color>.";
                case "p_m_ult":
                    return "Gây <color=#FFD144>180% ATK</color> sát thương lên <color=#FF7866>toàn bộ kẻ địch</color> trên lưới 3×3.";
                case "p_r_basic":
                    return "Bắn tên tới một mục tiêu địch trên lưới 3×3, gây <color=#FFD144>100% ATK</color> sát thương & hồi <color=#FFD144>+20 EN</color>.";
                case "p_r_s1":
                    return "Nhắm một mục tiêu trên lưới 3×3 địch, gây <color=#FFD144>110% ATK</color> sát thương & <color=#FF7070>Đánh Dấu (+25% sát thương nhận)</color>.";
                case "p_r_ult":
                    return "Bắn tỉa một mục tiêu trên lưới 3×3 địch, gây <color=#FFD144>220% ATK</color> sát thương (gây +50% nếu địch dưới 40% HP).";
                case "p_med_basic":
                    return "Chưởng quang tầm xa nhắm một mục tiêu địch trên lưới 3×3, gây <color=#FFD144>90% ATK</color> sát thương & hồi <color=#FFD144>+20 EN</color>.";
                case "p_med_s1":
                    return "Hồi <color=#66EE88>210% ATK</color> máu cho đồng đội thấp HP nhất.";
                case "p_med_ult":
                    return "Hồi <color=#66EE88>110% ATK</color> máu & tạo <color=#62E0FF>Giáp 55% ATK</color> cho <color=#66EE88>toàn bộ đồng đội còn sống</color>.";
            }

            string targetScopeText = skill.IsSupportSkill
                ? (skill.TargetType == SkillTargetType.Self
                    ? "bản thân"
                    : (skill.TargetType == SkillTargetType.AllAllies ? "toàn bộ đồng đội" : "đồng đội"))
                : (skill.TargetType == SkillTargetType.AllEnemies
                    ? "toàn bộ kẻ địch trên lưới 3×3"
                    : (skill.TargetType == SkillTargetType.EnemyRow
                        ? "hàng đầu tiên còn kẻ địch"
                        : (skill.IsRangedSkill
                            ? "một mục tiêu trên lưới 3×3"
                            : "một mục tiêu trực diện")));
            int pct = Mathf.RoundToInt(skill.PowerMultiplier * 100f);

            switch (skill.EffectType)
            {
                case SkillEffectType.Heal:
                    return $"Hồi <color=#66EE88>{pct}% ATK</color> máu cho {targetScopeText}.";
                case SkillEffectType.Shield:
                    return $"Tạo <color=#62E0FF>Giáp {pct}% ATK</color> cho {targetScopeText}.";
                case SkillEffectType.ProtectAlly:
                    return "Chắn đòn hộ đồng đội.";
                case SkillEffectType.Stun:
                    return $"Đánh {targetScopeText}, gây <color=#FFD144>{pct}% ATK</color> sát thương & <color=#FFCC44>Choáng 1 lượt</color>.";
                case SkillEffectType.Mark:
                    return $"Đánh {targetScopeText}, gây <color=#FFD144>{pct}% ATK</color> sát thương & <color=#FF7070>Đánh Dấu (+25% sát thương nhận)</color>.";
                case SkillEffectType.ExecuteDamage:
                    return $"Kết liễu {targetScopeText}: gây <color=#FFD144>{pct}% ATK</color> sát thương (tăng mạnh khi địch yếu máu).";
                case SkillEffectType.LifestealDamage:
                    return $"Đánh {targetScopeText}, gây <color=#FFD144>{pct}% ATK</color> sát thương & hồi <color=#66EE88>35% sát thương</color> thành HP.";
                default:
                    string energyNote = skill.Slot == SkillSlotType.BasicAttack ? ", hồi <color=#FFD144>+20 EN</color>" : string.Empty;
                    return $"Đánh {targetScopeText}, gây <color=#FFD144>{pct}% ATK</color> sát thương{energyNote}.";
            }
        }

        public static string GetRewardTierLabelVi(RewardTier tier)
        {
            switch (tier)
            {
                case RewardTier.Diamond: return "Bậc Kim Cương";
                case RewardTier.Gold:    return "Bậc Vàng";
                default:                 return "Bậc Bạc";
            }
        }

        public static Color GetRewardTierColor(RewardTier tier)
        {
            switch (tier)
            {
                case RewardTier.Diamond: return new Color(0.42f, 0.92f, 1.00f, 1f);
                case RewardTier.Gold:    return new Color(1.00f, 0.82f, 0.28f, 1f);
                default:                 return new Color(0.78f, 0.84f, 0.90f, 1f);
            }
        }

        public static string GetRewardTierHex(RewardTier tier)
        {
            switch (tier)
            {
                case RewardTier.Diamond: return "#6BEBFF";
                case RewardTier.Gold:    return "#FFD144";
                default:                 return "#C8D6E6";
            }
        }

        public static string GetRelicTitle(RelicType relic)
        {
            switch (relic)
            {
                case RelicType.VampiricFang:      return "Vampiric Fang";
                case RelicType.EmergencyProtocol: return "Emergency Protocol";
                case RelicType.IronBulwark:       return "Iron Bulwark";
                case RelicType.ManaWellspring:    return "Mana Wellspring";
                case RelicType.HuntersQuiver:     return "Hunter's Quiver";
                case RelicType.BattlefieldRhythm: return "Battlefield Rhythm";
                case RelicType.AegisThorns:       return "Aegis Thorns";
                case RelicType.ShatterFrost:      return "Shatter Frost";
                case RelicType.ChainRelay:        return "Chain Relay";
                case RelicType.ArcaneOverload:    return "Arcane Overload";
                case RelicType.ExecutionerSeal:   return "Executioner Seal";
                case RelicType.RadiantSanctuary:  return "Radiant Sanctuary";
                case RelicType.AegisDetonation:   return "Aegis Detonation";
                case RelicType.FrostbiteNexus:    return "Frostbite Nexus";
                case RelicType.ChronoEcho:        return "Chrono Echo";
                case RelicType.PhoenixStandard:   return "Phoenix Standard";
                case RelicType.CrownbreakersEdge: return "Crownbreaker's Edge";
                case RelicType.WarbandAscendancy: return "Warband Ascendancy";
                default:                          return relic.ToString();
            }
        }

        public static string GetRelicDescriptionVi(RelicType relic)
        {
            switch (relic)
            {
                // BẠC (6)
                case RelicType.VampiricFang:
                    return "Đòn cận chiến hồi máu bằng <color=#66EE88>15% sát thương</color> gây ra.";
                case RelicType.EmergencyProtocol:
                    return "<color=#66EE88>+45% hồi máu</color> cho đồng đội dưới <color=#FFD144>45% HP</color>.";
                case RelicType.IronBulwark:
                    return "Đầu trận, toàn bộ Hàng Trước nhận <color=#62E0FF>Giáp bằng 15% Max HP</color>.";
                case RelicType.ManaWellspring:
                    return "Đầu trận toàn đội <color=#FFD144>+15 EN</color>; đòn đánh cơ bản hồi thêm <color=#FFD144>+5 EN</color>.";
                case RelicType.HuntersQuiver:
                    return "Đòn tầm xa đơn mục tiêu gây thêm <color=#FFD144>+15% sát thương</color> lên Hàng Giữa/Sau.";
                case RelicType.BattlefieldRhythm:
                    return "Cuối mỗi lượt (từ Lượt 2), đồng đội thấp %HP nhất hồi <color=#66EE88>6% Max HP</color> & <color=#FFD144>+5 EN</color>.";

                // VÀNG (6)
                case RelicType.AegisThorns:
                    return "Khi có Giáp (hoặc được Arthur chắn đòn), phản lại <color=#62E0FF>60% DEF + 15% Giáp</color> hiện tại.";
                case RelicType.ShatterFrost:
                    return "Địch bị Choáng nhận thêm <color=#FFD144>+40% sát thương</color>; đồng đội gây Choáng hồi <color=#FFD144>+10 EN</color>.";
                case RelicType.ChainRelay:
                    return "Địch bị Đánh Dấu gục: truyền dấu, cả đội <color=#FFD144>+15 EN</color> & Celine <color=#FFD144>+15% ATK</color> hết trận.";
                case RelicType.ArcaneOverload:
                    return "Chiêu tốn <color=#62E0FF>≥20 EN</color> tăng <color=#FFD144>+25% sát thương / hồi máu</color> & giảm <color=#FF9966>10% DEF</color> địch 2 lượt.";
                case RelicType.ExecutionerSeal:
                    return "Hạ 1 kẻ địch: cả đội <color=#FFD144>+12 EN</color> & người hạ <color=#FFD144>+12% ATK</color> cộng dồn hết trận.";
                case RelicType.RadiantSanctuary:
                    return "Lượng hồi máu vượt Max HP chuyển <color=#62E0FF>100% thành Giáp trắng</color> (tối đa 35% Max HP).";

                // KIM CƯƠNG (6)
                case RelicType.AegisDetonation:
                    return "Khi Giáp trên đồng đội bị đánh vỡ, nổ gây <color=#6BEBFF>80% Giáp vừa vỡ</color> lên toàn bộ hàng đầu địch.";
                case RelicType.FrostbiteNexus:
                    return "Địch dính Choáng tự động bị <color=#FF7070>Đánh Dấu</color>; đánh mục tiêu vừa Choáng vừa Dấu gây <color=#FFD144>+50% sát thương</color>.";
                case RelicType.ChronoEcho:
                    return "<color=#6BEBFF>Ultimate đầu tiên</color> mỗi trận của mỗi tướng không tính Hồi chiêu & hoàn <color=#FFD144>50% EN</color>.";
                case RelicType.PhoenixStandard:
                    return "<color=#FFD144>1 lần/trận:</color> Chặn đòn kết liễu đầu tiên, hồi <color=#66EE88>40% Max HP</color>, <color=#62E0FF>Giáp 25% Max HP</color> & <color=#FFD144>+30 EN</color>.";
                case RelicType.CrownbreakersEdge:
                    return "Đánh địch <color=#FFD144>>70% HP</color> hoặc <color=#FF7866><35% HP</color> xuyên <color=#6BEBFF>40% DEF</color> & gây thêm <color=#FFD144>+25% sát thương</color>.";
                case RelicType.WarbandAscendancy:
                    return "Lượt 1 cả đội <color=#6BEBFF>+4 SPD</color> & chiêu đầu <color=#FFD144>-10 EN</color>; mỗi 3 chiêu toàn đội <color=#FFD144>+10% ATK & DEF</color> hết trận.";

                default:
                    return "Di vật kích hoạt suốt hành trình.";
            }
        }

        public static string FormatRelicCombatStatVi(RelicCombatStat stat)
        {
            if (stat == null || (stat.TriggerCount <= 0 && stat.DamageContribution <= 0 && stat.HealContribution <= 0 && stat.ShieldContribution <= 0 && stat.EnergyContribution <= 0))
            {
                return "<color=#B8A992>Chưa kích hoạt trong trận này.</color>";
            }

            var sb = new System.Text.StringBuilder();
            sb.Append($"<color=#FFD144><b>Thống kê trận này</b></color> (Kích hoạt: <b>{stat.TriggerCount}</b> lần)");
            if (stat.DamageContribution > 0) sb.Append($"\n• Sát thương đóng góp: <color=#FF9966><b>+{stat.DamageContribution}</b></color>");
            if (stat.HealContribution > 0)   sb.Append($"\n• Hồi máu đóng góp: <color=#66EE88><b>+{stat.HealContribution} HP</b></color>");
            if (stat.ShieldContribution > 0) sb.Append($"\n• Giáp tạo ra: <color=#62E0FF><b>+{stat.ShieldContribution} Giáp</b></color>");
            if (stat.EnergyContribution > 0) sb.Append($"\n• Năng lượng hồi thêm: <color=#FFD144><b>+{stat.EnergyContribution} EN</b></color>");
            return sb.ToString();
        }

        public static string GetSkillControlModeHintVi(SkillControlMode mode)
        {
            switch (mode)
            {
                case SkillControlMode.Auto:
                    return "<color=#62E0FF><b>AUTO:</b></color> AI tự quyết 100% theo tình huống (không bấm tay).";
                case SkillControlMode.SemiAuto:
                    return "<color=#FFD144><b>SEMI:</b></color> AI dùng theo điều kiện Chiến thuật, hoặc bạn bấm chuẩn bị trước.";
                case SkillControlMode.Manual:
                    return "<color=#FF9944><b>MAN:</b></color> Giữ Năng Lượng (EN), chỉ dùng khi bạn bấm chuẩn bị trực tiếp.";
                default:
                    return string.Empty;
            }
        }

        public static string GetRoleLabelVi(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Guardian: return "Hộ Vệ";
                case UnitRole.Vanguard: return "Đấu Sĩ";
                case UnitRole.Mage:     return "Pháp Sư";
                case UnitRole.Ranger:   return "Xạ Thủ";
                case UnitRole.Medic:    return "Hỗ Trợ";
                default:                return role.ToString();
            }
        }

        public static string GetAffixLabelVi(EnemyAffixType affix)
        {
            switch (affix)
            {
                case EnemyAffixType.Armored:     return "Giáp Dày (+35% DEF, +40 Giáp)";
                case EnemyAffixType.Berserker:   return "Cuồng Chiến (+30% ATK khi <50% HP)";
                case EnemyAffixType.Regenerator: return "Tái Tạo (Hồi 8% Max HP/lượt)";
                default:                         return string.Empty;
            }
        }

        public static string GetRewardDescriptionVi(RewardOption opt)
        {
            if (opt == null) return string.Empty;
            if (opt.RewardType == UpgradeRewardType.GrantRelic || opt.GrantedRelic != RelicType.None)
            {
                return GetRelicDescriptionVi(opt.GrantedRelic);
            }

            int val = CampaignGenerator.GetStatShardPercent(opt.Tier, opt.RewardType);
            switch (opt.RewardType)
            {
                case UpgradeRewardType.BoostGuardianDefense:
                    return $"Arthur <color=#FFD144>+{val} DEF</color>";
                case UpgradeRewardType.BoostGuardianMaxHp:
                    return $"Arthur <color=#66EE88>+{val}% Max HP</color>";
                case UpgradeRewardType.BoostVanguardAttack:
                    return $"Roy <color=#FFD144>+{val}% ATK</color>";
                case UpgradeRewardType.BoostVanguardMaxHp:
                    return $"Roy <color=#66EE88>+{val}% Max HP</color>";
                case UpgradeRewardType.BoostMageAttack:
                    return $"Kalvin <color=#FFD144>+{val}% ATK</color>";
                case UpgradeRewardType.BoostMageEnergy:
                    return $"Kalvin <color=#FFD144>+{val} EN đầu trận</color>";
                case UpgradeRewardType.BoostRangerAttack:
                    return $"Celine <color=#FFD144>+{val}% ATK</color>";
                case UpgradeRewardType.BoostRangerSpeed:
                    return $"Celine <color=#FFD144>+{val}% Tỉ lệ chí mạng</color>";
                case UpgradeRewardType.BoostMedicHealPower:
                    return $"Rumy <color=#66EE88>+{val}% Hồi máu & Lá chắn</color>";
                case UpgradeRewardType.BoostMedicMaxHp:
                    return $"Rumy <color=#66EE88>+{val}% Max HP</color>";
                case UpgradeRewardType.TeamHeal30Percent:
                    return string.Equals(opt.RewardId, "shop_heal_team", StringComparison.Ordinal)
                        ? "Toàn đội còn sống hồi <color=#66EE88>+35% Max HP</color>."
                        : "Hồi <color=#66EE88>+30% Max HP</color> cho toàn đội.";
                case UpgradeRewardType.ReviveFallenHero:
                    return "Hồi sinh 1 đồng minh đã gục với <color=#66EE88>50% Max HP</color>.";
                case UpgradeRewardType.BoostTeamAllStats:
                    return $"Toàn đội <color=#D99BFF>+{RelicTierCatalog.ShopTeamAllStatsPercent}% ATK, DEF & Max HP</color> suốt Run (Giá ×2 mỗi lần mua).";
                default:
                    return opt.Description ?? string.Empty;
            }
        }

        public static string GetBehaviorPresetVi(UnitBehaviorPreset preset)
        {
            switch (preset)
            {
                case UnitBehaviorPreset.Aggressive: return "Tấn Công";
                case UnitBehaviorPreset.Defensive:  return "Phòng Thủ";
                case UnitBehaviorPreset.Support:    return "Hỗ Trợ";
                case UnitBehaviorPreset.Tactical:   return "Khống Chế";
                default:                            return "Cân Bằng";
            }
        }

        public static string GetTargetPriorityVi(TargetPriorityRule rule)
        {
            switch (rule)
            {
                case TargetPriorityRule.MarkedFirst:    return "Địch Đánh Dấu";
                case TargetPriorityRule.LowestHP:       return "Máu Thấp Nhất";
                case TargetPriorityRule.HighestThreat:  return "Nguy Hiểm Nhất";
                case TargetPriorityRule.SupportFirst:   return "Hỗ Trợ Địch";
                case TargetPriorityRule.FrontlineFirst: return "Hàng Trước";
                default:                                return "Mặc Định";
            }
        }

        public static string GetSkillConditionVi(SkillConditionType cond)
        {
            switch (cond)
            {
                case SkillConditionType.TargetHpBelow40:      return "Địch < 40% HP";
                case SkillConditionType.AllyHpBelow50:        return "Đồng Minh < 50% HP";
                case SkillConditionType.EnemiesAliveAtLeast3: return "≥ 3 Kẻ Địch";
                case SkillConditionType.TargetNotStunned:     return "Chưa Choáng";
                case SkillConditionType.TargetNotMarked:      return "Chưa Đánh Dấu";
                default:                                      return "Luôn Dùng";
            }
        }

        public static string GetTeamTacticPresetLabelVi(TeamTacticPreset preset)
        {
            switch (preset)
            {
                case TeamTacticPreset.Attack:  return "Tấn Công";
                case TeamTacticPreset.Defense: return "Phòng Thủ";
                case TeamTacticPreset.Support: return "Hỗ Trợ";
                case TeamTacticPreset.Default:
                default:                       return "Mặc Định";
            }
        }

        public static string GetCompactPolicySummaryVi(UnitAIPolicy pol)
        {
            UnitAIPolicy safe = pol ?? new UnitAIPolicy();
            return $"{GetBehaviorPresetVi(safe.BehaviorPreset)} • {GetTargetPriorityVi(safe.PrimaryTargetRule)}";
        }

        public static string GetMapNodeTitleVi(string rawTitle, CampaignNodeType nodeType)
        {
            if (nodeType == CampaignNodeType.Boss)
            {
                if (!string.IsNullOrEmpty(rawTitle) && rawTitle.StartsWith("Endless Warden Mutation #", StringComparison.Ordinal))
                {
                    return "Boss: The Warden #" + rawTitle.Substring("Endless Warden Mutation #".Length);
                }
                return "Boss: The Warden";
            }
            if (nodeType == CampaignNodeType.EliteCombat) return "Tinh Anh";
            if (nodeType == CampaignNodeType.Shop) return "Cửa Hàng";
            if (nodeType == CampaignNodeType.Recovery) return "Hồi Phục";
            if (nodeType == CampaignNodeType.Event) return "Kho Báu";

            if (rawTitle == "Outpost Ambush") return "Phục Kích";
            return "Chiến Đấu";
        }

        public static string GetBiomeLabelVi(BiomeType biome)
        {
            switch (biome)
            {
                case BiomeType.RuinedCity:     return "Thành Đổ Nát";
                case BiomeType.IndustrialZone: return "Pháo Đài Lò Rèn";
                case BiomeType.LabComplex:     return "Thánh Tích Độc Sương";
                default:                       return biome.ToString();
            }
        }

        public static string GetWorldModifierVi(WorldModifierType mod)
        {
            switch (mod)
            {
                case WorldModifierType.AcidRain:  return "Mưa Axit (-4% Max HP/lượt)";
                case WorldModifierType.BloodMoon: return "Trăng Máu (+20% Sát thương)";
                case WorldModifierType.NoHealing: return "Cấm Hồi Máu (-50% Hồi phục)";
                default:                          return "Không";
            }
        }

        public static string GetMapNodeEnemyPreviewVi(CampaignNode node)
        {
            if (node == null) return string.Empty;
            switch (node.NodeType)
            {
                case CampaignNodeType.Boss:
                    return $"Boss: The Warden, Orc Raider, Blight Lich\nHiệu ứng: {GetWorldModifierVi(node.Modifier)}";
                case CampaignNodeType.EliteCombat:
                    return "Tinh Anh: Ogre Bastion, Orc Raider, Goblin Crossbow, Blight Lich";
                case CampaignNodeType.Shop:
                    return "Tiêu Vàng mua Di vật, Mảnh chỉ số hoặc tiếp tế y tế (tối đa 1 món mỗi kệ).";
                case CampaignNodeType.Recovery:
                    return "Hồi +40% HP toàn đội, hồi sinh tướng gục & giảm 10% Tha Hóa.";
                case CampaignNodeType.Event:
                    return "Mở Rương Kho Báu: Nhận ngay Vàng + ngẫu nhiên 1 Di vật Bạc hoặc Mảnh chỉ số Bạc.";
                default:
                    string affixHint = node.FloorIndex >= 1 ? " • Biến thể" : string.Empty;
                    return $"Kẻ địch: Orc Raider, Goblin Crossbow, Goblin Shaman{affixHint}";
            }
        }

        public static string GetSquadStrategyVi(SquadStrategyType strategy)
        {
            switch (strategy)
            {
                case SquadStrategyType.Defensive:       return "Phòng Thủ";
                case SquadStrategyType.FocusFire:       return "Tập Trung Hỏa Lực";
                case SquadStrategyType.BacklineDive:    return "Đánh Thọc Hàng Sau";
                case SquadStrategyType.AntiHeal:        return "Khắc Chế Hồi Máu";
                case SquadStrategyType.DirectAssault:   return "Đánh Thẳng";
                case SquadStrategyType.ProtectBackline: return "Bảo Vệ Hàng Sau";
                default:                                return "Cân Bằng";
            }
        }

        public static string GetTurnPhaseVi(TurnPhase phase)
        {
            switch (phase)
            {
                case TurnPhase.Planning:   return "Chuẩn Bị";
                case TurnPhase.AutoCombat: return "Đang Giao Chiến";
                case TurnPhase.Resolution: return "Tổng Kết Lượt";
                default:                   return phase.ToString();
            }
        }

        public static string GetRowLabelVi(RowType row)
        {
            switch (row)
            {
                case RowType.Front: return "Hàng Trước";
                case RowType.Mid:   return "Hàng Giữa";
                case RowType.Back:  return "Hàng Sau";
                default:            return row.ToString();
            }
        }

        public static string GetTeamLabelVi(TeamSide team)
        {
            return team == TeamSide.Player ? "Quân Ta" : "Quân Địch";
        }

        public static string GetSkillControlModeShortVi(SkillControlMode mode)
        {
            switch (mode)
            {
                case SkillControlMode.Auto:     return "Tự Động";
                case SkillControlMode.SemiAuto: return "Bán Tự Động";
                case SkillControlMode.Manual:   return "Thủ Công";
                default:                        return mode.ToString();
            }
        }

        public static string GetNodeTypeLabelVi(CampaignNodeType type)
        {
            switch (type)
            {
                case CampaignNodeType.Combat:      return "Chiến Đấu";
                case CampaignNodeType.EliteCombat: return "Tinh Anh";
                case CampaignNodeType.Boss:        return "Trùm";
                case CampaignNodeType.Shop:        return "Cửa Hàng";
                case CampaignNodeType.Recovery:    return "Hồi Phục";
                case CampaignNodeType.Event:       return "Kho Báu";
                default:                           return type.ToString();
            }
        }

        public static string GetAffixShortVi(EnemyAffixType affix)
        {
            switch (affix)
            {
                case EnemyAffixType.Armored:     return "Giáp Dày";
                case EnemyAffixType.Berserker:   return "Cuồng Chiến";
                case EnemyAffixType.Regenerator: return "Tái Tạo";
                default:                         return "Không";
            }
        }

        public static string GetReasonTagVi(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return string.Empty;
            switch (tag)
            {
                case "PlayerQueued":     return "Người chơi hẹn dùng";
                case "Marked":           return "Bị Đánh Dấu";
                case "Killable":         return "Có thể kết liễu";
                case "Lethal":           return "Dứt điểm";
                case "LowHP":            return "Máu thấp";
                case "HighThreat":       return "Đe dọa cao";
                case "Backline":         return "Hàng sau";
                case "BacklineTarget":   return "Mục tiêu hàng sau";
                case "Support":          return "Hỗ trợ địch";
                case "Healer":           return "Hồi máu địch";
                case "Stunned":          return "Đang choáng";
                case "Shielded":         return "Có giáp";
                case "InterceptionRisk": return "Nguy cơ bị chắn đòn";
                case "AoE":              return "Đánh diện rộng";
                case "EmergencyHeal":    return "Cấp cứu đồng đội";
                case "ProtectAlly":      return "Bảo vệ đồng đội";
                case "PolicyMatch":      return "Khớp Chiến thuật";
                case "SquadFocus":       return "Theo lệnh đội hình";
                case "LaneBlocker":      return "Phá chốt che chắn hàng sau";
                case "ExposedLane":      return "Mục tiêu lộ tuyến (không chắn)";
                case "RangedBacklineSnipe": return "Tầm xa bắn xuyên tuyến sau";
                case "BypassBlock":      return "Đòn tầm xa xuyên chốt chắn";
                case "OpenLaneKill":     return "Hạ chốt chắn mở đường";
                case "CoverExposedAlly": return "Che chắn đồng đội lộ tuyến";
                default:                 return tag;
            }
        }

        public static string FormatReasonTagsVi(System.Collections.Generic.List<string> tags)
        {
            if (tags == null || tags.Count == 0) return string.Empty;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < tags.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(GetReasonTagVi(tags[i]));
            }
            return sb.ToString();
        }
    }
}
