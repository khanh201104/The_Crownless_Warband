using System;
using System.Collections.Generic;
using System.Text;
using CrownlessWarband.Core.Events;
using UnityEngine;

namespace CrownlessWarband.Presentation.BattleView
{
    public enum SfxId
    {
        // Group 1: Combat Core (8)
        SwordSlash,
        ShieldBash,
        BowShot,
        ArcaneCast,
        HitLight,
        HitHeavy,
        InterceptClang,
        UnitDeath,

        // Group 2: Skills, Status & Boss (8)
        ShieldUp,
        HealChime,
        StunImpact,
        MarkTarget,
        ExecuteShot,
        MeteorStorm,
        BossPhaseRoar,
        StrategyShift,

        // Group 3: UI, Skill Tree & Formation (8)
        UiClick,
        UiModalOpen,
        UiModalClose,
        FormationPickup,
        FormationDrop,
        SkillUpgrade,
        SkillRespec,
        ErrorDeny,

        // Group 4: Roguelite Map, Rewards & Shop (5)
        MapStep,
        RelicAcquire,
        StatUpgrade,
        ShopBuyHp,
        SanctuaryHeal,

        // Group 5: Outcomes & Shards (3)
        BattleVictory,
        BattleDefeat,
        ShardBank
    }

    /// <summary>
    /// Hệ thống âm thanh chiến đấu & UI hoàn chỉnh (32 SFX Dark Tactical Fantasy 44.1kHz Stereo).
    /// Tách 2 kênh phát: Combat Channel (có pitch variance ±5% & rate-limiting) và Priority Channel
    /// (không bị nuốt âm khi tua nhanh 2x/4x cho UI, Intercept, Death, Boss, Victory/Defeat).
    /// Tự động nạp .wav từ Resources/Audio/SFX/ kèm fallback procedural an toàn nếu thiếu asset.
    /// </summary>
    public class BattleAudioManager : MonoBehaviour
    {
        private const string SfxResourcesRoot = "Audio/SFX/SFX_";
        private const string BgmMainResourcePath = "Audio/BGM/BGM_Main";
        private const string BgmCombatResourcePath = "Audio/BGM/BGM_Combat";
        private const float BgmOutputScale = 0.72f;
        private const float BgmFadeSpeed = 2.8f;
        private const int FallbackSampleRate = 22050;
        private const float MinCombatPlayInterval = 0.035f;

        [Header("Optional Custom Audio Overrides")]
        [SerializeField] private AudioClip customAttackClip = null;
        [SerializeField] private AudioClip customHitClip = null;
        [SerializeField] private AudioClip customHealClip = null;
        [SerializeField] private AudioClip customShieldClip = null;
        [SerializeField] private AudioClip customInterceptClip = null;
        [SerializeField] private AudioClip customStatusClip = null;
        [SerializeField] private AudioClip customStrategyClip = null;
        [SerializeField] private AudioClip customVictoryClip = null;
        [SerializeField] private AudioClip customUiClickClip = null;

        public bool IsMuted { get; set; } = false;
        public float MasterVolume { get; set; } = 0.50f;
        public bool IsBgmMuted { get; set; } = false;
        public float BgmVolume { get; set; } = 0.30f;

        public string ActiveBgmClipName => _bgmSource != null && _bgmSource.clip != null ? _bgmSource.clip.name : "None";
        public bool IsBgmPlaying => _bgmSource != null && _bgmSource.isPlaying;

        private AudioSource _combatSource;
        private AudioSource _prioritySource;
        private AudioSource _bgmSource;
        private AudioClip _bgmMainClip;
        private AudioClip _bgmCombatClip;
        private AudioClip _targetBgmClip;
        private float _bgmFadeFactor = 1f;
        private bool _bgmModeInitialized;
        private bool _isCombatBgmActive;
        private float _lastCombatPlayTime = -10f;

        private readonly Dictionary<SfxId, AudioClip> _clips = new Dictionary<SfxId, AudioClip>(32);
        private readonly HashSet<SfxId> _loadedFromResource = new HashSet<SfxId>();
        private readonly HashSet<AudioClip> _proceduralFallbackClips = new HashSet<AudioClip>();

