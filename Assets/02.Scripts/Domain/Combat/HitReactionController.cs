using System;
using System.Collections;
using UnityEngine;

namespace Domain.Combat
{
    /// <summary>
    /// Shared hit-reaction component for both the player and enemies.
    /// Handles damage flash, knockback, invincibility frames, hit stop, and death fade.
    /// Attach alongside PlayerController or EnemyBase on the root GameObject.
    /// </summary>
    public class HitReactionController : MonoBehaviour
    {
        [Header("Flash")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private float flashDuration = 0.15f;
        [SerializeField] private Color flashColor = Color.red;

        [Header("Invincibility Frames")]
        [Tooltip("Duration of post-hit invincibility. Set to 0 to disable.")]
        [SerializeField, Min(0f)] private float iFrameDuration = 0f;

        [Header("Death")]
        [SerializeField, Min(0f)] private float fadeDuration = 0.5f;

        private Color _originalColor;
        private float _flashUntil;
        private bool _isFlashing;
        private Coroutine _knockbackCoroutine;
        private Coroutine _iFrameCoroutine;
        private Animator _animator;
        private bool dying;
        private bool fading;
        private float deathAlpha;
        private Coroutine hitStop;
        private float previousSpeed;

        /// <summary>True while post-hit invincibility frames are active.</summary>
        public bool IsInvincible { get; private set; }

        /// <summary>True while a knockback impulse is being applied.</summary>
        public bool IsKnockedBack => _knockbackCoroutine != null;

        /// <summary>Fired after the death fade finishes.</summary>
        public event Action OnDied;

        private void Awake()
        {
            _animator = GetComponentInParent<Animator>();
            if (spriteRenderer == null)
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null)
                _originalColor = spriteRenderer.color;
        }

        // ──────────────────────────────────────────────────────────────────────
        // Public API
        // ──────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Trigger flash, knockback, invincibility frames, and hit stop.
        /// Call from TakeDamage on both player and enemies.
        /// </summary>
        public void OnHit(DamageInfo info)
        {
            if (dying) return;
            // Flash — repeated hits extend the timer without snapping to the restored colour.
            _flashUntil = Time.unscaledTime + flashDuration;
            _isFlashing = true;

            // Knockback
            if (info.knockbackForce > 0f)
            {
                if (_knockbackCoroutine != null) StopCoroutine(_knockbackCoroutine);
                _knockbackCoroutine = StartCoroutine(KnockbackRoutine(
                    info.knockbackDirection, info.knockbackForce));
            }

            // Invincibility frames
            if (iFrameDuration > 0f)
            {
                if (_iFrameCoroutine != null) StopCoroutine(_iFrameCoroutine);
                _iFrameCoroutine = StartCoroutine(IFrameRoutine());
            }

            // Hit stop (freezes the Animator briefly)
            if (info.hitStopDuration > 0f && _animator != null)
            {
                if (hitStop != null) StopCoroutine(hitStop);
                else previousSpeed = _animator.speed;
                hitStop = StartCoroutine(HitStopRoutine(info.hitStopDuration));
            }
        }

        /// <summary>
        /// Immediately cancel any active knockback impulse.
        /// Call when the entity starts an attack or an action that should not be displaced.
        /// </summary>
        public void CancelKnockback()
        {
            if (_knockbackCoroutine == null) return;
            StopCoroutine(_knockbackCoroutine);
            _knockbackCoroutine = null;
        }

        /// <summary>
        /// Play the death fade and fire OnDied when it finishes.
        /// Call when health reaches zero, before the object is deactivated or pooled.
        /// </summary>
        public void OnDie() => StartCoroutine(PlayDeath());

        public IEnumerator PlayDeath(string stateName = null)
        {
            if (dying) yield break;
            dying = true;
            StopReactions();
            if (stateName != null && _animator != null && _animator.isActiveAndEnabled)
            {
                int hash = Animator.StringToHash(stateName);
                if (_animator.HasState(0, hash))
                    yield return PlayDeathAnimation(hash);
                else
                    Debug.LogWarning($"Missing death state: {stateName}. Fading without animation.", this);
            }
            yield return DeathRoutine();
        }

