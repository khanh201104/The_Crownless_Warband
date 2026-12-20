using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Events;
using CrownlessWarband.Presentation.UI;
using UnityEngine;

namespace CrownlessWarband.Presentation.BattleView
{
    public enum PlaybackSpeedMode
    {
        Speed1x = 0,
        Speed2x = 1,
        Speed4x = 2,
        Instant = 3
    }

    /// <summary>
    /// Bộ điều phối tiêu thụ BattleState.EventQueue theo thời gian thực (GDD Sections 10, 43, 44, 53).
    /// Kích hoạt diễn hoạt Procedural Tweens trên UnitVisualView và chữ nổi chiến thuật trên FloatingTextView.
    /// </summary>
    public class CombatEventPresenter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private BattleSandboxController sandboxController;
        [SerializeField] private BattlefieldGridView gridView;
        [SerializeField] private FloatingTextView floatingTextView;
        [SerializeField] private BattleAudioManager audioManager;
        [SerializeField] private CombatVfxManager vfxManager;

        public PlaybackSpeedMode SpeedMode { get; set; } = PlaybackSpeedMode.Speed1x;
        public bool IsPaused { get; set; } = false;
        public bool IsPlayingEvents => _stepWaitTimer > 0f || (sandboxController != null && sandboxController.CurrentState != null && sandboxController.CurrentState.EventQueue.Count > 0);
        public string CurrentActingUnitId { get; private set; }
        public string LastPresentedEventSummary { get; private set; } = "Ready";
        public event Action<string> OnActingUnitChanged;
        public event Action<CombatEvent> OnCombatEventPresented;

        private BattleState _lastObservedState;
        private float _stepWaitTimer;
        private bool _wasInActiveBattle = true;
        private float _camShakeTimer;
        private float _camShakeDuration;
        private float _camShakeMagnitude;
        private bool _suppressFloatingText;
        private static readonly Vector3 DefaultCameraPos = new Vector3(0f, 0f, -10f);

        private void Awake()
        {
            EnsureReferences();
        }

        private void Update()
        {
            EnsureReferences();
            if (sandboxController == null || sandboxController.CurrentState == null)
            {
                ResetCameraShake();
                return;
            }

            BattleState currentState = sandboxController.CurrentState;

            // Phát hiện Reset trận đấu hoặc sang trận mới -> xóa hiệu ứng cũ và xả event khởi tạo Turn 1 Planning
            if (_lastObservedState != currentState)
            {
                _lastObservedState = currentState;
                _stepWaitTimer = 0f;
                SetActingUnitHighlight(null);
                LastPresentedEventSummary = "Battle Initialized";

                if (floatingTextView != null)
                {
                    floatingTextView.ClearAll();
                }
                vfxManager?.ClearAll();
                ResetCameraShake();

                DrainInitialPlanningBootEvents(currentState);
                return;
            }

            if (sandboxController.ScreenMode != SandboxScreenMode.ActiveBattle)
            {
                if (_wasInActiveBattle)
                {
                    _wasInActiveBattle = false;
                    _stepWaitTimer = 0f;
                    SetActingUnitHighlight(null);
                    if (floatingTextView != null)
                    {
                        floatingTextView.ClearAll();
                    }
                    vfxManager?.ClearAll();
                    ResetCameraShake();
                }
                return;
            }
            _wasInActiveBattle = true;

            if (SpeedMode == PlaybackSpeedMode.Instant)
            {
                if (currentState.EventQueue.Count > 0 || _stepWaitTimer > 0f)
                {
                    SkipAllPendingEvents();
                }
                ResetCameraShake();
                return;
            }

            if (IsPaused)
            {
                ResetCameraShake();
                return;
            }

            UpdateCameraShake(Time.deltaTime);

            if (_stepWaitTimer > 0f)
            {
                _stepWaitTimer -= Time.deltaTime;
                if (_stepWaitTimer > 0f) return;
            }

            if (currentState.EventQueue.Count > 0)
            {
                float baseDelay = PresentNextEventBatch(currentState);
                _stepWaitTimer = baseDelay / GetSpeedMultiplier();
            }
            else if (!string.IsNullOrEmpty(CurrentActingUnitId))
            {
                SetActingUnitHighlight(null);
            }
        }

        public void TriggerCameraShake(float duration, float magnitude)
        {
            float clampedMag = Mathf.Clamp(magnitude, 0f, 0.11f);
            if (clampedMag <= 0f) return;

            if (clampedMag >= _camShakeMagnitude || _camShakeTimer <= 0f)
            {
                _camShakeDuration = Mathf.Max(0.05f, duration);
                _camShakeTimer = _camShakeDuration;
                _camShakeMagnitude = clampedMag;
            }
        }