        private void Awake()
        {
            AudioSource[] existingSources = GetComponents<AudioSource>();
            if (existingSources.Length >= 3)
            {
                _combatSource = existingSources[0];
                _prioritySource = existingSources[1];
                _bgmSource = existingSources[2];
            }
            else if (existingSources.Length == 2)
            {
                _combatSource = existingSources[0];
                _prioritySource = existingSources[1];
                _bgmSource = gameObject.AddComponent<AudioSource>();
            }
            else if (existingSources.Length == 1)
            {
                _combatSource = existingSources[0];
                _prioritySource = gameObject.AddComponent<AudioSource>();
                _bgmSource = gameObject.AddComponent<AudioSource>();
            }
            else
            {
                _combatSource = gameObject.AddComponent<AudioSource>();
                _prioritySource = gameObject.AddComponent<AudioSource>();
                _bgmSource = gameObject.AddComponent<AudioSource>();
            }

            ConfigureAudioSource(_combatSource);
            ConfigureAudioSource(_prioritySource);
            ConfigureAudioSource(_bgmSource);
            if (_bgmSource != null)
            {
                _bgmSource.loop = true;
            }
            ApplyBgmSettings();

            LoadAllClips();
            SetBgmMode(false);
        }

        private void Update()
        {
            if (_bgmSource == null || _targetBgmClip == null) return;

            if (_targetBgmClip.loadState == AudioDataLoadState.Unloaded)
            {
                _targetBgmClip.LoadAudioData();
            }

            if (_bgmSource.clip != _targetBgmClip)
            {
                if (_bgmSource.isPlaying && _bgmFadeFactor > 0.02f)
                {
                    _bgmFadeFactor = Mathf.MoveTowards(_bgmFadeFactor, 0f, Time.unscaledDeltaTime * BgmFadeSpeed);
                }
                else if (_targetBgmClip.loadState == AudioDataLoadState.Loaded)
                {
                    _bgmSource.Stop();
                    _bgmSource.clip = _targetBgmClip;
                    _bgmSource.time = 0f;
                    _bgmSource.loop = true;
                    _bgmSource.Play();
                    _bgmFadeFactor = 0f;
                }
                ApplyBgmSettings();
            }
            else
            {
                if (!_bgmSource.loop)
                {
                    _bgmSource.loop = true;
                }

                if (!_bgmSource.isPlaying && _targetBgmClip.loadState == AudioDataLoadState.Loaded)
                {
                    _bgmSource.time = 0f;
                    _bgmSource.Play();
                }

                if (_bgmFadeFactor < 1f)
                {
                    _bgmFadeFactor = Mathf.MoveTowards(_bgmFadeFactor, 1f, Time.unscaledDeltaTime * BgmFadeSpeed);
                    ApplyBgmSettings();
                }
            }
        }

        public void SetBgmMode(bool isCombat)
        {
            if (_bgmModeInitialized && _isCombatBgmActive == isCombat)
            {
                if (_bgmSource != null && _targetBgmClip != null && !_bgmSource.isPlaying)
                {
                    _bgmSource.clip = _targetBgmClip;
                    _bgmSource.loop = true;
                    _bgmSource.Play();
                    ApplyBgmSettings();
                }
                return;
            }

            _bgmModeInitialized = true;
            _isCombatBgmActive = isCombat;
            AudioClip desired = isCombat ? (_bgmCombatClip ?? _bgmMainClip) : (_bgmMainClip ?? _bgmCombatClip);
            if (desired == null) return;

            _targetBgmClip = desired;
            if (_bgmSource != null && _bgmSource.clip == null)
            {
                if (desired.loadState == AudioDataLoadState.Unloaded)
                {
                    desired.LoadAudioData();
                }
                if (desired.loadState == AudioDataLoadState.Loaded)
                {
                    _bgmSource.clip = desired;
                    _bgmSource.time = 0f;
                    _bgmSource.loop = true;
                    _bgmFadeFactor = 1f;
                    ApplyBgmSettings();
                    _bgmSource.Play();
                }
            }
        }

        public void ApplyBgmSettings()
        {
            if (_bgmSource == null) return;
            _bgmSource.mute = IsBgmMuted;
            _bgmSource.volume = Mathf.Clamp01(BgmVolume) * BgmOutputScale * Mathf.Clamp01(_bgmFadeFactor);
        }

        private void OnDestroy()
        {
            foreach (AudioClip clip in _proceduralFallbackClips)
            {
                if (clip != null)
                {
                    Destroy(clip);
                }
            }
            _proceduralFallbackClips.Clear();
            _clips.Clear();
            _loadedFromResource.Clear();
        }

