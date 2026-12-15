namespace CrownlessWarband.Core.Battle
{
    public enum TeamSide
    {
        Player = 0,
        Enemy = 1
    }

    /// <summary>
    /// 3 hàng cố định theo GDD Mục 8 & 9: Front, Mid, Back
    /// </summary>
    public enum RowType
    {
        Front = 0,
        Mid = 1,
        Back = 2
    }

    public enum UnitRole
    {
        Guardian,   // Tank / Protection
        Vanguard,   // Frontline / Control
        Ranger,     // Single-target DPS
        Mage,       // AoE / Control
        Medic       // Support / Healer
    }

    public enum TurnPhase
    {
        Planning,       // Phase 1: Người chơi xem thông tin, chỉnh chiến thuật/AI policy
        AutoCombat,     // Phase 2: AI hai phe thực thi theo thứ tự Speed
        Resolution      // Phase 3: Cập nhật cooldown, status, kiểm tra thắng/thua
    }

    public enum SkillControlMode
    {
        Auto,           // AI tự quyết định hoàn toàn
        SemiAuto,       // Chạy theo điều kiện người chơi cài đặt
        Manual          // Chỉ kích hoạt khi người chơi bấm nút
    }

    public enum SquadStrategyType
    {
        Balanced,
        DirectAssault,
        BacklineDive,
        FocusFire,
        ProtectBackline,
        AntiHeal,
        Attrition,
        Defensive
    }

    /// <summary>
    /// Biến số Môi trường chiến trường (Chỉ kích hoạt ở màn Boss - Boss-Only Modifiers).
    /// </summary>
    public enum WorldModifierType
    {
        None = 0,
        AcidRain = 1,   // Cuối mỗi turn, toàn bộ unit chịu 4% MaxHP (Shield chặn trước, giữ min 1 HP)
        BloodMoon = 2,  // Cả 2 phe gây thêm +20% sát thương
        NoHealing = 3   // Hiệu quả hồi máu (Heal & Regenerator) của cả 2 phe bị giảm 50%
    }

    /// <summary>
    /// Tiền tố biến thể Kẻ địch (Enemy Affixes - GDD Section 34).
    /// </summary>
    public enum EnemyAffixType
    {
        None = 0,
        Armored,        // +35% Defense và bắt đầu trận với 40 Shield
        Berserker,      // +30% Attack khi HP < 50%
        Regenerator     // Hồi 8% MaxHP vào cuối mỗi turn
    }

    /// <summary>
    /// Điều kiện thắng trận duy nhất: Tiêu diệt toàn bộ kẻ địch.
    /// </summary>
    public enum MissionType
    {
        Assault = 0     // Tiêu diệt toàn bộ kẻ địch
    }

    /// <summary>
    /// Khu vực Chiến dịch (Biomes - GDD Section 32).
    /// </summary>
    public enum BiomeType
    {
        RuinedCity = 0,     // Thành phố đổ nát (Urban / Scavenger)
        IndustrialZone = 1, // Khu công nghiệp (Machine / Hazard)
        LabComplex = 2      // Khu thí nghiệm (Mutant / Unstable)
    }
}