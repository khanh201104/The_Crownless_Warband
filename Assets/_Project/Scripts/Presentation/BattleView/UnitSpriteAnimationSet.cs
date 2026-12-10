using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;
using UnityEngine;

namespace CrownlessWarband.Presentation.BattleView
{
    public enum UnitAnimState
    {
        Idle = 0,
        Attack = 1,
        Hit = 2,
        Death = 3
    }

    /// <summary>
    /// Quản lý bộ sprite sheet animation (Idle, Attack, Hit, Death) cho toàn bộ tướng và quái vật.
    /// Tự động nạp strip ngang 4 frame từ Resources và cache dùng chung (Zero-GC trong Update).
    /// </summary>
    public sealed class UnitSpriteAnimationSet
    {
        private const int FramesPerStrip = 4;
        private const float PixelsPerUnit = 100f;
        public const float UniformSpriteScale = 1.85f / 2.01f;

        private static readonly Dictionary<string, UnitSpriteAnimationSet> _cache = new Dictionary<string, UnitSpriteAnimationSet>(16);
        private static readonly Dictionary<string, Sprite> _portraitCache = new Dictionary<string, Sprite>(16);

        public Sprite[] IdleFrames { get; }
        public Sprite[] AttackFrames { get; }
        public Sprite[] HitFrames { get; }
        public Sprite[] DeathFrames { get; }
        public float TopBarLocalY { get; }

        private UnitSpriteAnimationSet(Sprite[] idle, Sprite[] attack, Sprite[] hit, Sprite[] death, float topBarLocalY)
        {
            IdleFrames = idle;
            AttackFrames = attack;
            HitFrames = hit;
            DeathFrames = death;
            TopBarLocalY = topBarLocalY;
        }

        public Sprite[] GetFrames(UnitAnimState state)
        {
            switch (state)
            {
                case UnitAnimState.Attack: return AttackFrames;
                case UnitAnimState.Hit:    return HitFrames;
                case UnitAnimState.Death:  return DeathFrames;
                default:                   return IdleFrames;
            }
        }

        public float GetFrameDuration(UnitAnimState state)
        {
            switch (state)
            {
                case UnitAnimState.Attack: return 0.10f;  // 10 fps (6 ticks @ 60Hz)
                case UnitAnimState.Hit:    return 0.10f;  // 10 fps (6 ticks @ 60Hz)
                case UnitAnimState.Death:  return 0.133f; // 7.5 fps (8 ticks @ 60Hz)
                default:                   return (IdleFrames != null && IdleFrames.Length >= 8) ? 0.105f : 0.183f;
            }
        }

        public static void ClearCache()
        {
            _cache.Clear();
            _portraitCache.Clear();
        }

        public static bool TryGet(TeamSide team, UnitRole role, out UnitSpriteAnimationSet animSet)
        {
            return TryGet(team, role, false, out animSet);
        }

        public static bool TryGet(TeamSide team, UnitRole role, bool isBoss, out UnitSpriteAnimationSet animSet)
        {
            string resourcePrefix;
            Vector2 footPivot;
            float topBarLocalY;
            if (!ResolveUnitConfig(team, role, isBoss, out resourcePrefix, out footPivot, out topBarLocalY))
            {
                animSet = null;
                return false;
            }

            if (_cache.TryGetValue(resourcePrefix, out animSet))
            {
                return animSet != null;
            }

            Sprite[] idle = LoadAndSliceStrip($"{resourcePrefix}_Idle", footPivot);
            if (idle == null || idle.Length == 0)
            {
                _cache[resourcePrefix] = null;
                animSet = null;
                return false;
            }

            Sprite[] attack = LoadAndSliceStrip($"{resourcePrefix}_Attack", footPivot) ?? idle;
            Sprite[] hit = LoadAndSliceStrip($"{resourcePrefix}_Hit", footPivot) ?? idle;
            Sprite[] death = LoadAndSliceStrip($"{resourcePrefix}_Death", footPivot) ?? idle;

            animSet = new UnitSpriteAnimationSet(idle, attack, hit, death, topBarLocalY);
            _cache[resourcePrefix] = animSet;
            return true;
        }

