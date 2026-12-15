using System;
using System.Text;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Presentation.UI;
using TMPro;
using UnityEngine;

namespace CrownlessWarband.Presentation.BattleView
{
    /// <summary>
    /// Đại diện trực quan 2D cho một UnitState trên sàn đấu (GDD Sections 8, 9, 43).
    /// Quản lý Sprite nhân vật theo Role/Team, thanh HP/Shield/Energy và nhãn trạng thái nổi.
    /// </summary>
    public class UnitVisualView : MonoBehaviour
    {
        private const float BarWidth = 0.72f;
        private const float HpBarHeight = 0.072f;
        private const float ShieldBarHeight = 0.044f;
        private const float EnergyBarHeight = 0.040f;
        private const int MaxWorldStatusBadges = 4;

        public string UnitInstanceId { get; private set; }
        public bool IsVisibleOnBattlefield { get; set; } = true;
        public bool SuppressOverheadGui { get; set; }
        public bool ShowCompactNameOnly { get; set; }
        public bool IsBeingDragged { get; private set; }
        public event Action<string, Vector3> OnUnitPointerDown;
        public event Action<string, Vector3> OnUnitPointerDrag;
        public event Action<string, Vector3> OnUnitPointerUp;

        private SpriteRenderer _shadowRenderer;
        private SpriteRenderer _selectionRingRenderer;
        private SpriteRenderer _bodyRenderer;

        private SpriteRenderer _hpBgRenderer;
        private SpriteRenderer _hpTrailRenderer;
        private SpriteRenderer _hpFillRenderer;
        private SpriteRenderer _shieldBgRenderer;
        private SpriteRenderer _shieldFillRenderer;
        private SpriteRenderer _energyBgRenderer;
        private SpriteRenderer _energyFillRenderer;

        private BoxCollider2D _collider;
        private Color _aliveBodyColor;
        private bool _usesCustomSprite;
        private bool _hasAnimatedSprite;
        private UnitSpriteAnimationSet _animSet;
        private UnitAnimState _currentAnimState;
        private int _animFrameIndex;
        private float _animTimer;
        private float _animFrameDuration = 0.183f;
        private bool _isBoss;
        private bool _isInitialized;
        private bool _hasInitialPosition;
        private bool _isAlive = true;
        private bool _isSelected;
        private bool _isActingUnit;
        private Vector3 _dragWorldPos;

        private Vector3 _baseWorldPos;
        private Vector3 _baseBodyScale;
        private Vector3 _baseRingScale;

        // Trạng thái diễn hoạt Procedural Tweens (Zero-GC)
        private float _lungeTimer;
        private float _lungeDuration = 0.36f;
        private Vector3 _lungeOffsetTarget;

        private float _interceptTimer;
        private float _interceptDuration = 0.48f;
        private Vector3 _interceptWorldPos;

        private float _shakeTimer;
        private float _shakeDuration = 0.30f;
        private float _shakeMagnitude = 0.16f;

        private float _pulseTimer;
        private float _pulseDuration = 0.35f;
        private float _pulsePeakScale = 1.22f;

        private float _flashTimer;
        private float _flashDuration = 0.30f;
        private Color _flashColor = Color.white;

        private float _hpBarY;
        private float _shieldBarY;
        private float _energyBarY;

        // Trạng thái hiển thị từng bước (Step-by-Step Playback Snapshot)
        private int _displayHp;
        private int _displayMaxHp = 1;
        private int _displayShield;
        private int _displayEnergy;
        private int _displayMaxEnergy = 100;
        private bool _displayStun;
        private bool _displayMark;
        private bool _displayProt;
        private int _displayBossPhase;
        private float _deathFadeTimer;
        private const float DeathFadeDuration = 0.35f;
        private UnitState _lastSyncedUnit;

        private float _trailHpRatio = 1f;
        private float _targetHpRatio = 1f;
        private float _trailHoldTimer = 0f;
        private const float TrailHoldDuration = 0.18f;
        private const float TrailShrinkSpeed = 0.90f;

        // Cache dữ liệu hiển thị Overhead TMP để tránh cấp phát chuỗi mỗi frame
        private TextMeshPro _overheadTmp;
        private SpriteRenderer _overheadBgRenderer;
        private string _cachedLabelText = string.Empty;

        public int DisplayHp => _displayHp;
        public int DisplayMaxHp => _displayMaxHp;
        public int DisplayShield => _displayShield;
        public int DisplayEnergy => _displayEnergy;
        public int DisplayMaxEnergy => _displayMaxEnergy;
        public int DisplayBossPhase => _displayBossPhase;
        public bool DisplayIsAlive => _isAlive;
        public bool DisplayIsStunned => _displayStun;
        public bool DisplayIsMarked => _displayMark;
        public bool DisplayIsProtecting => _displayProt;
        private int _lastHp = -1;
        private int _lastMaxHp = -1;
        private int _lastShield = -1;
        private bool _lastStun;
        private bool _lastMark;
        private bool _lastProt;
        private int _lastBossPhase = -1;
        private EnemyAffixType _lastAffix = EnemyAffixType.None;
        private string _lastName;
        private bool _lastIsBoss;
        private bool _lastSelectedLabelState;
        private bool _lastCompactNameOnlyState;

        private readonly SpriteRenderer[] _badgeBgRenderers = new SpriteRenderer[MaxWorldStatusBadges];
        private readonly SpriteRenderer[] _badgeIconRenderers = new SpriteRenderer[MaxWorldStatusBadges];
        private readonly string[] _badgeKeysBuffer = new string[MaxWorldStatusBadges];
        private Sprite _badgeBgSprite;

        private static readonly StringBuilder _labelSb = new StringBuilder(160);