        private void UpdateCameraShake(float dt)
        {
            if (_camShakeTimer <= 0f) return;

            _camShakeTimer -= dt;
            Camera cam = Camera.main;
            if (cam == null) return;

            if (_camShakeTimer <= 0f)
            {
                _camShakeTimer = 0f;
                _camShakeMagnitude = 0f;
                cam.transform.position = DefaultCameraPos;
                return;
            }

            float damp = _camShakeDuration > 0.0001f ? (_camShakeTimer / _camShakeDuration) : 0f;
            float offsetX = Mathf.Sin(Time.unscaledTime * 68f) * _camShakeMagnitude * damp;
            float offsetY = Mathf.Cos(Time.unscaledTime * 54f) * _camShakeMagnitude * 0.7f * damp;
            cam.transform.position = DefaultCameraPos + new Vector3(offsetX, offsetY, 0f);
        }

        private void ResetCameraShake()
        {
            if (_camShakeTimer <= 0f && _camShakeMagnitude <= 0f) return;

            _camShakeTimer = 0f;
            _camShakeMagnitude = 0f;
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.transform.position = DefaultCameraPos;
            }
        }

        public void CapturePreTurnSnapshot(BattleState state)
        {
            EnsureReferences();
            if (gridView != null && state != null)
            {
                gridView.RefreshBattlefield(state);
                gridView.SnapshotAllUnitsForPlayback(state);
            }
        }

        public void StepSingleEvent()
        {
            EnsureReferences();
            if (sandboxController == null || sandboxController.CurrentState == null) return;

            BattleState currentState = sandboxController.CurrentState;
            if (_lastObservedState != currentState)
            {
                _lastObservedState = currentState;
            }

            if (currentState.EventQueue.Count == 0)
            {
                _stepWaitTimer = 0f;
                SetActingUnitHighlight(null);
                return;
            }

            float baseDelay = PresentNextEventBatch(currentState);
            _stepWaitTimer = baseDelay / GetSpeedMultiplier();
        }

        private float PresentNextEventBatch(BattleState state)
        {
            if (state == null || state.EventQueue == null || state.EventQueue.Count == 0)
            {
                return 0f;
            }

            CombatEvent firstEvt = state.EventQueue.Dequeue();
            float maxDelay = PresentNextEvent(firstEvt, state, playAudio: true);

            if (!IsBatchableImpactEvent(firstEvt))
            {
                return maxDelay;
            }

            int playedAudioMask = 1 << (int)firstEvt.EventType;
            while (state.EventQueue.Count > 0 && CanBatchSimultaneously(firstEvt, state.EventQueue.Peek()))
            {
                CombatEvent siblingEvt = state.EventQueue.Dequeue();
                int typeBit = 1 << (int)siblingEvt.EventType;
                bool playAudio = (playedAudioMask & typeBit) == 0;
                playedAudioMask |= typeBit;

                float siblingDelay = PresentNextEvent(siblingEvt, state, playAudio);
                if (siblingDelay > maxDelay)
                {
                    maxDelay = siblingDelay;
                }
            }

            return maxDelay;
        }

        private static bool IsBatchableImpactEvent(CombatEvent evt)
        {
            if (evt == null || string.IsNullOrEmpty(evt.SkillName)) return false;
            return evt.EventType == CombatEventType.DamageDealt ||
                   evt.EventType == CombatEventType.HealApplied ||
                   evt.EventType == CombatEventType.ShieldApplied ||
                   evt.EventType == CombatEventType.StatusApplied ||
                   evt.EventType == CombatEventType.UnitDied;
        }

        private static bool CanBatchSimultaneously(CombatEvent firstEvt, CombatEvent nextEvt)
        {
            if (!IsBatchableImpactEvent(nextEvt)) return false;
            if (nextEvt.TurnNumber != firstEvt.TurnNumber) return false;

            bool sameSource = string.Equals(nextEvt.SourceUnitId, firstEvt.SourceUnitId, StringComparison.Ordinal);

            // Hiệu ứng tạo khiên từ Di vật (vd: Radiant Sanctuary khi hồi máu tràn trên nhiều đơn vị)
            // được gộp phát đồng thời cùng đợt hồi máu / tạo khiên của cùng người thi triển trong lượt.
            bool isRelicShieldBridge =
                sameSource &&
                (firstEvt.EventType == CombatEventType.HealApplied || firstEvt.EventType == CombatEventType.ShieldApplied) &&
                (nextEvt.EventType == CombatEventType.HealApplied || nextEvt.EventType == CombatEventType.ShieldApplied) &&
                (string.Equals(firstEvt.SkillName, "Radiant Sanctuary", StringComparison.Ordinal) ||
                 string.Equals(nextEvt.SkillName, "Radiant Sanctuary", StringComparison.Ordinal));
            if (isRelicShieldBridge)
            {
                return true;
            }

            if (!string.Equals(nextEvt.SkillName, firstEvt.SkillName, StringComparison.Ordinal)) return false;

            // Hiệu ứng tạo khiên nhiều mục tiêu (từ Di vật hoặc kỹ năng toàn đội) luôn diễn hoạt đồng thời trên tất cả mục tiêu
            if (firstEvt.EventType == CombatEventType.ShieldApplied && nextEvt.EventType == CombatEventType.ShieldApplied)
            {
                return true;
            }

            return sameSource;
        }

        public void SkipAllPendingEvents()
        {
            EnsureReferences();
            if (sandboxController == null || sandboxController.CurrentState == null) return;

            BattleState currentState = sandboxController.CurrentState;
            Queue<CombatEvent> queue = currentState.EventQueue;

            floatingTextView?.ClearAll();
            _suppressFloatingText = true;
            try
            {
                while (queue.Count > 0)
                {
                    CombatEvent evt = queue.Dequeue();
                    PresentNextEvent(evt, currentState);
                }
            }
            finally
            {
                _suppressFloatingText = false;
            }

            _stepWaitTimer = 0f;
            SetActingUnitHighlight(null);
            vfxManager?.ClearAll();
            ResetCameraShake();
        }

        private float PresentNextEvent(CombatEvent evt, BattleState state, bool playAudio = true)
        {
            if (evt == null) return 0f;

            float speedMult = GetSpeedMultiplier();

            LastPresentedEventSummary = !string.IsNullOrEmpty(evt.Description)
                ? evt.Description
                : $"{evt.EventType}: {evt.SkillName}";

            OnCombatEventPresented?.Invoke(evt);
            if (playAudio && audioManager != null && (SpeedMode != PlaybackSpeedMode.Instant || evt.EventType == CombatEventType.BattleEnded))
            {
                audioManager.PlayForCombatEvent(evt);
            }

            switch (evt.EventType)
            {
                case CombatEventType.TurnStarted:
                {
                    if (!_suppressFloatingText && evt.TurnNumber > 1 && floatingTextView != null)
                    {
                        floatingTextView.SpawnTacticalBanner($"=== LƯỢT {evt.TurnNumber} ===", new Color(1f, 0.92f, 0.55f, 1f), 1.4f);
                    }
                    return 0.10f;
                }

                case CombatEventType.PhaseChanged:
                {
                    return 0.10f;
                }

                case CombatEventType.SquadStrategyChanged:
                {
                    if (!_suppressFloatingText && floatingTextView != null)
                    {
                        string bannerMsg = FormatSquadStrategyBanner(evt.Description, out bool isPlayerMsg);
                        Color bannerColor = isPlayerMsg
                            ? new Color(0.28f, 0.92f, 1.0f, 1f)
                            : new Color(1.0f, 0.42f, 0.25f, 1f);
                        floatingTextView.SpawnTacticalBanner(bannerMsg, bannerColor, 1.9f);
                    }
                    return 0.45f;
                }

                case CombatEventType.UnitTurnStarted:
                {
                    SetActingUnitHighlight(evt.SourceUnitId);
                    OnActingUnitChanged?.Invoke(CurrentActingUnitId);
                    return 0.28f;
                }

                case CombatEventType.SkillUsed:
                {
                    UnitState sourceUnit = FindUnitById(state, evt.SourceUnitId);
                    UnitState targetUnit = FindUnitById(state, evt.TargetUnitId);
                    UnitVisualView sourceView = gridView != null ? gridView.GetUnitVisual(evt.SourceUnitId) : null;
                    UnitVisualView targetView = gridView != null ? gridView.GetUnitVisual(evt.TargetUnitId) : null;

                    if (sourceView != null)
                    {
                        int energyCost = 0;
                        int energyGain = 15;
                        if (sourceUnit != null && !string.IsNullOrEmpty(evt.SkillName))
                        {
                            for (int s = 0; s < sourceUnit.Skills.Count; s++)
                            {
                                var sk = sourceUnit.Skills[s];
                                if (sk != null && sk.Name == evt.SkillName)
                                {
                                    energyCost = sk.EnergyCost;
                                    energyGain = (sk.Slot == SkillSlotType.BasicAttack) ? 20 : 0;
                                    break;
                                }
                            }
                        }
                        sourceView.ApplyVisualSkillUsed(energyCost, energyGain);

                        if (sourceUnit != null && targetUnit != null && sourceUnit.Team != targetUnit.Team && targetView != null)
                        {
                            sourceView.PlayAttackLunge(targetView.transform.position);

                            Vector3 sourcePos = sourceView.transform.position;
                            Vector3 targetPos = targetView.transform.position;
                            bool flipLeft = targetPos.x < sourcePos.x;

                            CombatVfxType spawnedPrimary = CombatVfxType.ImpactHit;
                            if (sourceUnit.Role == UnitRole.Ranger ||
                                sourceUnit.Role == UnitRole.Mage ||
                                sourceUnit.Role == UnitRole.Medic)
                            {
                                CombatVfxType projType;
                                if (sourceUnit.Role == UnitRole.Ranger)
                                {
                                    projType = CombatVfxType.ProjArrow;
                                }
                                else if (sourceUnit.Role == UnitRole.Mage)
                                {
                                    projType = sourceUnit.Team == TeamSide.Player
                                        ? CombatVfxType.ProjArcane
                                        : CombatVfxType.ProjBlight;
                                }
                                else
                                {
                                    projType = sourceUnit.Team == TeamSide.Player
                                        ? CombatVfxType.ProjHolyBolt
                                        : CombatVfxType.ProjBlight;
                                }
                                spawnedPrimary = projType;
                                Vector3 torsoOffset = new Vector3(0f, 0.42f, 0f);
                                Color? projTint = IsFrostSkill(evt.SkillName)
                                    ? (Color?)new Color(0.45f, 0.90f, 1.00f, 1f)
                                    : null;
                                vfxManager?.SpawnAnimatedProjectile(projType, sourcePos + torsoOffset, targetPos + torsoOffset, projTint, 1f, speedMult);
                                if (projTint.HasValue)
                                {
                                    vfxManager?.SpawnShockwave(targetPos + new Vector3(0f, 0.20f, 0f), new Color(0.50f, 0.94f, 1.00f, 0.92f), 1.35f, 0.28f, speedMult);
                                }
                            }
                            else
                            {
                                CombatVfxType meleeType;
                                if (sourceUnit.BossPhase > 0)
                                {
                                    meleeType = CombatVfxType.SlamEarthshatter;
                                }
                                else if (sourceUnit.Team == TeamSide.Player)
                                {
                                    meleeType = CombatVfxType.SlashSteel;
                                }
                                else
                                {
                                    meleeType = CombatVfxType.SlashBrutal;
                                }

                                spawnedPrimary = meleeType;
                                Vector3 meleePos = meleeType == CombatVfxType.SlamEarthshatter
                                    ? targetPos + new Vector3(0f, -0.30f, 0f)
                                    : targetPos + new Vector3(0f, 0.40f, 0f);
                                vfxManager?.SpawnVfx(meleeType, meleePos, null, 1f, flipLeft, speedMult);
                            }

                            if (IsHeavyAoESkill(evt.SkillName))
                            {
                                string skillName = evt.SkillName ?? string.Empty;
                                if (skillName.IndexOf("Meteor", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    vfxManager?.SpawnVfx(CombatVfxType.AoEMeteorStorm, targetPos + new Vector3(0f, -0.35f, 0f), null, 1f, false, speedMult);
                                    TriggerCameraShake(0.24f, 0.09f);
                                }
                                else if (skillName.IndexOf("Shockwave", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         skillName.IndexOf("Nova", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    vfxManager?.SpawnVfx(CombatVfxType.AoEAbyssalNova, targetPos + new Vector3(0f, 0.35f, 0f), null, 1f, false, speedMult);
                                    TriggerCameraShake(0.24f, 0.09f);
                                }
                                else
                                {
                                    if (spawnedPrimary != CombatVfxType.SlamEarthshatter)
                                    {
                                        vfxManager?.SpawnVfx(CombatVfxType.SlamEarthshatter, targetPos + new Vector3(0f, -0.30f, 0f), null, 1.15f, flipLeft, speedMult);
                                    }
                                    TriggerCameraShake(0.22f, 0.08f);
                                }
                            }
                        }
                        else
                        {
                            sourceView.PlayPulseEffect(Color.cyan);
                        }

                        SpawnOutwardFloatingText(
                            sourceView,
                            evt.SkillName,
                            new Color(1.0f, 0.92f, 0.34f, 1f),
                            FloatingTextKind.SkillCallout,
                            yOffset: 0.24f,
                            sideOffset: 0f,
                            duration: 1.65f,
                            fontSize: 17,
                            riseSpeed: 0.32f
                        );
                    }
                    return 0.42f;
                }

                case CombatEventType.InterceptionTriggered:
                {
                    UnitVisualView guardianView = gridView != null ? gridView.GetUnitVisual(evt.SourceUnitId) : null;
                    UnitVisualView allyView = gridView != null ? gridView.GetUnitVisual(evt.TargetUnitId) : null;

                    if (guardianView != null)
                    {
                        if (allyView != null)
                        {
                            guardianView.PlayInterceptSlide(allyView.transform.position);
                        }

                        bool faceLeft = guardianView.transform.position.x > 0f;
                        vfxManager?.SpawnVfx(CombatVfxType.DefenseShieldDome, guardianView.transform.position + new Vector3(0f, 0.42f, 0f), null, 1.15f, faceLeft, speedMult);
                        TriggerCameraShake(0.14f, 0.05f);

                        SpawnOutwardFloatingText(
                            guardianView,
                            "CHẮN ĐÒN!",
                            new Color(0.32f, 1.0f, 0.84f, 1f),
                            FloatingTextKind.StatusBadge,
                            yOffset: 0.36f,
                            sideOffset: 0f,
                            duration: 2.25f,
                            fontSize: 24,
                            riseSpeed: 0.38f
                        );
                    }
                    return 0.48f;
                }

                case CombatEventType.DamageDealt:
                {
                    if (!string.IsNullOrEmpty(evt.TargetUnitId))
                    {
                        UnitVisualView targetView = gridView != null ? gridView.GetUnitVisual(evt.TargetUnitId) : null;
                        if (targetView != null)
                        {
                            targetView.ApplyVisualDamage(evt.Value);
                            targetView.PlayHitShake();

                            bool heavyHit = evt.IsCritical || evt.Value >= 40;
                            bool isFrostHit = IsFrostSkill(evt.SkillName);
                            Color? hitTint = evt.IsCritical
                                ? (Color?)new Color(1.00f, 0.82f, 0.24f, 1f)
                                : (isFrostHit ? (Color?)new Color(0.48f, 0.92f, 1.00f, 1f) : null);
                            vfxManager?.SpawnVfx(
                                heavyHit ? CombatVfxType.ImpactHeavyCrit : CombatVfxType.ImpactHit,
                                targetView.transform.position + new Vector3(0f, 0.42f, 0f),
                                hitTint,
                                evt.IsCritical ? 1.25f : 1f,
                                false,
                                speedMult);
                            if (heavyHit)
                            {
                                TriggerCameraShake(evt.IsCritical ? 0.22f : 0.16f, evt.IsCritical ? 0.085f : 0.06f);
                            }

                            FloatingTextKind dmgKind = evt.IsCritical
                                ? FloatingTextKind.Critical
                                : (evt.Value >= 45 ? FloatingTextKind.HeavyDamage : FloatingTextKind.NormalDamage);
                            int fontSize = evt.IsCritical ? 31 : (evt.Value >= 45 ? 28 : 24);
                            string dmgText = evt.IsCritical ? $"CRIT! -{evt.Value}" : $"-{evt.Value}";
                            Color dmgColor = evt.IsCritical ? new Color(1.0f, 0.86f, 0.22f, 1f) : new Color(1.0f, 0.34f, 0.26f, 1f);
                            SpawnOutwardFloatingText(
                                targetView,
                                dmgText,
                                dmgColor,
                                dmgKind,
                                yOffset: 0.22f,
                                sideOffset: 0.28f,
                                duration: evt.IsCritical ? 2.40f : 1.95f,
                                fontSize: fontSize,
                                riseSpeed: 0.48f,
                                outwardArcSpeed: evt.IsCritical ? 0.55f : 0.32f
                            );
                        }
                    }
                    else
                    {
                        int splashCount = 0;
                        if (gridView != null && state != null)
                        {
                            for (int i = 0; i < state.Units.Count; i++)
                            {
                                var u = state.Units[i];
                                if (u == null || !u.IsAlive) continue;
                                UnitVisualView uView = gridView.GetUnitVisual(u.InstanceId);
                                if (uView != null)
                                {
                                    uView.ApplyVisualDamage(Math.Max(1, (int)(u.MaxHP * 0.05f)));
                                    if (splashCount < 6)
                                    {
                                        vfxManager?.SpawnVfx(
                                            CombatVfxType.EnvAcidRain,
                                            uView.transform.position + new Vector3(0f, -0.35f, 0f),
                                            null,
                                            0.90f,
                                            false,
                                            speedMult);
                                        splashCount++;
                                    }
                                }
                            }
                        }
                        vfxManager?.SpawnVfx(CombatVfxType.EnvAcidRain, new Vector3(0f, -0.45f, 0f), null, 1.35f, false, speedMult);
                        if (!_suppressFloatingText && floatingTextView != null)
                        {
                            floatingTextView.SpawnTacticalBanner("ACID RAIN (-5% HP)", new Color(0.68f, 0.95f, 0.25f, 1f), 1.6f);
                        }
                    }
                    return 0.34f;
                }

                case CombatEventType.HealApplied:
                {
                    UnitVisualView targetView = gridView != null ? gridView.GetUnitVisual(evt.TargetUnitId) : null;
                    if (targetView != null)
                    {
                        targetView.ApplyVisualHeal(evt.Value);
                        targetView.PlayPulseEffect(Color.green);

                        UnitState healer = FindUnitById(state, evt.SourceUnitId);
                        Color healTint = (healer != null && healer.Team == TeamSide.Enemy)
                            ? new Color(0.76f, 0.45f, 1.0f, 1f)
                            : Color.white;
                        vfxManager?.SpawnVfx(
                            CombatVfxType.SupportHeal,
                            targetView.transform.position + new Vector3(0f, -0.35f, 0f),
                            healTint,
                            1f,
                            false,
                            speedMult);

                        SpawnOutwardFloatingText(
                            targetView,
                            $"+{evt.Value} HP",
                            new Color(0.32f, 1.0f, 0.48f, 1f),
                            FloatingTextKind.Heal,
                            yOffset: 0.20f,
                            sideOffset: 0.26f,
                            duration: 2.15f,
                            fontSize: 24,
                            riseSpeed: 0.44f,
                            outwardArcSpeed: 0.24f
                        );
                    }
                    return 0.30f;
                }

                case CombatEventType.ShieldApplied:
                {
                    UnitVisualView targetView = gridView != null ? gridView.GetUnitVisual(evt.TargetUnitId) : null;
                    if (targetView != null)
                    {
                        targetView.ApplyVisualShield(evt.Value);
                        targetView.PlayPulseEffect(Color.cyan);
                        bool faceLeft = targetView.transform.position.x > 0f;
                        vfxManager?.SpawnVfx(CombatVfxType.DefenseShieldDome, targetView.transform.position + new Vector3(0f, 0.42f, 0f), null, 0.85f, faceLeft, speedMult);
                        SpawnOutwardFloatingText(
                            targetView,
                            $"+{evt.Value} GIÁP",
                            new Color(0.38f, 0.92f, 1.0f, 1f),
                            FloatingTextKind.Shield,
                            yOffset: 0.42f,
                            sideOffset: 0.26f,
                            duration: 2.15f,
                            fontSize: 24,
                            riseSpeed: 0.44f,
                            outwardArcSpeed: 0.24f
                        );
                    }
                    return 0.30f;
                }

                case CombatEventType.StatusApplied:
                {
                    string unitId = !string.IsNullOrEmpty(evt.TargetUnitId) ? evt.TargetUnitId : evt.SourceUnitId;
                    UnitVisualView unitView = gridView != null ? gridView.GetUnitVisual(unitId) : null;
                    string badgeText = ResolveStatusBadgeText(evt);
                    bool isFrostStatus = IsFrostSkill(evt.SkillName);
                    Color badgeColor = isFrostStatus
                        ? new Color(0.48f, 0.94f, 1.00f, 1f)
                        : (badgeText == "MARKED!"
                            ? new Color(1.00f, 0.36f, 0.24f, 1f)
                            : (badgeText == "STUNNED!"
                                ? new Color(0.95f, 0.78f, 0.22f, 1f)
                                : new Color(1.0f, 0.78f, 0.20f, 1f)));

                    if (unitView != null)
                    {
                        unitView.ApplyVisualStatus(evt.Description);
                        unitView.PlayPulseEffect(badgeColor);

                        if (badgeText == "PHASE 2!" || badgeText == "PHASE 3!")
                        {
                            Color phaseTint = badgeText == "PHASE 3!"
                                ? new Color(1.0f, 0.45f, 0.45f, 1f)
                                : Color.white;
                            vfxManager?.SpawnVfx(
                                CombatVfxType.BossPhaseBurst,
                                unitView.transform.position + new Vector3(0f, -0.40f, 0f),
                                phaseTint,
                                1f,
                                false,
                                speedMult);
                            TriggerCameraShake(0.28f, 0.10f);
                        }
                        else if (badgeText == "STUNNED!")
                        {
                            Color? stunTint = isFrostStatus ? (Color?)new Color(0.48f, 0.94f, 1.00f, 1f) : null;
                            vfxManager?.SpawnVfx(
                                CombatVfxType.StatusStun,
                                unitView.transform.position + new Vector3(0f, 0.45f, 0f),
                                stunTint,
                                1f,
                                false,
                                speedMult);
                        }
                        else if (badgeText == "MARKED!")
                        {
                            vfxManager?.SpawnVfx(
                                CombatVfxType.StatusMark,
                                unitView.transform.position + new Vector3(0f, 0.42f, 0f),
                                null,
                                1f,
                                false,
                                speedMult);
                        }
                        else
                        {
                            vfxManager?.SpawnShockwave(unitView.transform.position, badgeColor, 1.45f, 0.30f, speedMult);
                        }

                        SpawnOutwardFloatingText(
                            unitView,
                            badgeText,
                            badgeColor,
                            FloatingTextKind.StatusBadge,
                            yOffset: 0.38f,
                            sideOffset: 0f,
                            duration: 2.30f,
                            fontSize: 24,
                            riseSpeed: 0.36f
                        );
                    }
                    return 0.32f;
                }

                case CombatEventType.UnitDied:
                {
                    string deadUnitId = !string.IsNullOrEmpty(evt.TargetUnitId) ? evt.TargetUnitId : evt.SourceUnitId;
                    UnitVisualView deadView = gridView != null ? gridView.GetUnitVisual(deadUnitId) : null;
                    if (deadView != null)
                    {
                        deadView.ApplyVisualDeath();
                        deadView.PlayHitShake(0.40f, 0.22f);
                        vfxManager?.SpawnVfx(CombatVfxType.UnitDefeated, deadView.transform.position + new Vector3(0f, 0.38f, 0f), null, 1.15f, false, speedMult);
                        TriggerCameraShake(0.20f, 0.07f);
                        SpawnOutwardFloatingText(
                            deadView,
                            "HẠ GỤC!",
                            new Color(1.00f, 0.24f, 0.30f, 1f),
                            FloatingTextKind.StatusBadge,
                            yOffset: 0.34f,
                            sideOffset: 0f,
                            duration: 2.35f,
                            fontSize: 24,
                            riseSpeed: 0.36f
                        );
                    }
                    return 0.40f;
                }

                case CombatEventType.BattleEnded:
                {
                    SetActingUnitHighlight(null);
                    if (floatingTextView != null && !string.IsNullOrEmpty(evt.Description))
                    {
                        bool isPlayerWin = evt.Description.IndexOf("Victory", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                           evt.Description.IndexOf("Player", StringComparison.OrdinalIgnoreCase) >= 0;
                        Color endColor = isPlayerWin
                            ? new Color(0.35f, 1.0f, 0.45f, 1f)
                            : new Color(1.0f, 0.82f, 0.25f, 1f);
                        floatingTextView.SpawnTacticalBanner(evt.Description, endColor, 2.5f);
                    }
                    return 0.25f;
                }

                default:
                    return 0.15f;
            }
        }

        private void DrainInitialPlanningBootEvents(BattleState state)
        {
            if (state == null || state.CurrentTurn != 1 || state.CurrentPhase != TurnPhase.Planning) return;

            while (state.EventQueue.Count > 0)
            {
                CombatEvent bootEvt = state.EventQueue.Dequeue();
                if (bootEvt != null && !string.IsNullOrEmpty(bootEvt.Description))
                {
                    LastPresentedEventSummary = bootEvt.Description;
                }
            }
        }

        private void SetActingUnitHighlight(string unitInstanceId)
        {
            CurrentActingUnitId = unitInstanceId;

            if (gridView == null || _lastObservedState == null) return;

            for (int i = 0; i < _lastObservedState.Units.Count; i++)
            {
                UnitState u = _lastObservedState.Units[i];
                if (u == null) continue;

                UnitVisualView view = gridView.GetUnitVisual(u.InstanceId);
                if (view != null)
                {
                    view.SetActingTurnHighlight(!string.IsNullOrEmpty(unitInstanceId) && u.InstanceId == unitInstanceId);
                }
            }
        }

        private float GetSpeedMultiplier()
        {
            switch (SpeedMode)
            {
                case PlaybackSpeedMode.Speed2x: return 2f;
                case PlaybackSpeedMode.Speed4x: return 4f;
                case PlaybackSpeedMode.Instant: return 1000f;
                default: return 1f;
            }
        }

        private void OnDestroy()
        {
            ResetCameraShake();
        }

        private void EnsureReferences()
        {
            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
            }

            if (gridView == null)
            {
                gridView = FindFirstObjectByType<BattlefieldGridView>();
            }

            if (floatingTextView == null)
            {
                floatingTextView = FindFirstObjectByType<FloatingTextView>();
                if (floatingTextView == null)
                {
                    floatingTextView = gameObject.AddComponent<FloatingTextView>();
                }
            }

            if (audioManager == null)
            {
                audioManager = FindFirstObjectByType<BattleAudioManager>();
                if (audioManager == null)
                {
                    audioManager = gameObject.AddComponent<BattleAudioManager>();
                }
            }

            if (vfxManager == null)
            {
                vfxManager = FindFirstObjectByType<CombatVfxManager>();
                if (vfxManager == null)
                {
                    vfxManager = gameObject.AddComponent<CombatVfxManager>();
                }
            }
        }

        private void SpawnOutwardFloatingText(
            UnitVisualView view,
            string text,
            Color color,
            FloatingTextKind kind,
            float yOffset,
            float sideOffset,
            float duration,
            int fontSize,
            float riseSpeed,
            float outwardArcSpeed = 0f)
        {
            if (_suppressFloatingText || floatingTextView == null || view == null || string.IsNullOrEmpty(text)) return;

            float dirSign = view.transform.position.x >= 0f ? 1f : -1f;
            float sideSign = sideOffset > 0f ? (dirSign * sideOffset) : 0f;
            float arcVel = outwardArcSpeed > 0f ? (dirSign * outwardArcSpeed) : 0f;
            Vector3 spawnPos = view.transform.position + new Vector3(sideSign, yOffset, 0f);
            floatingTextView.SpawnFloatingText(spawnPos, text, color, kind, duration, fontSize, riseSpeed, arcVel);
        }

        private static bool IsFrostSkill(string skillName)
        {
            return !string.IsNullOrEmpty(skillName) &&
                   skillName.IndexOf("Frost", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsHeavyAoESkill(string skillName)
        {
            if (string.IsNullOrEmpty(skillName)) return false;
            return skillName.IndexOf("Sweep", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   skillName.IndexOf("Tempest", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   skillName.IndexOf("Meteor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   skillName.IndexOf("Breaker", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   skillName.IndexOf("Overdrive", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   skillName.IndexOf("Shockwave", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   skillName.IndexOf("Nova", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static UnitState FindUnitById(BattleState state, string instanceId)
        {
            if (state == null || string.IsNullOrEmpty(instanceId)) return null;

            for (int i = 0; i < state.Units.Count; i++)
            {
                UnitState u = state.Units[i];
                if (u != null && u.InstanceId == instanceId)
                {
                    return u;
                }
            }
            return null;
        }

        private static string ResolveStatusBadgeText(CombatEvent evt)
        {
            string desc = evt.Description ?? string.Empty;
            string skill = evt.SkillName ?? string.Empty;

            if (desc.IndexOf("PHASE 2", StringComparison.OrdinalIgnoreCase) >= 0) return "PHASE 2!";
            if (desc.IndexOf("PHASE 3", StringComparison.OrdinalIgnoreCase) >= 0) return "PHASE 3!";
            if (desc.IndexOf("stun", StringComparison.OrdinalIgnoreCase) >= 0) return "STUNNED!";
            if (desc.IndexOf("mark", StringComparison.OrdinalIgnoreCase) >= 0) return "MARKED!";
            if (desc.IndexOf("energy", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                int amount = evt.Value > 0 ? evt.Value : 15;
                return $"+{amount} ENERGY";
            }

            return !string.IsNullOrEmpty(skill) ? skill.ToUpperInvariant() : "STATUS!";
        }

        private static string FormatSquadStrategyBanner(string rawDesc, out bool isPlayerMsg)
        {
            string desc = (rawDesc ?? string.Empty).Trim();
            isPlayerMsg = desc.StartsWith("Player", StringComparison.OrdinalIgnoreCase);

            int colonIdx = desc.IndexOf(':');
            int arrowIdx = desc.IndexOf("->", StringComparison.Ordinal);
            if (colonIdx >= 0 && arrowIdx > colonIdx)
            {
                string oldToken = desc.Substring(colonIdx + 1, arrowIdx - (colonIdx + 1)).Trim();
                string newToken = desc.Substring(arrowIdx + 2).Trim().TrimEnd('.');
                string oldVi = TranslateSquadStrategyToken(oldToken);
                string newVi = TranslateSquadStrategyToken(newToken);
                string teamPrefix = isPlayerMsg ? "Chiến thuật đội Ta" : "Chiến thuật phe Địch";
                return $"{teamPrefix}: {oldVi} → {newVi}";
            }

            return isPlayerMsg
                ? $"Chiến thuật đội Ta cập nhật: {desc}"
                : $"Chiến thuật phe Địch cập nhật: {desc}";
        }

        private static string TranslateSquadStrategyToken(string token)
        {
            switch (token)
            {
                case "Balanced": return "Cân Bằng";
                case "DirectAssault": return "Đánh Thẳng";
                case "BacklineDive": return "Đánh Hàng Sau";
                case "FocusFire": return "Dồn Sát Thương";
                case "ProtectBackline": return "Giữ Hàng Sau";
                case "AntiHeal": return "Cắt Hồi Máu";
                case "Attrition": return "Đánh Bào Mòn";
                case "Defensive": return "Phòng Thủ";
                default: return token;
            }
        }
    }
}

