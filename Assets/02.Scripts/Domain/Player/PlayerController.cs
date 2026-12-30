using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using Interfaces;
using Domain.Combat;
using GameData;
using Newtonsoft.Json.Linq;
using Systems;

namespace Domain.Player
{
    public class PlayerController : MonoBehaviour, ICombatant
    {
        [SerializeField] private PlayerData playerData;  // 플레이어 데이터 참조
        [SerializeField] private Vector2 moveDirection;
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float currentHealth = 100f;
        [SerializeField] private float maxStamina = 100f;
        [SerializeField] private float currentStamina = 100f;

        private const float interactRadius = 3f;      // 상호작용 감지 범위
        private const float lootRadius = 1.5f;        // 루팅 감지 범위
        private const float MoveAccelerationDuration = 0.08f;

        [SerializeField] private LayerMask npcLayer;  // inspector에서 NPC로 지정
        [SerializeField] private LayerMask itemLayer; // inspector에서 item으로 지정
        [SerializeField] private Animator animator;   // 애니메이터 참조
        [SerializeField] private HitReactionController hitReaction;

        private DashController _dashController;
        private PlayerAttackController _attackController;
        private Coroutine _hitRoutine;
        private bool _hasPendingHitReaction;
        private static readonly int HitState = Animator.StringToHash("Base Layer.Player_HIT");
        public bool IsHitReacting { get; private set; }
        private Rigidbody2D _rb;
        private Tween _moveAccelerationTween;
        private float _moveSpeedMultiplier;
        private IInteractable _currentInteractableTarget;

        #region Events
        /// <summary>
        /// Fired when an interactable object enters or exits the player's interaction range.
        /// Passes the current closest IInteractable target, or null if none in range.
        /// UI systems can subscribe to display/hide interact prompts (e.g. "Press [E] to Talk").
        /// </summary>
        public static event Action<IInteractable> OnInteractableDetected;

        /// <summary>
        /// Fired when the player's health changes. Passes (currentHealth, maxHealth).
        /// </summary>
        public event Action<float, float> OnHealthChanged;

        /// <summary>
        /// Fired when the player's stamina changes. Passes (currentStamina, maxStamina).
        /// </summary>
        public event Action<float, float> OnStaminaChanged;
        public event Action<float, float> OnExpChanged;

        /// <summary>
        /// Fired when the player's health reaches 0.
        /// </summary>
        public event Action OnPlayerDied;
        #endregion

        public float CurrentHealth => currentHealth;
        public bool IsDead => currentHealth <= 0f;
        public float MaxHealth => maxHealth;
        public float CurrentStamina => currentStamina;
        public float MaxStamina => maxStamina;
        private int[] requiredExp;
        public int CurrentLevel { get; private set; }
        public float CurrentExp { get; private set; }
        public float RequiredExp => requiredExp == null ? -1 :
            CurrentLevel + 1 < requiredExp.Length ? requiredExp[CurrentLevel + 1] : 0;

        private void InitExperience()
        {
            CurrentLevel = playerData != null ? Mathf.Max(1, playerData.Level) : 1;
            var source = Resources.Load<TextAsset>("Data/PlayerExpJson");
            if (source == null)
            {
                Debug.LogError("PlayerExpJson 파일을 찾을 수 없습니다.", this);
                return;
            }

            try
            {
                var rows = JObject.Parse(source.text)["PlayerEXP"] as JArray;
                if (rows == null || rows.Count <= CurrentLevel)
                    throw new FormatException("현재 레벨의 데이터가 없습니다.");

                var table = new int[rows.Count];
                int total = 0;
                for (int i = 0; i < rows.Count; i++)
                {
                    var row = rows[i];
                    int cost = (int?)row["required:int"] ?? -1;
                    total += cost;
                    if ((int?)row["level:int"] != i || (i < 2 ? cost != 0 : cost <= 0)
                        || (int?)row["accumulated:int"] != total)
                        throw new FormatException($"PlayerEXP {i}레벨 데이터를 확인하세요.");
                    table[i] = cost;
                }
                requiredExp = table;
            }
            catch (Exception error)
            {
                Debug.LogError($"PlayerEXP 로드 실패: {error.Message}", this);
                return;
            }

            if (playerData != null) AddExp(playerData.PlayerStat.exp);
        }

        public void AddExp(float amount)
        {
            if (amount <= 0 || RequiredExp <= 0) return;
            CurrentExp += amount;
            // required는 해당 레벨에 도달하는 데 필요한 경험치다.
            while (RequiredExp > 0 && CurrentExp >= RequiredExp)
            {
                CurrentExp -= RequiredExp;
                CurrentLevel++;
            }
            if (RequiredExp == 0) CurrentExp = 0;
            OnExpChanged?.Invoke(CurrentExp, RequiredExp);
        }
        // Hook this up to your damage system later —
        // when true, incoming attacks should be ignored
        public bool IsInvincible => (_dashController != null && _dashController.IsDashing)
                                  || (hitReaction != null && hitReaction.IsInvincible);