        public void Initialize(UnitState unit, Sprite defaultSquareSprite, Sprite customRoleSprite = null)
        {
            if (unit == null) return;

            UnitInstanceId = unit.InstanceId;
            gameObject.name = $"Unit_{unit.Team}_{unit.Name}_{unit.InstanceId}";
            _isBoss = unit.BossPhase > 0 || unit.InstanceId == "e_boss_warden";
            float bossMultiplier = _isBoss ? 1.35f : 1.0f;

            _collider = GetComponent<BoxCollider2D>();
            if (_collider == null)
            {
                _collider = gameObject.AddComponent<BoxCollider2D>();
            }
            _collider.size = new Vector2(0.95f * bossMultiplier, 1.15f * bossMultiplier);

            if (!_isInitialized)
            {
                _shadowRenderer = CreateChildRenderer("DropShadow", 0);
                _selectionRingRenderer = CreateChildRenderer("SelectionRing", 1);
                _bodyRenderer = CreateChildRenderer("BodySprite", 2);

                _hpBgRenderer = CreateChildRenderer("HpBarBg", 4);
                _hpTrailRenderer = CreateChildRenderer("HpBarTrail", 5);
                _hpFillRenderer = CreateChildRenderer("HpBarFill", 6);

                _shieldBgRenderer = CreateChildRenderer("ShieldBarBg", 4);
                _shieldFillRenderer = CreateChildRenderer("ShieldBarFill", 7); // Chèn trực tiếp lên trên thanh HP (order 6)

                _energyBgRenderer = CreateChildRenderer("EnergyBarBg", 4);
                _energyFillRenderer = CreateChildRenderer("EnergyBarFill", 6);
                _overheadBgRenderer = CreateChildRenderer("OverheadLabelBg", 19);
                _overheadBgRenderer.sprite = ProceduralUnitArtFactory.GetRoundedBarSprite() ?? defaultSquareSprite;
                _overheadBgRenderer.color = new Color(0.06f, 0.05f, 0.04f, 0.80f);
                _overheadBgRenderer.enabled = false;
                _overheadTmp = CreateOverheadLabel();

                _badgeBgSprite = ProceduralUnitArtFactory.GetRoundedBarSprite();
                for (int b = 0; b < MaxWorldStatusBadges; b++)
                {
                    SpriteRenderer bgSr = CreateChildRenderer($"StatusBadgeBg_{b}", 22);
                    bgSr.sprite = _badgeBgSprite != null ? _badgeBgSprite : defaultSquareSprite;
                    bgSr.color = new Color(0.05f, 0.08f, 0.14f, 0.90f);
                    bgSr.transform.localScale = new Vector3(0.22f, 0.22f, 1f);
                    bgSr.enabled = false;
                    _badgeBgRenderers[b] = bgSr;

                    SpriteRenderer icSr = CreateChildRenderer($"StatusBadgeIcon_{b}", 23);
                    icSr.enabled = false;
                    _badgeIconRenderers[b] = icSr;
                }

                _isInitialized = true;
            }

            _usesCustomSprite = customRoleSprite != null;
            _animSet = null;
            _hasAnimatedSprite = !_usesCustomSprite && UnitSpriteAnimationSet.TryGet(unit.Team, unit.Role, _isBoss, out _animSet);
            _aliveBodyColor = Color.white;

            _shadowRenderer.sprite = ProceduralUnitArtFactory.GetDropShadowSprite();
            _shadowRenderer.color = new Color(0f, 0f, 0f, 0.58f);
            float shadowY = _hasAnimatedSprite ? -0.45f : -0.45f * bossMultiplier;
            float shadowWidthMul = _isBoss ? 1.38f : (unit.Role == UnitRole.Guardian && unit.Team == TeamSide.Enemy ? 1.18f : 1.0f);
            _shadowRenderer.transform.localPosition = new Vector3(0f, shadowY, 0f);
            _shadowRenderer.transform.localScale = new Vector3(0.92f * shadowWidthMul, 0.34f * shadowWidthMul, 1f);

            _selectionRingRenderer.sprite = ProceduralUnitArtFactory.GetGroundRingSprite();
            _selectionRingRenderer.color = new Color(0.25f, 1.0f, 0.9f, 0.9f);
            _selectionRingRenderer.transform.localPosition = new Vector3(0f, shadowY + 0.02f, 0f);
            _baseRingScale = new Vector3(1.16f * shadowWidthMul, 0.48f * shadowWidthMul, 1f);
            _selectionRingRenderer.transform.localScale = _baseRingScale;
            _selectionRingRenderer.enabled = false;

            Sprite bodySprite;
            if (_usesCustomSprite)
            {
                bodySprite = customRoleSprite;
            }
            else if (_hasAnimatedSprite)
            {
                bodySprite = _animSet.IdleFrames[0];
            }
            else
            {
                bodySprite = ProceduralUnitArtFactory.GetUnitSprite(unit.Role, unit.Team, _isBoss);
            }

            _bodyRenderer.sprite = bodySprite;
            if (_hasAnimatedSprite)
            {
                _bodyRenderer.transform.localPosition = new Vector3(0f, -0.45f, 0f);
                float uniformScale = UnitSpriteAnimationSet.UniformSpriteScale;
                _baseBodyScale = new Vector3(uniformScale, uniformScale, 1f);
                SetAnimState(UnitAnimState.Idle, true);
            }
            else
            {
                _bodyRenderer.transform.localPosition = Vector3.zero;
                float targetSize = 1.04f * bossMultiplier;
                if (bodySprite != null && bodySprite.bounds.size.x > 0.001f && bodySprite.bounds.size.y > 0.001f)
                {
                    float maxDim = Mathf.Max(bodySprite.bounds.size.x, bodySprite.bounds.size.y);
                    float uniformScale = targetSize / maxDim;
                    _baseBodyScale = new Vector3(uniformScale, uniformScale, 1f);
                }
                else
                {
                    _baseBodyScale = new Vector3(targetSize, targetSize, 1f);
                }
            }
            _bodyRenderer.transform.localScale = _baseBodyScale;

            // Sắp xếp thanh HP (kèm lớp khiên trắng chèn trực tiếp lên thanh HP) và thanh Energy phía trên thân nhân vật
            float topBodyEdge = _hasAnimatedSprite ? _animSet.TopBarLocalY : (0.52f * bossMultiplier);
            _energyBarY = topBodyEdge + 0.020f;
            _hpBarY = _energyBarY + 0.068f;
            _shieldBarY = _hpBarY;

            SetupBarSprites(ProceduralUnitArtFactory.GetRoundedBarSprite(), unit.Team);
            UpdateOverheadLabelTransform();

            _hasInitialPosition = false;
            _isSelected = false;
            _isActingUnit = false;
            IsBeingDragged = false;
            _lungeTimer = 0f;
            _interceptTimer = 0f;
            _shakeTimer = 0f;
            _pulseTimer = 0f;
            _flashTimer = 0f;
            _lastSyncedUnit = unit;
            SnapshotFromUnitState(unit);
            _lastHp = -1; // Ép dựng lại overhead label lần đầu
        }