        private static void ConfigureAudioSource(AudioSource src)
        {
            if (src == null) return;
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            src.pitch = 1f;
        }

        // =====================================================================
        // PUBLIC PLAYBACK API
        // =====================================================================

        public void PlayForCombatEvent(CombatEvent evt)
        {
            if (evt == null || IsMuted || _combatSource == null) return;

            switch (evt.EventType)
            {
                case CombatEventType.SkillUsed:
                    SfxId skillSfx = ResolveSkillCastSfx(evt);
                    bool bossSkill = skillSfx == SfxId.BossPhaseRoar || skillSfx == SfxId.MeteorStorm;
                    PlaySfx(skillSfx, bossSkill ? 0.92f : 0.78f, allowPitchVariance: !bossSkill, highPriority: bossSkill);
                    break;

                case CombatEventType.DamageDealt:
                    bool isHeavy = evt.Value >= 55 ||
                                   ContainsIgnoreCase(evt.SkillName, "Meteor") ||
                                   ContainsIgnoreCase(evt.SkillName, "Execute") ||
                                   ContainsIgnoreCase(evt.SkillName, "Snipe") ||
                                   ContainsIgnoreCase(evt.Description, "CRIT");
                    PlaySfx(isHeavy ? SfxId.HitHeavy : SfxId.HitLight, isHeavy ? 0.94f : 0.86f, allowPitchVariance: true, highPriority: isHeavy);
                    break;

                case CombatEventType.HealApplied:
                    PlaySfx(SfxId.HealChime, 0.80f, allowPitchVariance: true, highPriority: false);
                    break;

                case CombatEventType.ShieldApplied:
                    PlaySfx(SfxId.ShieldUp, 0.82f, allowPitchVariance: true, highPriority: false);
                    break;

                case CombatEventType.InterceptionTriggered:
                    PlaySfx(SfxId.InterceptClang, 0.95f, allowPitchVariance: false, highPriority: true);
                    break;

                case CombatEventType.StatusApplied:
                    if (ContainsIgnoreCase(evt.SkillName, "Mark") || ContainsIgnoreCase(evt.Description, "Mark"))
                    {
                        PlaySfx(SfxId.MarkTarget, 0.80f, allowPitchVariance: false, highPriority: false);
                    }
                    else if (ContainsIgnoreCase(evt.Description, "Boss") || ContainsIgnoreCase(evt.Description, "Phase") || ContainsIgnoreCase(evt.Description, "Enrage"))
                    {
                        PlaySfx(SfxId.BossPhaseRoar, 0.95f, allowPitchVariance: false, highPriority: true);
                    }
                    else
                    {
                        PlaySfx(SfxId.StunImpact, 0.82f, allowPitchVariance: true, highPriority: false);
                    }
                    break;

                case CombatEventType.SquadStrategyChanged:
                    PlaySfx(SfxId.StrategyShift, 0.85f, allowPitchVariance: false, highPriority: true);
                    break;

                case CombatEventType.UnitDied:
                    PlaySfx(SfxId.UnitDeath, 0.92f, allowPitchVariance: false, highPriority: true);
                    break;

                case CombatEventType.BattleEnded:
                    bool isVictory = ContainsIgnoreCase(evt.Description, "Player") ||
                                     ContainsIgnoreCase(evt.Description, "Victory") ||
                                     ContainsIgnoreCase(evt.Description, "Chiến thắng");
                    PlaySfx(isVictory ? SfxId.BattleVictory : SfxId.BattleDefeat, 0.96f, allowPitchVariance: false, highPriority: true);
                    break;
            }
        }

        public void PlaySfx(SfxId id, float volumeScale = 1.0f, bool allowPitchVariance = false, bool highPriority = false)
        {
            if (IsMuted) return;

            if (!_clips.TryGetValue(id, out AudioClip clip) || clip == null)
            {
                return;
            }

            float finalVolume = Mathf.Clamp01(MasterVolume * volumeScale);
            if (finalVolume <= 0.001f) return;

            if (highPriority)
            {
                if (_prioritySource == null) return;
                _prioritySource.pitch = 1.0f;
                _prioritySource.PlayOneShot(clip, finalVolume);
                return;
            }

            if (_combatSource == null) return;
            float now = Time.unscaledTime;
            if (now - _lastCombatPlayTime < MinCombatPlayInterval) return;

            _lastCombatPlayTime = now;
            _combatSource.pitch = allowPitchVariance ? UnityEngine.Random.Range(0.95f, 1.05f) : 1.0f;
            _combatSource.PlayOneShot(clip, finalVolume);
        }