        void Awake()
        {
            _dashController = GetComponent<DashController>();
            _attackController = GetComponent<PlayerAttackController>();
            if (animator == null) animator = GetComponent<Animator>();
            _rb = GetComponent<Rigidbody2D>();
            if (hitReaction == null) hitReaction = GetComponent<HitReactionController>();

            if (playerData != null)
            {
                maxHealth = playerData.MaxHP > 0 ? playerData.MaxHP : maxHealth;
                maxStamina = playerData.MaxStamina > 0 ? playerData.MaxStamina : maxStamina;
            }
            currentHealth = maxHealth;
            currentStamina = maxStamina;
            InitExperience();
        }

        private void OnEnable()
        {
            if (!IsDead) Managers.ActivePlayer = this;
        }

        void Start()
        {
            if (Managers.Input != null)
            {
                Managers.Input.OnInteractPerformed -= OnInteract; // 상호작용 이벤트
                Managers.Input.OnInteractPerformed += OnInteract;
            }

            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        }

        private void OnDestroy()
        {
            if (Managers.Input != null)
            {
                Managers.Input.OnInteractPerformed -= OnInteract; // 상호작용 이벤트 해제
            }
        }

        // Update is called once per frame
        void Update()
        {
            if (IsDead || IsHitReacting) return;
            // Block movement input while dashing (DashController handles position during dash)
            if (_dashController != null && _dashController.IsDashing) return;

            moveDirection = Managers.Input.MoveDirection;
            if (moveDirection == Vector2.zero) StopMoveAcceleration();
            animator.SetBool("isMove", moveDirection != Vector2.zero); // 이동 여부에 따라 애니메이션 전환
            flip();

            if (playerData != null)
            {
                playerData.CurrPosition = transform.position; // 현재 위치 업데이트 (맵 상의 좌표)
            }

            TryLootNearbyItems();
            CheckNearbyInteractable();
        }

        void FixedUpdate()
        {
            if (IsDead || IsHitReacting || (_dashController != null && _dashController.IsDashing) ||
                (hitReaction != null && hitReaction.IsKnockedBack))
            {
                StopMoveAcceleration();
                return;
            }

            if (moveDirection != Vector2.zero && _moveAccelerationTween == null && _moveSpeedMultiplier < 1f)
            {
                _moveAccelerationTween = DOTween.To(() => _moveSpeedMultiplier, value => _moveSpeedMultiplier = value,
                        1f, MoveAccelerationDuration)
                    .SetEase(Ease.OutQuad)
                    .SetUpdate(UpdateType.Fixed)
                    .OnComplete(() => _moveAccelerationTween = null);
            }

            float speed = playerData != null ? playerData.Spd : 5f;
            _rb.MovePosition(_rb.position + moveDirection * (speed * _moveSpeedMultiplier * Time.fixedDeltaTime));
        }

        private void StopMoveAcceleration()
        {
            _moveAccelerationTween?.Kill();
            _moveAccelerationTween = null;
            _moveSpeedMultiplier = 0f;
        }

        void flip()
        {
            if (moveDirection.x > 0)
            {
                transform.localScale = new Vector3(1, 1, 1);
            }
            else if (moveDirection.x < 0)
            {
                transform.localScale = new Vector3(-1, 1, 1);
            }
        }

        public void Heal(float amount)
        {
            if (currentHealth <= 0) return;

            currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            Debug.Log($"[PlayerController] Healed {amount} HP. Current HP: {currentHealth}/{maxHealth}");
        }

        public bool TryUseStamina(float amount)
        {
            if (currentHealth <= 0) return false;

            if (currentStamina < amount)
            {
                Debug.Log($"[PlayerController] Not enough stamina! Needed {amount}, current: {currentStamina}/{maxStamina}");
                return false;
            }

            currentStamina -= amount;
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
            Debug.Log($"[PlayerController] Consumed {amount} Stamina. Current Stamina: {currentStamina}/{maxStamina}");
            return true;
        }

        public void RestoreStamina(float amount)
        {
            if (currentHealth <= 0) return;

            currentStamina = Mathf.Min(currentStamina + amount, maxStamina);
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
            Debug.Log($"[PlayerController] Restored {amount} Stamina. Current Stamina: {currentStamina}/{maxStamina}");
        }

        public void TakeDamage(DamageInfo damageInfo)
        {
            if (IsInvincible || currentHealth <= 0) return;

            currentHealth = Mathf.Max(currentHealth - damageInfo.damage, 0f);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            Debug.Log($"[PlayerController] Took {damageInfo.damage} damage from {damageInfo.attacker?.name}. HP: {currentHealth}/{maxHealth}");

            if (IsDead)
            {
                Die();
                return;
            }

            bool isAttacking = _attackController != null && _attackController.IsAttacking;
            if (isAttacking)
            {
                damageInfo.knockbackForce = 0f;
                damageInfo.hitStopDuration = 0f;
            }

            hitReaction?.OnHit(damageInfo);

            if (isAttacking)
                _hasPendingHitReaction = true;
            else
                PlayHitReaction();
        }