        public void SnapshotFromUnitState(UnitState unit)
        {
            if (unit == null) return;
            _lastSyncedUnit = unit;
            _displayHp = unit.CurrentHP;
            _displayMaxHp = Mathf.Max(1, unit.MaxHP);
            _displayShield = unit.Shield;
            _displayEnergy = unit.CurrentEnergy;
            _displayMaxEnergy = Mathf.Max(1, unit.MaxEnergy);
            _displayStun = unit.IsStunned;
            _displayMark = unit.IsMarked;
            _displayProt = !string.IsNullOrEmpty(unit.ProtectingAllyId);
            _displayBossPhase = unit.BossPhase;
            _isAlive = _displayHp > 0;
            _deathFadeTimer = 0f;
            if (_hasAnimatedSprite)
            {
                if (_isAlive && _currentAnimState == UnitAnimState.Death)
                {
                    SetAnimState(UnitAnimState.Idle, true);
                }
                else if (!_isAlive && _currentAnimState != UnitAnimState.Death)
                {
                    SetAnimState(UnitAnimState.Death, true);
                    _animFrameIndex = _animSet.DeathFrames.Length - 1;
                    ApplyCurrentAnimFrame();
                }
            }

            float ratio = Mathf.Clamp01((float)_displayHp / Mathf.Max(1, _displayMaxHp));
            _targetHpRatio = ratio;
            _trailHpRatio = ratio;
            _trailHoldTimer = 0f;
        }

        public void ApplyVisualSkillUsed(int energyCost, int energyGain = 15)
        {
            if (energyCost > 0)
            {
                _displayEnergy = Mathf.Max(0, _displayEnergy - energyCost);
            }
            else
            {
                _displayEnergy = Mathf.Min(_displayMaxEnergy, _displayEnergy + energyGain);
            }
            RefreshDisplayedBarsAndLabel();
        }

        public void ApplyVisualDamage(int damageAmount)
        {
            if (damageAmount <= 0) return;
            int rem = damageAmount;
            if (_displayShield > 0)
            {
                int absorbed = Mathf.Min(_displayShield, rem);
                _displayShield -= absorbed;
                rem -= absorbed;
            }
            if (rem > 0)
            {
                _displayHp = Mathf.Max(0, _displayHp - rem);
            }
            _displayEnergy = Mathf.Min(_displayMaxEnergy, _displayEnergy + 10);
            RefreshDisplayedBarsAndLabel();
        }

        public void ApplyVisualHeal(int healAmount)
        {
            if (healAmount <= 0 || !_isAlive) return;
            _displayHp = Mathf.Min(_displayMaxHp, _displayHp + healAmount);
            RefreshDisplayedBarsAndLabel();
        }

        public void ApplyVisualShield(int shieldAmount)
        {
            if (shieldAmount <= 0 || !_isAlive) return;
            _displayShield += shieldAmount;
            RefreshDisplayedBarsAndLabel();
        }