        public void PlayUiClick() => PlaySfx(SfxId.UiClick, 0.55f, allowPitchVariance: true, highPriority: true);
        public void PlayModalOpen() => PlaySfx(SfxId.UiModalOpen, 0.72f, allowPitchVariance: false, highPriority: true);
        public void PlayModalClose() => PlaySfx(SfxId.UiModalClose, 0.70f, allowPitchVariance: false, highPriority: true);
        public void PlayErrorDeny() => PlaySfx(SfxId.ErrorDeny, 0.78f, allowPitchVariance: false, highPriority: true);
        public void PlayFormationPickup() => PlaySfx(SfxId.FormationPickup, 0.74f, allowPitchVariance: false, highPriority: true);
        public void PlayFormationDrop() => PlaySfx(SfxId.FormationDrop, 0.78f, allowPitchVariance: true, highPriority: true);
        public void PlaySkillUpgrade() => PlaySfx(SfxId.SkillUpgrade, 0.88f, allowPitchVariance: false, highPriority: true);
        public void PlaySkillRespec() => PlaySfx(SfxId.SkillRespec, 0.86f, allowPitchVariance: false, highPriority: true);
        public void PlayMapStep() => PlaySfx(SfxId.MapStep, 0.72f, allowPitchVariance: true, highPriority: true);
        public void PlayRelicAcquire() => PlaySfx(SfxId.RelicAcquire, 0.90f, allowPitchVariance: false, highPriority: true);
        public void PlayStatUpgrade() => PlaySfx(SfxId.StatUpgrade, 0.85f, allowPitchVariance: false, highPriority: true);
        public void PlayShopBuyHp() => PlaySfx(SfxId.ShopBuyHp, 0.88f, allowPitchVariance: false, highPriority: true);
        public void PlaySanctuaryHeal() => PlaySfx(SfxId.SanctuaryHeal, 0.88f, allowPitchVariance: false, highPriority: true);
        public void PlayShardBank() => PlaySfx(SfxId.ShardBank, 0.82f, allowPitchVariance: false, highPriority: true);
        public void PlayBossPhaseRoar() => PlaySfx(SfxId.BossPhaseRoar, 0.94f, allowPitchVariance: false, highPriority: true);
        public void PlayVictory() => PlaySfx(SfxId.BattleVictory, 0.96f, allowPitchVariance: false, highPriority: true);
        public void PlayDefeat() => PlaySfx(SfxId.BattleDefeat, 0.92f, allowPitchVariance: false, highPriority: true);

        public AudioClip GetLoadedClip(SfxId id)
        {
            return _clips.TryGetValue(id, out AudioClip clip) ? clip : null;
        }

        public void GetLoadedClipStats(out int loadedFromWav, out int totalIds, out string details)
        {
            SfxId[] all = (SfxId[])Enum.GetValues(typeof(SfxId));
            totalIds = all.Length;
            loadedFromWav = 0;

            var sb = new StringBuilder();
            for (int i = 0; i < all.Length; i++)
            {
                SfxId id = all[i];
                bool fromWav = _loadedFromResource.Contains(id);
                if (fromWav) loadedFromWav++;
                _clips.TryGetValue(id, out AudioClip clip);
                string clipInfo = clip != null
                    ? $"{clip.frequency}Hz {clip.channels}ch {clip.length:F2}s"
                    : "NULL";
                sb.AppendLine($"  [{i + 1:00}] {id,-18} | WAV={fromWav,-5} | {clipInfo}");
            }
            details = sb.ToString();
        }

        // =====================================================================
        // CLIP RESOLUTION & LOADING
        // =====================================================================