        internal void PlayPendingHitReaction()
        {
            if (!_hasPendingHitReaction) return;
            ClearPendingHitReaction();
            if (isActiveAndEnabled && currentHealth > 0f &&
                (_dashController == null || !_dashController.IsDashing))
                PlayHitReaction();
        }

        internal void ClearPendingHitReaction() => _hasPendingHitReaction = false;

        private void PlayHitReaction()
        {
            if (animator == null || !animator.isActiveAndEnabled || !animator.HasState(0, HitState)) return;
            if (_hitRoutine != null) StopCoroutine(_hitRoutine);
            IsHitReacting = true;
            moveDirection = Vector2.zero;
            StopMoveAcceleration();
            _attackController?.CancelAttack();
            animator.SetInteger("AnimState", 0);
            animator.SetBool("isMove", false);
            animator.Play(HitState, 0, 0f);
            _hitRoutine = StartCoroutine(WaitForHitReaction());
        }

        private IEnumerator WaitForHitReaction()
        {
            // Allow the Animator to evaluate the requested state before checking it.
            yield return null;
            while (animator != null && animator.isActiveAndEnabled)
            {
                var state = animator.GetCurrentAnimatorStateInfo(0);
                if (state.fullPathHash != HitState || state.normalizedTime >= 1f) break;
                yield return null;
            }
            if (animator != null && animator.isActiveAndEnabled)
            {
                moveDirection = Managers.Input != null ? Managers.Input.MoveDirection : Vector2.zero;
                animator.SetBool("isMove", moveDirection != Vector2.zero);
                animator.Play(moveDirection != Vector2.zero ? "Base Layer.Player_MOVE" : "Base Layer.Player_IDLE", 0, 0f);
            }
            IsHitReacting = false;
            _hitRoutine = null;
        }

        private void OnDisable()
        {
            StopMoveAcceleration();
            if (Managers.ActivePlayer == this) Managers.ActivePlayer = null;
            ClearPendingHitReaction();
            if (_hitRoutine != null) StopCoroutine(_hitRoutine);
            _hitRoutine = null;
            IsHitReacting = false;
            moveDirection = Vector2.zero;
        }

        private void Die()
        {
            _attackController?.CancelAttack();
            if (_hitRoutine != null) StopCoroutine(_hitRoutine);
            _hitRoutine = null;
            IsHitReacting = false;
            moveDirection = Vector2.zero;
            StopMoveAcceleration();
            if (_rb != null) _rb.simulated = false;
            if (animator != null) animator.SetBool("isMove", false);
            if (Managers.ActivePlayer == this) Managers.ActivePlayer = null;
            if (_currentInteractableTarget != null)
            {
                _currentInteractableTarget = null;
                OnInteractableDetected?.Invoke(null);
            }
            if (hitReaction != null)
                StartCoroutine(hitReaction.PlayDeath("Base Layer.Player_DIE"));
            OnPlayerDied?.Invoke();
        }

        void TryLootNearbyItems()
        {
            // Fallback to all layers if itemLayer is unassigned in Inspector (itemLayer == 0)
            LayerMask mask = itemLayer.value != 0 ? itemLayer : (LayerMask)~0;
            Collider2D[] itemColliders = Physics2D.OverlapCircleAll(transform.position, lootRadius, mask);
            var collected = new HashSet<ICollectible>();

            foreach (Collider2D col in itemColliders)
            {
                ICollectible collectible = col.GetComponent<ICollectible>();
                if (collectible != null && collected.Add(collectible))
                {
                    collectible.Collect(gameObject);
                }
            }
        }

        void CheckNearbyInteractable()
        {
            Collider2D[] nearbyColliders = Physics2D.OverlapCircleAll(transform.position, interactRadius);
            IInteractable closestInteractable = null;
            float minDistance = float.MaxValue;

            foreach (Collider2D col in nearbyColliders)
            {
                IInteractable interactable = col.GetComponentInParent<IInteractable>();
                if (interactable != null)
                {
                    float dist = Vector2.Distance(transform.position, col.transform.position);
                    if (dist < minDistance)
                    {
                        minDistance = dist;
                        closestInteractable = interactable;
                    }
                }
            }

            if (closestInteractable != _currentInteractableTarget)
            {
                _currentInteractableTarget = closestInteractable;
                OnInteractableDetected?.Invoke(_currentInteractableTarget);
            }
        }

        void OnInteract()
        {
            if (IsDead) return;
            Debug.Log("Interact key pressed.");

            if (_currentInteractableTarget != null)
            {
                _currentInteractableTarget.Interact(gameObject);
            }
            else
            {
                Debug.Log("No interactable object found nearby.");
            }
        }

    }
}