        public void ApplyVisualStatus(string statusDescription)
        {
            if (string.IsNullOrEmpty(statusDescription)) return;
            if (statusDescription.IndexOf("Stunned and skips", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _displayStun = false;
            }
            else if (statusDescription.IndexOf("stun", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _displayStun = true;
            }
            if (statusDescription.IndexOf("mark", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _displayMark = true;
            }
            if (statusDescription.IndexOf("protect", StringComparison.OrdinalIgnoreCase) >= 0 ||
                statusDescription.IndexOf("guard", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _displayProt = true;
            }
            if (statusDescription.IndexOf("PHASE 2", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _displayBossPhase = 2;
            }
            else if (statusDescription.IndexOf("PHASE 3", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _displayBossPhase = 3;
            }
            if (statusDescription.IndexOf("+15 Energy", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _displayEnergy = Mathf.Min(_displayMaxEnergy, _displayEnergy + 15);
            }
            RefreshDisplayedBarsAndLabel();
        }

        public void ApplyVisualDeath()
        {
            _displayHp = 0;
            _displayShield = 0;
            _displayEnergy = 0;
            _displayStun = false;
            _displayMark = false;
            _displayProt = false;
            _isAlive = false;
            _deathFadeTimer = _hasAnimatedSprite ? 0.85f : DeathFadeDuration;
            if (_hasAnimatedSprite)
            {
                SetAnimState(UnitAnimState.Death, true);
            }
            RefreshDisplayedBarsAndLabel();
        }

        public void SetDragVisualState(bool dragging, Vector3 dragWorldPos)
        {
            IsBeingDragged = dragging;
            if (dragging)
            {
                _dragWorldPos = dragWorldPos;
                _dragWorldPos.z = 0f;
            }
            if (_isInitialized)
            {
                ApplyProceduralVisuals();
            }
        }

        public void SyncFromState(UnitState unit, Vector3 targetWorldPos, bool isSelected, bool isPlaybackActive = false)
        {
            if (unit == null || !_isInitialized) return;

            UnitInstanceId = unit.InstanceId;
            _lastSyncedUnit = unit;
            _isSelected = isSelected;

            if (!isPlaybackActive)
            {
                SnapshotFromUnitState(unit);
            }

            bool nowBoss = _displayBossPhase > 0 || unit.BossPhase > 0 || unit.InstanceId == "e_boss_warden";
            if (nowBoss != _isBoss)
            {
                _isBoss = nowBoss;
                float bossMultiplier = _isBoss ? 1.35f : 1.0f;

                if (_shadowRenderer != null)
                {
                    _shadowRenderer.transform.localPosition = new Vector3(0f, -0.45f * bossMultiplier, 0f);
                    _shadowRenderer.transform.localScale = new Vector3(0.92f * bossMultiplier, 0.34f * bossMultiplier, 1f);
                }

                _selectionRingRenderer.transform.localPosition = new Vector3(0f, -0.43f * bossMultiplier, 0f);
                _baseRingScale = new Vector3(1.16f * bossMultiplier, 0.48f * bossMultiplier, 1f);

                if (!_usesCustomSprite && !_hasAnimatedSprite)
                {
                    Sprite bossSprite = ProceduralUnitArtFactory.GetUnitSprite(unit.Role, unit.Team, _isBoss);
                    _bodyRenderer.sprite = bossSprite;
                    float targetSize = 1.04f * bossMultiplier;
                    if (bossSprite != null && bossSprite.bounds.size.x > 0.001f && bossSprite.bounds.size.y > 0.001f)
                    {
                        float maxDim = Mathf.Max(bossSprite.bounds.size.x, bossSprite.bounds.size.y);
                        float uniformScale = targetSize / maxDim;
                        _baseBodyScale = new Vector3(uniformScale, uniformScale, 1f);
                    }
                    else
                    {
                        _baseBodyScale = new Vector3(targetSize, targetSize, 1f);
                    }
                }
                else if (_hasAnimatedSprite)
                {
                    UnitSpriteAnimationSet.TryGet(unit.Team, unit.Role, _isBoss, out _animSet);
                    _bodyRenderer.transform.localPosition = new Vector3(0f, -0.45f, 0f);
                    float uniformScale = UnitSpriteAnimationSet.UniformSpriteScale;
                    _baseBodyScale = new Vector3(uniformScale, uniformScale, 1f);
                }

                float topBodyEdge = _hasAnimatedSprite && _animSet != null ? _animSet.TopBarLocalY : (0.52f * bossMultiplier);
                _energyBarY = topBodyEdge + 0.020f;
                _hpBarY = _energyBarY + 0.068f;
                _shieldBarY = _hpBarY;
                _energyBgRenderer.transform.localPosition = new Vector3(0f, _energyBarY, 0f);
                _shieldBgRenderer.transform.localPosition = new Vector3(0f, _hpBarY, 0f);
                _hpBgRenderer.transform.localPosition = new Vector3(0f, _hpBarY, 0f);
                UpdateOverheadLabelTransform();
            }

            if (IsBeingDragged)
            {
                _baseWorldPos = _dragWorldPos;
            }
            else if (!_hasInitialPosition || Vector3.Distance(_baseWorldPos, targetWorldPos) > 4.0f)
            {
                _baseWorldPos = targetWorldPos;
                transform.position = targetWorldPos;
                _hasInitialPosition = true;
            }
            else
            {
                _baseWorldPos = Vector3.Lerp(_baseWorldPos, targetWorldPos, Time.deltaTime * 18f);
            }

            RefreshDisplayedBarsAndLabel();
            ApplyProceduralVisuals();
        }

        private void RefreshDisplayedBarsAndLabel()
        {
            if (!_isInitialized) return;

            float hpRatio = Mathf.Clamp01((float)_displayHp / Mathf.Max(1, _displayMaxHp));
            float shieldRatio = Mathf.Clamp01((float)_displayShield / Mathf.Max(1, _displayMaxHp));
            float energyRatio = Mathf.Clamp01((float)_displayEnergy / Mathf.Max(1, _displayMaxEnergy));

            if (hpRatio < _targetHpRatio)
            {
                _trailHpRatio = Mathf.Max(_trailHpRatio, _targetHpRatio);
                _trailHoldTimer = TrailHoldDuration;
            }
            else if (hpRatio > _trailHpRatio)
            {
                _trailHpRatio = hpRatio;
                _trailHoldTimer = 0f;
            }
            _targetHpRatio = hpRatio;

            if (_hpTrailRenderer != null)
            {
                UpdateBarFill(_hpTrailRenderer, _hpBarY, HpBarHeight, _trailHpRatio);
            }
            UpdateBarFill(_hpFillRenderer, _hpBarY, HpBarHeight, hpRatio);
            UpdateShieldOverlayBar(_shieldFillRenderer, _hpBarY, HpBarHeight, hpRatio, shieldRatio);
            UpdateBarFill(_energyFillRenderer, _energyBarY, EnergyBarHeight, energyRatio);

            if (_lastSyncedUnit != null)
            {
                UpdateCachedLabel(_lastSyncedUnit);
            }
        }

        public void SetActingTurnHighlight(bool isActing)
        {
            _isActingUnit = isActing;
            if (_isInitialized)
            {
                ApplyProceduralVisuals();
            }
        }

        public void PlayAttackLunge(Vector3 targetWorldPos, float duration = 0.36f)
        {
            Vector3 origin = _hasInitialPosition ? _baseWorldPos : transform.position;
            Vector3 delta = targetWorldPos - origin;
            delta.z = 0f;

            Vector3 lungeVec = delta * 0.42f;
            if (lungeVec.magnitude > 1.8f)
            {
                lungeVec = lungeVec.normalized * 1.8f;
            }

            _lungeOffsetTarget = lungeVec;
            _lungeDuration = Mathf.Max(0.05f, duration);
            _lungeTimer = _lungeDuration;
            if (_hasAnimatedSprite && _isAlive)
            {
                SetAnimState(UnitAnimState.Attack, true);
            }
        }

        public void PlayHitShake(float duration = 0.30f, float magnitude = 0.16f)
        {
            _shakeDuration = Mathf.Max(0.05f, duration);
            _shakeTimer = _shakeDuration;
            _shakeMagnitude = Mathf.Max(0f, magnitude);

            _flashColor = new Color(1.0f, 0.40f, 0.40f, 1.0f);
            _flashDuration = Mathf.Max(0.05f, duration * 0.85f);
            _flashTimer = _flashDuration;
            if (_hasAnimatedSprite && _isAlive)
            {
                SetAnimState(UnitAnimState.Hit, true);
            }
        }

        public void PlayInterceptSlide(Vector3 protectedAllyWorldPos, float duration = 0.48f)
        {
            float frontSign = protectedAllyWorldPos.x <= 0f ? 1f : -1f;
            Vector3 guardSpot = protectedAllyWorldPos + new Vector3(frontSign * 0.55f, 0f, 0f);
            guardSpot.z = _hasInitialPosition ? _baseWorldPos.z : transform.position.z;

            _interceptWorldPos = guardSpot;
            _interceptDuration = Mathf.Max(0.05f, duration);
            _interceptTimer = _interceptDuration;
        }

        public void PlayPulseEffect(Color flashColor, float duration = 0.35f, float peakScale = 1.22f)
        {
            _pulseDuration = Mathf.Max(0.05f, duration);
            _pulseTimer = _pulseDuration;
            _pulsePeakScale = Mathf.Max(1.0f, peakScale);

            _flashColor = flashColor;
            _flashDuration = _pulseDuration;
            _flashTimer = _flashDuration;
            if (_hasAnimatedSprite && _isAlive && _currentAnimState != UnitAnimState.Attack)
            {
                SetAnimState(UnitAnimState.Attack, false);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_lungeTimer > 0f) _lungeTimer = Mathf.Max(0f, _lungeTimer - dt);
            if (_interceptTimer > 0f) _interceptTimer = Mathf.Max(0f, _interceptTimer - dt);
            if (_shakeTimer > 0f) _shakeTimer = Mathf.Max(0f, _shakeTimer - dt);
            if (_pulseTimer > 0f) _pulseTimer = Mathf.Max(0f, _pulseTimer - dt);
            if (_flashTimer > 0f) _flashTimer = Mathf.Max(0f, _flashTimer - dt);
            if (_deathFadeTimer > 0f) _deathFadeTimer = Mathf.Max(0f, _deathFadeTimer - dt);

            UpdateSpriteAnimation(dt);

            if (_trailHpRatio > _targetHpRatio)
            {
                if (_trailHoldTimer > 0f)
                {
                    _trailHoldTimer -= dt;
                }
                else
                {
                    _trailHpRatio = Mathf.MoveTowards(_trailHpRatio, _targetHpRatio, dt * TrailShrinkSpeed);
                    if (_hpTrailRenderer != null)
                    {
                        UpdateBarFill(_hpTrailRenderer, _hpBarY, HpBarHeight, _trailHpRatio);
                    }
                }
            }
        }

        private void LateUpdate()
        {
            if (!_isInitialized) return;
            ApplyProceduralVisuals();
        }

        private void ApplyProceduralVisuals()
        {
            bool isDeadAndFadedOut = !_isAlive && _deathFadeTimer <= 0f;
            if (isDeadAndFadedOut)
            {
                if (_shadowRenderer != null) _shadowRenderer.enabled = false;
                _bodyRenderer.enabled = false;
                _selectionRingRenderer.enabled = false;
                _hpBgRenderer.enabled = false;
                if (_hpTrailRenderer != null) _hpTrailRenderer.enabled = false;
                _hpFillRenderer.enabled = false;
                _shieldBgRenderer.enabled = false;
                _shieldFillRenderer.enabled = false;
                _energyBgRenderer.enabled = false;
                _energyFillRenderer.enabled = false;
                if (_overheadTmp != null && _overheadTmp.gameObject.activeSelf)
                {
                    _overheadTmp.gameObject.SetActive(false);
                }
                if (_overheadBgRenderer != null)
                {
                    _overheadBgRenderer.enabled = false;
                }
                RefreshWorldStatusBadgesVisibility(false);
                if (_collider != null) _collider.enabled = false;
                return;
            }

            if (_shadowRenderer != null) _shadowRenderer.enabled = true;
            _bodyRenderer.enabled = true;
            _hpBgRenderer.enabled = true;
            _shieldBgRenderer.enabled = false; // Shield vẽ trắng trực tiếp đè lên thanh HP
            _energyBgRenderer.enabled = true;
            if (_collider != null) _collider.enabled = _isAlive;

            Vector3 offset = Vector3.zero;

            // 1. Attack Lunge
            if (_lungeTimer > 0f && _lungeDuration > 0f)
            {
                float t = 1f - (_lungeTimer / _lungeDuration);
                offset += _lungeOffsetTarget * Mathf.Sin(t * Mathf.PI);
            }

            // 2. Guardian Interception Slide
            if (_interceptTimer > 0f && _interceptDuration > 0f)
            {
                float t = 1f - (_interceptTimer / _interceptDuration);
                float slideFactor;
                if (t < 0.25f)
                {
                    slideFactor = Mathf.SmoothStep(0f, 1f, t / 0.25f);
                }
                else if (t <= 0.65f)
                {
                    slideFactor = 1f;
                }
                else
                {
                    slideFactor = Mathf.SmoothStep(1f, 0f, (t - 0.65f) / 0.35f);
                }

                Vector3 interceptDelta = _interceptWorldPos - _baseWorldPos;
                interceptDelta.z = 0f;
                offset += interceptDelta * slideFactor;
            }

            // 3. Hit Shake
            if (_shakeTimer > 0f && _shakeDuration > 0f)
            {
                float damping = _shakeTimer / _shakeDuration;
                float phase = Time.time * 58f;
                offset.x += Mathf.Sin(phase) * _shakeMagnitude * damping;
                offset.y += Mathf.Cos(phase * 0.85f) * (_shakeMagnitude * 0.65f) * damping;
            }

            if (IsBeingDragged)
            {
                transform.position = _dragWorldPos + new Vector3(0f, 0.24f, -0.05f);
                _bodyRenderer.transform.localScale = _baseBodyScale * 1.08f;
                _bodyRenderer.color = new Color(1f, 1f, 1f, 0.96f);
                if (_shadowRenderer != null) _shadowRenderer.color = new Color(0f, 0f, 0f, 0.35f);
                _selectionRingRenderer.enabled = true;
                _selectionRingRenderer.color = new Color(1.0f, 0.86f, 0.22f, 0.96f);
                _selectionRingRenderer.transform.localScale = _baseRingScale * 1.10f;
                bool showDraggedOverhead = IsVisibleOnBattlefield && !SuppressOverheadGui && !string.IsNullOrEmpty(_cachedLabelText);
                if (_overheadTmp != null && _overheadTmp.gameObject.activeSelf != showDraggedOverhead)
                {
                    _overheadTmp.gameObject.SetActive(showDraggedOverhead);
                }
                if (_overheadBgRenderer != null)
                {
                    _overheadBgRenderer.enabled = showDraggedOverhead;
                }
                RefreshWorldStatusBadgesVisibility(showDraggedOverhead);
                return;
            }

            if (_hasInitialPosition)
            {
                transform.position = _baseWorldPos + offset;
            }

            // 4. Scale Pulse
            float scaleFactor = 1.0f;
            if (_pulseTimer > 0f && _pulseDuration > 0f)
            {
                float t = 1f - (_pulseTimer / _pulseDuration);
                scaleFactor = Mathf.Lerp(1.0f, _pulsePeakScale, Mathf.Sin(t * Mathf.PI));
            }
            _bodyRenderer.transform.localScale = _baseBodyScale * scaleFactor;

            // 5. Color Flash & Death Fade Alpha
            Color baseColor = _isAlive ? _aliveBodyColor : new Color(0.25f, 0.25f, 0.25f, 0.85f);
            if (_flashTimer > 0f && _flashDuration > 0f)
            {
                float blend = _flashTimer / _flashDuration;
                baseColor = Color.Lerp(baseColor, _flashColor, blend * 0.85f);
            }

            float shadowAlpha = 0.58f;
            if (!_isAlive && _deathFadeTimer > 0f)
            {
                float fadeDenom = _hasAnimatedSprite ? 0.30f : DeathFadeDuration;
                float alpha = Mathf.Clamp01(_deathFadeTimer / fadeDenom);
                baseColor.a *= alpha;
                shadowAlpha *= alpha;
            }
            _bodyRenderer.color = baseColor;
            if (_shadowRenderer != null)
            {
                _shadowRenderer.color = new Color(0f, 0f, 0f, shadowAlpha);
            }

            // 6. Active Turn Ring (Vàng) vs Selection Ring (Cyan)
            if (_isActingUnit)
            {
                _selectionRingRenderer.enabled = true;
                _selectionRingRenderer.color = new Color(1.0f, 0.85f, 0.15f, 0.98f);
                float ringPulse = 1.0f + 0.07f * Mathf.Sin(Time.time * 8f);
                _selectionRingRenderer.transform.localScale = _baseRingScale * ringPulse;
            }
            else if (_isSelected)
            {
                _selectionRingRenderer.enabled = true;
                bool isEnemy = _lastSyncedUnit != null && _lastSyncedUnit.Team == TeamSide.Enemy;
                _selectionRingRenderer.color = isEnemy
                    ? new Color(1.0f, 0.36f, 0.28f, 0.92f)
                    : new Color(0.25f, 1.0f, 0.9f, 0.90f);
                _selectionRingRenderer.transform.localScale = _baseRingScale;
            }
            else
            {
                _selectionRingRenderer.enabled = false;
            }

            bool showOverhead = IsVisibleOnBattlefield && !SuppressOverheadGui && !string.IsNullOrEmpty(_cachedLabelText);
            if (_overheadTmp != null && _overheadTmp.gameObject.activeSelf != showOverhead)
            {
                _overheadTmp.gameObject.SetActive(showOverhead);
            }
            if (_overheadBgRenderer != null)
            {
                _overheadBgRenderer.enabled = showOverhead;
            }

            RefreshWorldStatusBadgesVisibility(showOverhead);
        }

        private void OnMouseDown()
        {
            if (!IsVisibleOnBattlefield || string.IsNullOrEmpty(UnitInstanceId)) return;
            OnUnitPointerDown?.Invoke(UnitInstanceId, Input.mousePosition);
        }

        private void OnMouseDrag()
        {
            if (!IsVisibleOnBattlefield || string.IsNullOrEmpty(UnitInstanceId)) return;
            OnUnitPointerDrag?.Invoke(UnitInstanceId, Input.mousePosition);
        }

        private void OnMouseUp()
        {
            if (!IsVisibleOnBattlefield || string.IsNullOrEmpty(UnitInstanceId)) return;
            OnUnitPointerUp?.Invoke(UnitInstanceId, Input.mousePosition);
        }

        private TextMeshPro CreateOverheadLabel()
        {
            GameObject child = new GameObject("OverheadNameLabel");
            child.transform.SetParent(transform, false);

            TextMeshPro tmp = child.AddComponent<TextMeshPro>();
            TMP_FontAsset fontAsset = UguiThemeFactory.GetTmpFontAsset();
            if (fontAsset != null)
            {
                tmp.font = fontAsset;
                if (fontAsset.material != null)
                {
                    tmp.fontSharedMaterial = fontAsset.material;
                }
            }

            tmp.alignment = TextAlignmentOptions.Bottom;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.richText = true;
            tmp.color = Color.white;
            tmp.sortingOrder = 20;

            RectTransform rt = tmp.rectTransform;
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(4.5f, 0.9f);
            return tmp;
        }

        private void UpdateOverheadLabelTransform()
        {
            if (_overheadTmp == null) return;
            _overheadTmp.fontSize = _isBoss ? 1.56f : 1.18f;
            float labelY = _hpBarY + HpBarHeight * 0.5f + 0.065f;
            _overheadTmp.transform.localPosition = new Vector3(0f, labelY, -0.02f);
            UpdateOverheadBackdropSize(labelY);
        }

        private void UpdateOverheadBackdropSize(float labelY)
        {
            if (_overheadBgRenderer == null || _overheadTmp == null) return;
            if (string.IsNullOrEmpty(_cachedLabelText))
            {
                _overheadBgRenderer.enabled = false;
                return;
            }
            Vector2 pref = _overheadTmp.GetPreferredValues(_cachedLabelText);
            float padX = _isBoss ? 0.24f : 0.18f;
            float padY = _isBoss ? 0.08f : 0.06f;
            float bgW = Mathf.Clamp(pref.x + padX, 0.55f, 3.20f);
            float bgH = Mathf.Clamp(pref.y + padY, 0.19f, 0.36f);
            _overheadBgRenderer.transform.localPosition = new Vector3(0f, labelY + pref.y * 0.5f, -0.015f);
            _overheadBgRenderer.transform.localScale = new Vector3(bgW, bgH, 1f);
        }

        private void UpdateSpriteAnimation(float dt)
        {
            if (!_hasAnimatedSprite || _animSet == null || _bodyRenderer == null) return;
            if (!_isAlive && _currentAnimState != UnitAnimState.Death) return;

            Sprite[] frames = _animSet.GetFrames(_currentAnimState);
            if (frames == null || frames.Length == 0) return;

            _animTimer += dt;
            if (_animTimer < _animFrameDuration) return;

            _animTimer -= _animFrameDuration;

            if (_currentAnimState == UnitAnimState.Idle)
            {
                _animFrameIndex = (_animFrameIndex + 1) % frames.Length;
                ApplyCurrentAnimFrame();
            }
            else if (_currentAnimState == UnitAnimState.Death)
            {
                if (_animFrameIndex + 1 < frames.Length)
                {
                    _animFrameIndex++;
                    ApplyCurrentAnimFrame();
                }
            }
            else
            {
                if (_animFrameIndex + 1 < frames.Length)
                {
                    _animFrameIndex++;
                    ApplyCurrentAnimFrame();
                }
                else
                {
                    SetAnimState(UnitAnimState.Idle, true);
                }
            }
        }

        private void SetAnimState(UnitAnimState newState, bool restart)
        {
            if (!_hasAnimatedSprite || _animSet == null) return;
            if (!restart && _currentAnimState == newState) return;

            _currentAnimState = newState;
            _animFrameIndex = 0;
            _animTimer = 0f;
            _animFrameDuration = Mathf.Max(0.04f, _animSet.GetFrameDuration(newState));
            ApplyCurrentAnimFrame();
        }

        private void ApplyCurrentAnimFrame()
        {
            if (!_hasAnimatedSprite || _animSet == null || _bodyRenderer == null) return;

            Sprite[] frames = _animSet.GetFrames(_currentAnimState);
            if (frames == null || frames.Length == 0) return;

            int idx = Mathf.Clamp(_animFrameIndex, 0, frames.Length - 1);
            _bodyRenderer.sprite = frames[idx];
        }

        private SpriteRenderer CreateChildRenderer(string childName, int sortingOrder)
        {
            GameObject child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            SpriteRenderer sr = child.AddComponent<SpriteRenderer>();
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        private void SetupBarSprites(Sprite squareSprite, TeamSide team)
        {
            // HP Bar
            _hpBgRenderer.sprite = squareSprite;
            _hpBgRenderer.color = new Color(0.08f, 0.08f, 0.10f, 0.90f);
            _hpBgRenderer.transform.localPosition = new Vector3(0f, _hpBarY, 0f);
            _hpBgRenderer.transform.localScale = new Vector3(BarWidth + 0.04f, HpBarHeight + 0.03f, 1f);

            if (_hpTrailRenderer != null)
            {
                _hpTrailRenderer.sprite = squareSprite;
                _hpTrailRenderer.color = new Color(1.0f, 0.82f, 0.38f, 0.92f);
            }

            _hpFillRenderer.sprite = squareSprite;
            _hpFillRenderer.color = team == TeamSide.Player
                ? new Color(0.22f, 0.88f, 0.38f, 1f)
                : new Color(0.92f, 0.25f, 0.25f, 1f);

            // Shield Overlay (màu trắng chèn trực tiếp lên thanh HP theo tỉ lệ Shield / MaxHP)
            _shieldBgRenderer.sprite = squareSprite;
            _shieldBgRenderer.enabled = false;

            _shieldFillRenderer.sprite = squareSprite;
            _shieldFillRenderer.color = new Color(0.97f, 0.99f, 1.00f, 0.96f);

            // Energy Bar
            _energyBgRenderer.sprite = squareSprite;
            _energyBgRenderer.color = new Color(0.10f, 0.09f, 0.05f, 0.85f);
            _energyBgRenderer.transform.localPosition = new Vector3(0f, _energyBarY, 0f);
            _energyBgRenderer.transform.localScale = new Vector3(BarWidth + 0.04f, EnergyBarHeight + 0.02f, 1f);

            _energyFillRenderer.sprite = squareSprite;
            _energyFillRenderer.color = new Color(1.00f, 0.82f, 0.15f, 1f);
        }

        private static void UpdateBarFill(SpriteRenderer fillRenderer, float yPos, float height, float ratio)
        {
            float clampedRatio = Mathf.Clamp01(ratio);
            float fillWidth = BarWidth * clampedRatio;
            float offsetX = -BarWidth * (1f - clampedRatio) * 0.5f;

            fillRenderer.transform.localScale = new Vector3(fillWidth, height, 1f);
            fillRenderer.transform.localPosition = new Vector3(offsetX, yPos, 0f);
            fillRenderer.enabled = clampedRatio > 0.001f;
        }

        /// <summary>
        /// Vẽ lớp Shield màu trắng chèn trực tiếp lên thanh HP theo đúng tỉ lệ Shield / MaxHP.
        /// Nếu (HP + Shield <= MaxHP) thì nối tiếp ngay sau phần máu; nếu vượt MaxHP thì ghim về mép phải thanh máu để luôn thấy rõ.
        /// </summary>
        private static void UpdateShieldOverlayBar(SpriteRenderer shieldRenderer, float yPos, float height, float hpRatio, float shieldRatio)
        {
            if (shieldRenderer == null) return;
            float clampedShield = Mathf.Clamp01(shieldRatio);
            if (clampedShield <= 0.001f)
            {
                shieldRenderer.enabled = false;
                return;
            }

            float clampedHp = Mathf.Clamp01(hpRatio);
            float startRatio = (clampedHp + clampedShield <= 1f)
                ? clampedHp
                : Mathf.Max(0f, 1f - clampedShield);
            float shieldWidth = BarWidth * clampedShield;
            float leftEdgeX = -BarWidth * 0.5f + (BarWidth * startRatio);

            shieldRenderer.transform.localScale = new Vector3(shieldWidth, height, 1f);
            shieldRenderer.transform.localPosition = new Vector3(leftEdgeX + shieldWidth * 0.5f, yPos, 0f);
            shieldRenderer.enabled = true;
        }

        private void UpdateCachedLabel(UnitState unit)
        {
            bool effectiveSelected = _isSelected || IsBeingDragged;
            if (_lastHp == _displayHp &&
                _lastMaxHp == _displayMaxHp &&
                _lastShield == _displayShield &&
                _lastStun == _displayStun &&
                _lastMark == _displayMark &&
                _lastProt == _displayProt &&
                _lastBossPhase == _displayBossPhase &&
                _lastAffix == unit.Affix &&
                _lastName == unit.Name &&
                _lastIsBoss == _isBoss &&
                _lastSelectedLabelState == effectiveSelected &&
                _lastCompactNameOnlyState == ShowCompactNameOnly)
            {
                return;
            }

            _lastHp = _displayHp;
            _lastMaxHp = _displayMaxHp;
            _lastShield = _displayShield;
            _lastStun = _displayStun;
            _lastMark = _displayMark;
            _lastProt = _displayProt;
            _lastBossPhase = _displayBossPhase;
            _lastAffix = unit.Affix;
            _lastName = unit.Name;
            _lastIsBoss = _isBoss;
            _lastSelectedLabelState = effectiveSelected;
            _lastCompactNameOnlyState = ShowCompactNameOnly;

            UpdateOverheadLabelTransform();
            _labelSb.Length = 0;

            if (_isBoss)
            {
                if (!_isAlive)
                {
                    _labelSb.Append("<color=#9AA4B2>[BOSS] ").Append(unit.Name).Append(" (KO)</color>");
                }
                else
                {
                    _labelSb.Append("<color=#FFD27A><b>[BOSS] ").Append(unit.Name)
                            .Append(" (").Append(_displayHp).Append('/').Append(_displayMaxHp).Append(")</b></color>");
                }
            }
            else if (unit.Team == TeamSide.Player)
            {
                if (!_isAlive)
                {
                    _labelSb.Append("<color=#9AA4B2>").Append(unit.Name).Append(" (KO)</color>");
                }
                else if (ShowCompactNameOnly)
                {
                    // Trong màn FormationPrep chỉ hiện tên gọn (không lặp HP)
                    _labelSb.Append("<color=#E6FCFF><b>").Append(unit.Name).Append("</b></color>");
                }
                else
                {
                    // Trong trận chiến: hiển thị bảng Tên + Máu hiện tại và badge hiệu ứng đồng bộ với Enemy
                    _labelSb.Append("<color=#E6FCFF><b>").Append(unit.Name)
                            .Append(" <color=#7BFF9B>").Append(_displayHp).Append('/').Append(_displayMaxHp).Append("</color></b></color>");
                }
            }
            else
            {
                // Rút gọn prefix [Armored]/[Berserker]/[Regenerator] trên sân (đã có icon Affix phía trên) để tránh đè chữ
                string compactEnemyName = StripAffixPrefix(unit.Name);
                string colorHex = !_isAlive ? "#9AA4B2" : "#FFE4BF";
                _labelSb.Append("<color=").Append(colorHex).Append(">");
                if (_isAlive) _labelSb.Append("<b>");
                _labelSb.Append(compactEnemyName);
                if (!_isAlive)
                {
                    _labelSb.Append(" (KO)");
                }
                else
                {
                    _labelSb.Append(" <color=#FFD144>").Append(_displayHp).Append('/').Append(_displayMaxHp).Append("</color>");
                }
                if (_isAlive) _labelSb.Append("</b>");
                _labelSb.Append("</color>");
            }

            _cachedLabelText = _labelSb.ToString().TrimEnd();
            if (_overheadTmp != null)
            {
                _overheadTmp.text = _cachedLabelText;
                UpdateOverheadBackdropSize(_hpBarY + HpBarHeight * 0.5f + 0.065f);
            }
        }

        private void RefreshWorldStatusBadgesVisibility(bool showOverheadText)
        {
            if (!_isInitialized) return;

            bool canShow = IsVisibleOnBattlefield && !SuppressOverheadGui && _isAlive && _lastSyncedUnit != null;
            int badgeCount = 0;

            if (canShow)
            {
                if (_displayStun && badgeCount < MaxWorldStatusBadges) _badgeKeysBuffer[badgeCount++] = "Stun";
                if (_displayMark && badgeCount < MaxWorldStatusBadges) _badgeKeysBuffer[badgeCount++] = "Mark";
                if (_displayProt && badgeCount < MaxWorldStatusBadges) _badgeKeysBuffer[badgeCount++] = "Protect";
                if (_displayShield > 0 && badgeCount < MaxWorldStatusBadges) _badgeKeysBuffer[badgeCount++] = "Shield";
                if (_lastSyncedUnit.Affix != EnemyAffixType.None && badgeCount < MaxWorldStatusBadges) _badgeKeysBuffer[badgeCount++] = "Affix";
            }

            float badgeY = showOverheadText
                ? (_hpBarY + HpBarHeight * 0.5f + 0.30f)
                : (_hpBarY + HpBarHeight * 0.5f + 0.14f);
            const float spacing = 0.25f;
            float startX = -0.5f * (badgeCount - 1) * spacing;

            for (int i = 0; i < MaxWorldStatusBadges; i++)
            {
                SpriteRenderer bg = _badgeBgRenderers[i];
                SpriteRenderer ic = _badgeIconRenderers[i];
                if (bg == null || ic == null) continue;

                if (i >= badgeCount)
                {
                    bg.enabled = false;
                    ic.enabled = false;
                    continue;
                }

                Sprite sp = UiIconCatalog.GetStatusIcon(_badgeKeysBuffer[i]);
                if (sp == null)
                {
                    bg.enabled = false;
                    ic.enabled = false;
                    continue;
                }

                float bx = startX + i * spacing;
                bg.enabled = true;
                bg.transform.localPosition = new Vector3(bx, badgeY, -0.02f);

                ic.enabled = true;
                ic.sprite = sp;
                ic.transform.localPosition = new Vector3(bx, badgeY, -0.03f);
                float maxDim = Mathf.Max(sp.bounds.size.x, sp.bounds.size.y);
                float s = maxDim > 0.001f ? (0.17f / maxDim) : 1f;
                ic.transform.localScale = new Vector3(s, s, 1f);
            }
        }

        private static string StripAffixPrefix(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return string.Empty;
            string trimmed = rawName.Trim();
            if (trimmed.StartsWith("[", StringComparison.Ordinal))
            {
                int closeIdx = trimmed.IndexOf(']');
                if (closeIdx > 0 && closeIdx + 1 < trimmed.Length)
                {
                    return trimmed.Substring(closeIdx + 1).Trim();
                }
            }
            return trimmed;
        }

        private static string GetRoleShortTag(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Guardian: return "[G]";
                case UnitRole.Vanguard: return "[V]";
                case UnitRole.Ranger: return "[R]";
                case UnitRole.Mage: return "[M]";
                case UnitRole.Medic: return "[Md]";
                default: return "[?]";
            }
        }
    }
}