        private IEnumerator PlayDeathAnimation(int hash)
        {
            _animator.Play(hash, 0, 0f);
            float entryWait = 0f;
            bool retried = false;
            // Damage can arrive before the Animator has evaluated this frame.
            // Only the death state's own playback progress can complete this wait.
            yield return null;
            while (_animator != null && _animator.isActiveAndEnabled)
            {
                var state = _animator.GetCurrentAnimatorStateInfo(0);
                if (state.fullPathHash != hash)
                {
                    // Recover from an interrupted Play request without timing out a paused clip.
                    if (_animator.speed > 0f) entryWait += Time.deltaTime;
                    if (entryWait >= 1f)
                    {
                        if (retried)
                        {
                            Debug.LogWarning("Could not enter the death state. Falling back to fade.", this);
                            yield break;
                        }
                        retried = true;
                        entryWait = 0f;
                        _animator.Play(hash, 0, 0f);
                    }
                }
                else if (state.normalizedTime >= 1f)
                {
                    // Render the final pose at full opacity before starting the fade.
                    yield return null;
                    yield break;
                }
                yield return null;
            }
        }

        // ──────────────────────────────────────────────────────────────────────
        // Unity messages
        // ──────────────────────────────────────────────────────────────────────

        // Apply flash after the Animator has written its default colours.
        private void LateUpdate()
        {
            if (fading && spriteRenderer != null)
            {
                var color = spriteRenderer.color;
                color.a = deathAlpha;
                spriteRenderer.color = color;
                return;
            }
            if (!_isFlashing) return;
            if (Time.unscaledTime >= _flashUntil) { RestoreColor(); return; }
            if (spriteRenderer != null) spriteRenderer.color = flashColor;
        }

        private void OnDisable()
        {
            StopReactions();
            if (dying && spriteRenderer != null) spriteRenderer.color = _originalColor;
            fading = dying = false;
        }

        private void StopReactions()
        {
            if (hitStop != null)
            {
                StopCoroutine(hitStop);
                if (_animator != null) _animator.speed = previousSpeed;
                hitStop = null;
            }
            CancelKnockback();
            if (_iFrameCoroutine != null) { StopCoroutine(_iFrameCoroutine); _iFrameCoroutine = null; }
            IsInvincible = false;
            RestoreColor();
        }

        // ──────────────────────────────────────────────────────────────────────
        // Private routines
        // ──────────────────────────────────────────────────────────────────────

        private void RestoreColor()
        {
            if (!_isFlashing) return;
            if (spriteRenderer != null) spriteRenderer.color = _originalColor;
            _isFlashing = false;
        }

        private IEnumerator KnockbackRoutine(Vector2 direction, float force)
        {
            const float duration = 0.2f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                float speed = force * (1f - elapsed / duration);
                transform.Translate(direction * speed * Time.unscaledDeltaTime);
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            _knockbackCoroutine = null;
        }

        private IEnumerator IFrameRoutine()
        {
            IsInvincible = true;
            yield return new WaitForSecondsRealtime(iFrameDuration);
            IsInvincible = false;
            _iFrameCoroutine = null;
        }

        private IEnumerator HitStopRoutine(float duration)
        {
            if (_animator != null) _animator.speed = 0f;
            yield return new WaitForSecondsRealtime(duration);
            if (_animator != null) _animator.speed = previousSpeed;
            hitStop = null;
        }

        private IEnumerator DeathRoutine()
        {
            if (spriteRenderer == null) { OnDied?.Invoke(); yield break; }
            // The DIE animation also keys alpha. Apply the fade after Animator evaluation.
            fading = true;
            float startAlpha = spriteRenderer.color.a;
            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                deathAlpha = Mathf.Lerp(startAlpha, 0f, elapsed / fadeDuration);
                yield return null;
            }
            deathAlpha = 0f;
            var finalColor = spriteRenderer.color;
            finalColor.a = 0f;
            spriteRenderer.color = finalColor;
            OnDied?.Invoke();
        }
    }
}