        private static bool ResolveUnitConfig(
            TeamSide team,
            UnitRole role,
            bool isBoss,
            out string resourcePrefix,
            out Vector2 footPivot,
            out float topBarLocalY)
        {
            if (team == TeamSide.Player)
            {
                switch (role)
                {
                    case UnitRole.Guardian:
                        resourcePrefix = "Units/Player/Guardian/Guardian";
                        footPivot = new Vector2(109f / 236f, 18f / 214f);
                        topBarLocalY = 1.15f;
                        return true;
                    case UnitRole.Vanguard:
                        resourcePrefix = "Units/Player/Vanguard/Vanguard";
                        footPivot = new Vector2(97f / 236f, 18f / 205f);
                        topBarLocalY = 1.07f;
                        return true;
                    case UnitRole.Mage:
                        resourcePrefix = "Units/Player/Mage/Kalvin";
                        footPivot = new Vector2(98f / 223f, 17f / 201f);
                        topBarLocalY = 1.07f;
                        return true;
                    case UnitRole.Ranger:
                        resourcePrefix = "Units/Player/Ranger/Ranger";
                        footPivot = new Vector2(100f / 228f, 17f / 204f);
                        topBarLocalY = 1.07f;
                        return true;
                    case UnitRole.Medic:
                        resourcePrefix = "Units/Player/Medic/Rumy";
                        footPivot = new Vector2(97f / 200f, 18f / 208f);
                        topBarLocalY = 1.07f;
                        return true;
                }
            }
            else if (team == TeamSide.Enemy)
            {
                if (isBoss)
                {
                    resourcePrefix = "Units/Enemy/BossWarden/BossWarden";
                    footPivot = new Vector2(201f / 357f, 20f / 278f);
                    topBarLocalY = 1.62f;
                    return true;
                }

                switch (role)
                {
                    case UnitRole.Guardian:
                        resourcePrefix = "Units/Enemy/Guardian/EnemyGuardian";
                        footPivot = new Vector2(168f / 348f, 18f / 252f);
                        topBarLocalY = 1.36f;
                        return true;
                    case UnitRole.Vanguard:
                        resourcePrefix = "Units/Enemy/Vanguard/EnemyVanguard";
                        footPivot = new Vector2(148f / 258f, 17f / 219f);
                        topBarLocalY = 1.12f;
                        return true;
                    case UnitRole.Ranger:
                        resourcePrefix = "Units/Enemy/Ranger/EnemyRanger";
                        footPivot = new Vector2(130f / 252f, 17f / 184f);
                        topBarLocalY = 0.88f;
                        return true;
                    case UnitRole.Mage:
                        resourcePrefix = "Units/Enemy/Mage/EnemyMage";
                        footPivot = new Vector2(133f / 268f, 17f / 219f);
                        topBarLocalY = 1.18f;
                        return true;
                    case UnitRole.Medic:
                        resourcePrefix = "Units/Enemy/Medic/EnemyMedic";
                        footPivot = new Vector2(124f / 230f, 17f / 193f);
                        topBarLocalY = 0.93f;
                        return true;
                }
            }

            resourcePrefix = null;
            footPivot = new Vector2(0.5f, 0.085f);
            topBarLocalY = 1.05f;
            return false;
        }

        public static bool IsBossUnit(UnitState unit)
        {
            if (unit == null) return false;
            return unit.BossPhase > 0 || string.Equals(unit.InstanceId, "boss_warden", StringComparison.Ordinal);
        }

        public static bool TryGetPortrait(UnitState unit, out Sprite portrait)
        {
            if (unit == null)
            {
                portrait = null;
                return false;
            }
            return TryGetPortrait(unit.Team, unit.Role, IsBossUnit(unit), out portrait);
        }

        public static bool TryGetPortrait(TeamSide team, UnitRole role, out Sprite portrait)
        {
            return TryGetPortrait(team, role, false, out portrait);
        }

        public static bool TryGetPortrait(TeamSide team, UnitRole role, bool isBoss, out Sprite portrait)
        {
            string path = ResolvePortraitResourcePath(team, role, isBoss);
            if (string.IsNullOrEmpty(path))
            {
                portrait = null;
                return false;
            }

            if (_portraitCache.TryGetValue(path, out portrait))
            {
                return portrait != null;
            }

            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex == null || tex.width <= 0 || tex.height <= 0)
            {
                _portraitCache[path] = null;
                portrait = null;
                return false;
            }

            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Sprite sp = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            sp.name = tex.name;
            _portraitCache[path] = sp;
            portrait = sp;
            return true;
        }

        private static string ResolvePortraitResourcePath(TeamSide team, UnitRole role, bool isBoss)
        {
            if (team == TeamSide.Player)
            {
                switch (role)
                {
                    case UnitRole.Guardian: return "UI/Portraits/Player/Portrait_Player_Guardian";
                    case UnitRole.Vanguard: return "UI/Portraits/Player/Portrait_Player_Vanguard";
                    case UnitRole.Mage:     return "UI/Portraits/Player/Portrait_Player_Mage";
                    case UnitRole.Ranger:   return "UI/Portraits/Player/Portrait_Player_Ranger";
                    case UnitRole.Medic:    return "UI/Portraits/Player/Portrait_Player_Medic";
                }
            }
            else if (team == TeamSide.Enemy)
            {
                if (isBoss)
                {
                    return "UI/Portraits/Enemy/Portrait_Boss_Warden";
                }

                switch (role)
                {
                    case UnitRole.Guardian: return "UI/Portraits/Enemy/Portrait_Enemy_Guardian";
                    case UnitRole.Vanguard: return "UI/Portraits/Enemy/Portrait_Enemy_Vanguard";
                    case UnitRole.Ranger:   return "UI/Portraits/Enemy/Portrait_Enemy_Ranger";
                    case UnitRole.Mage:     return "UI/Portraits/Enemy/Portrait_Enemy_Mage";
                    case UnitRole.Medic:    return "UI/Portraits/Enemy/Portrait_Enemy_Medic";
                }
            }

            return null;
        }

        private static Sprite[] LoadAndSliceStrip(string resourcePath, Vector2 pivot)
        {
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null || tex.width < FramesPerStrip || tex.height <= 0)
            {
                return null;
            }

            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            int frameCount = (tex.width >= tex.height * 6.2f && tex.width % 8 == 0) ? 8 : FramesPerStrip;
            int frameWidth = tex.width / frameCount;
            int frameHeight = tex.height;

            Sprite[] frames = new Sprite[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                Rect rect = new Rect(i * frameWidth, 0f, frameWidth, frameHeight);
                Sprite sp = Sprite.Create(tex, rect, pivot, PixelsPerUnit);
                sp.name = $"{tex.name}_f{i}";
                frames[i] = sp;
            }

            return frames;
        }
    }
}
