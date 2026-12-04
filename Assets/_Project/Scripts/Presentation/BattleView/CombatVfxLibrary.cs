using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrownlessWarband.Presentation.BattleView
{
    public enum CombatVfxType
    {
        SlashSteel = 0,
        SlashBrutal = 1,
        SlamEarthshatter = 2,
        ProjArrow = 3,
        ProjArcane = 4,
        ProjBlight = 5,
        ProjHolyBolt = 6,
        AoEMeteorStorm = 7,
        AoEAbyssalNova = 8,
        EnvAcidRain = 9,
        ImpactHit = 10,
        ImpactHeavyCrit = 11,
        SupportHeal = 12,
        DefenseShieldDome = 13,
        StatusStun = 14,
        StatusMark = 15,
        BossPhaseBurst = 16,
        UnitDefeated = 17
    }

    public sealed class CombatVfxClip
    {
        public readonly CombatVfxType Type;
        public readonly Sprite[] Frames;
        public readonly float DefaultDuration;
        public readonly float WorldScale;
        public readonly bool Loop;
        public readonly bool SupportsFlipX;

        public CombatVfxClip(
            CombatVfxType type,
            Sprite[] frames,
            float defaultDuration,
            float worldScale,
            bool loop,
            bool supportsFlipX)
        {
            Type = type;
            Frames = frames;
            DefaultDuration = defaultDuration;
            WorldScale = worldScale;
            Loop = loop;
            SupportsFlipX = supportsFlipX;
        }
    }

    /// <summary>
    /// Tải và cache 18 sprite sheet VFX pixel-art từ Resources/VFX/ (Zero-GC trong lúc chiến đấu).
    /// </summary>
    public static class CombatVfxLibrary
    {
        private struct VfxMetadata
        {
            public readonly string ResourcePath;
            public readonly int FrameCount;
            public readonly float PivotX;
            public readonly float PivotY;
            public readonly float DefaultDuration;
            public readonly float WorldScale;
            public readonly bool Loop;
            public readonly bool SupportsFlipX;

            public VfxMetadata(
                string resourcePath,
                int frameCount,
                float pivotX,
                float pivotY,
                float defaultDuration,
                float worldScale,
                bool loop,
                bool supportsFlipX)
            {
                ResourcePath = resourcePath;
                FrameCount = frameCount;
                PivotX = pivotX;
                PivotY = pivotY;
                DefaultDuration = defaultDuration;
                WorldScale = worldScale;
                Loop = loop;
                SupportsFlipX = supportsFlipX;
            }
        }

        private static readonly Dictionary<CombatVfxType, VfxMetadata> MetadataTable =
            new Dictionary<CombatVfxType, VfxMetadata>
            {
                { CombatVfxType.SlashSteel,        new VfxMetadata("VFX/VFX_Slash_Steel",        10, 0.53f, 0.49f, 0.30f, 4.75f, false, true) },
                { CombatVfxType.SlashBrutal,       new VfxMetadata("VFX/VFX_Slash_Brutal",       12, 0.50f, 0.35f, 0.36f, 5.30f, false, true) },
                { CombatVfxType.SlamEarthshatter,  new VfxMetadata("VFX/VFX_Slam_Earthshatter",  12, 0.50f, 0.24f, 0.56f, 6.20f, false, true) },
                { CombatVfxType.ProjArrow,         new VfxMetadata("VFX/VFX_Proj_Arrow",          8, 0.65f, 0.50f, 0.40f, 3.50f, true,  false) },
                { CombatVfxType.ProjArcane,        new VfxMetadata("VFX/VFX_Proj_Arcane",         8, 0.75f, 0.50f, 0.40f, 3.60f, true,  false) },
                { CombatVfxType.ProjBlight,        new VfxMetadata("VFX/VFX_Proj_Blight",         8, 0.76f, 0.50f, 0.40f, 3.60f, true,  false) },
                { CombatVfxType.ProjHolyBolt,      new VfxMetadata("VFX/VFX_Proj_HolyBolt",       8, 0.84f, 0.50f, 0.40f, 3.70f, true,  false) },
                { CombatVfxType.AoEMeteorStorm,    new VfxMetadata("VFX/VFX_AoE_MeteorStorm",    14, 0.57f, 0.14f, 0.78f, 6.40f, false, false) },
                { CombatVfxType.AoEAbyssalNova,    new VfxMetadata("VFX/VFX_AoE_AbyssalNova",    14, 0.50f, 0.38f, 0.76f, 5.80f, false, false) },
                { CombatVfxType.EnvAcidRain,       new VfxMetadata("VFX/VFX_Env_AcidRain",       12, 0.50f, 0.22f, 0.62f, 3.10f, false, false) },
                { CombatVfxType.ImpactHit,         new VfxMetadata("VFX/VFX_Impact_Hit",          8, 0.29f, 0.44f, 0.24f, 2.70f, false, false) },
                { CombatVfxType.ImpactHeavyCrit,   new VfxMetadata("VFX/VFX_Impact_HeavyCrit",   10, 0.41f, 0.44f, 0.32f, 3.80f, false, false) },
                { CombatVfxType.SupportHeal,       new VfxMetadata("VFX/VFX_Support_Heal",       12, 0.50f, 0.27f, 0.48f, 3.20f, false, false) },
                { CombatVfxType.DefenseShieldDome, new VfxMetadata("VFX/VFX_Defense_ShieldDome", 10, 0.32f, 0.44f, 0.38f, 3.40f, false, true) },
                { CombatVfxType.StatusStun,        new VfxMetadata("VFX/VFX_Status_Stun",        10, 0.50f, 0.50f, 0.36f, 2.90f, false, false) },
                { CombatVfxType.StatusMark,        new VfxMetadata("VFX/VFX_Status_Mark",        12, 0.50f, 0.48f, 0.48f, 2.55f, false, false) },
                { CombatVfxType.BossPhaseBurst,    new VfxMetadata("VFX/VFX_Boss_PhaseBurst",    12, 0.50f, 0.33f, 0.72f, 5.60f, false, false) },
                { CombatVfxType.UnitDefeated,      new VfxMetadata("VFX/VFX_Unit_Defeated",      10, 0.50f, 0.38f, 0.42f, 2.50f, false, false) }
            };

        private static readonly Dictionary<CombatVfxType, CombatVfxClip> ClipCache =
            new Dictionary<CombatVfxType, CombatVfxClip>(18);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            ClipCache.Clear();
        }

        public static bool TryGet(CombatVfxType type, out CombatVfxClip clip)
        {
            if (ClipCache.TryGetValue(type, out clip))
            {
                if (clip == null)
                {
                    return false;
                }

                if (clip.Frames != null && clip.Frames.Length > 0 && clip.Frames[0] != null)
                {
                    return true;
                }

                ClipCache.Remove(type);
            }

            if (!MetadataTable.TryGetValue(type, out VfxMetadata meta))
            {
                ClipCache[type] = null;
                clip = null;
                return false;
            }

            Texture2D tex = Resources.Load<Texture2D>(meta.ResourcePath);
            if (tex == null || meta.FrameCount <= 0 || tex.width < meta.FrameCount || tex.height <= 0)
            {
                ClipCache[type] = null;
                clip = null;
                return false;
            }

            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            int frameWidth = tex.width / meta.FrameCount;
            int frameHeight = tex.height;
            float pixelsPerUnit = Mathf.Max(1f, Mathf.Max(frameWidth, frameHeight));
            Vector2 pivot = new Vector2(meta.PivotX, meta.PivotY);

            Sprite[] frames = new Sprite[meta.FrameCount];
            for (int i = 0; i < meta.FrameCount; i++)
            {
                Rect rect = new Rect(i * frameWidth, 0f, frameWidth, frameHeight);
                Sprite frame = Sprite.Create(tex, rect, pivot, pixelsPerUnit, 0u, SpriteMeshType.FullRect);
                frame.name = $"{tex.name}_F{i:D2}";
                frames[i] = frame;
            }

            clip = new CombatVfxClip(
                type,
                frames,
                meta.DefaultDuration,
                meta.WorldScale,
                meta.Loop,
                meta.SupportsFlipX);

            ClipCache[type] = clip;
            return true;
        }
    }
}