        private static SfxId ResolveSkillCastSfx(CombatEvent evt)
        {
            string skill = evt.SkillName ?? string.Empty;
            string source = evt.SourceUnitId ?? string.Empty;

            if (ContainsIgnoreCase(skill, "Meteor")) return SfxId.MeteorStorm;
            if (ContainsIgnoreCase(skill, "Snipe") || ContainsIgnoreCase(skill, "Execute")) return SfxId.ExecuteShot;
            if (ContainsIgnoreCase(skill, "Mark")) return SfxId.MarkTarget;
            if (ContainsIgnoreCase(skill, "Frost") ||
                ContainsIgnoreCase(skill, "Arcane") ||
                ContainsIgnoreCase(skill, "Bolt") ||
                ContainsIgnoreCase(skill, "Shockwave") ||
                ContainsIgnoreCase(skill, "Zap"))
            {
                return SfxId.ArcaneCast;
            }
            if (ContainsIgnoreCase(skill, "Shot") || ContainsIgnoreCase(skill, "Arrow") || ContainsIgnoreCase(skill, "Crossbow"))
            {
                return SfxId.BowShot;
            }
            if (ContainsIgnoreCase(skill, "Heal") || ContainsIgnoreCase(skill, "Mend")) return SfxId.HealChime;
            if (ContainsIgnoreCase(skill, "Shield") || ContainsIgnoreCase(skill, "Protect") || ContainsIgnoreCase(skill, "Mace") || ContainsIgnoreCase(skill, "Guard"))
            {
                return SfxId.ShieldBash;
            }
            if (ContainsIgnoreCase(skill, "Quake") || ContainsIgnoreCase(skill, "Roar") || ContainsIgnoreCase(skill, "Warden") || ContainsIgnoreCase(source, "boss"))
            {
                return SfxId.BossPhaseRoar;
            }
            return SfxId.SwordSlash;
        }

        private static bool ContainsIgnoreCase(string text, string token)
        {
            return !string.IsNullOrEmpty(text) && text.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void LoadAllClips()
        {
            _clips.Clear();
            _loadedFromResource.Clear();
            _bgmMainClip = Resources.Load<AudioClip>(BgmMainResourcePath);
            _bgmCombatClip = Resources.Load<AudioClip>(BgmCombatResourcePath);
            if (_bgmMainClip != null && _bgmMainClip.loadState == AudioDataLoadState.Unloaded)
                _bgmMainClip.LoadAudioData();
            if (_bgmCombatClip != null && _bgmCombatClip.loadState == AudioDataLoadState.Unloaded)
                _bgmCombatClip.LoadAudioData();

            SfxId[] all = (SfxId[])Enum.GetValues(typeof(SfxId));
            for (int i = 0; i < all.Length; i++)
            {
                SfxId id = all[i];
                AudioClip overrideClip = GetCustomOverride(id);
                if (overrideClip != null)
                {
                    _clips[id] = overrideClip;
                    continue;
                }

                AudioClip resourceClip = Resources.Load<AudioClip>(SfxResourcesRoot + id);
                if (resourceClip != null)
                {
                    _clips[id] = resourceClip;
                    _loadedFromResource.Add(id);
                    continue;
                }

                AudioClip fallback = CreateProceduralFallback(id);
                _clips[id] = fallback;
                if (fallback != null)
                {
                    _proceduralFallbackClips.Add(fallback);
                }
            }
        }

        private AudioClip GetCustomOverride(SfxId id)
        {
            switch (id)
            {
                case SfxId.SwordSlash:     return customAttackClip;
                case SfxId.HitLight:       return customHitClip;
                case SfxId.HealChime:      return customHealClip;
                case SfxId.ShieldUp:       return customShieldClip;
                case SfxId.InterceptClang: return customInterceptClip;
                case SfxId.StunImpact:     return customStatusClip;
                case SfxId.StrategyShift:  return customStrategyClip;
                case SfxId.BattleVictory:  return customVictoryClip;
                case SfxId.UiClick:        return customUiClickClip;
                default:                   return null;
            }
        }

        private static AudioClip CreateProceduralFallback(SfxId id)
        {
            float hzA = 260f;
            float hzB = 140f;
            float dur = 0.16f;
            if (id == SfxId.UiClick) { hzA = 420f; hzB = 220f; dur = 0.06f; }
            else if (id == SfxId.BattleVictory) { hzA = 349f; hzB = 523f; dur = 0.35f; }

            int sampleCount = Mathf.Max(1, Mathf.RoundToInt(FallbackSampleRate * dur));
            float[] samples = new float[sampleCount];
            float phase = 0f;
            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / sampleCount;
                float freq = Mathf.Lerp(hzA, hzB, t);
                phase += (2f * Mathf.PI * freq) / FallbackSampleRate;
                samples[i] = Mathf.Sin(phase) * 0.45f * (1f - t);
            }

            AudioClip clip = AudioClip.Create($"Fallback_{id}", sampleCount, 1, FallbackSampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
