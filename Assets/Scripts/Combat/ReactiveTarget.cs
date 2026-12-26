using System.Collections;
using UnityEngine;
using VRFps.Core;
using VRFps.Weapons;

namespace VRFps.Combat
{
    /// <summary>
    /// Reactive shooting range target with hit flash, tilt/knockdown animation,
    /// optional moving patrol rail, bullseye bonus detection, and automatic reset.
    /// Implements IDamageable so weapons interact with targets and future networked players identically.
    /// </summary>
    public class ReactiveTarget : MonoBehaviour, IDamageable
    {
        [Header("Stats")]
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float resetDelay = 2.6f;
        [SerializeField] private int hitPoints = 10;
        [SerializeField] private int bullseyeBonusPoints = 15;
        [SerializeField] private int knockdownBonusPoints = 25;

        [Header("Visuals & Motion")]
        [SerializeField] private Transform pivotTransform;
        [SerializeField] private Renderer bodyRenderer;
        [SerializeField] private Color hitFlashColor = new Color(1f, 0.92f, 0.25f, 1f);
        [SerializeField] private float knockedDownAngle = 82f;
        [SerializeField] private float tiltSpeed = 12f;

        [Header("Optional Patrol Motion")]
        [SerializeField] private bool enablePatrol = false;
        [SerializeField] private Vector3 patrolAxis = Vector3.right;
        [SerializeField] private float patrolDistance = 2.5f;
        [SerializeField] private float patrolSpeed = 1.6f;

        [Header("Scoreboard")]
        [SerializeField] private ShootingRangeScoreboard scoreboard;

        private float _currentHealth;
        private bool _isDown;
        private Vector3 _startPosition;
        private float _targetTiltAngle;
        private float _currentTiltAngle;
        private float _flashTimer;
        private Color _originalColor = Color.white;
        private MaterialPropertyBlock _propBlock;
        private AudioSource _audioSource;
        private Coroutine _resetCoroutine;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public void Configure(
            Transform pivot,
            Renderer body,
            ShootingRangeScoreboard board,
            bool patrol,
            float distance,
            float speed)
        {
            pivotTransform = pivot;
            bodyRenderer = body;
            scoreboard = board;
            enablePatrol = patrol;
            patrolDistance = distance;
            patrolSpeed = speed;
        }

        private void Awake()
        {
            _currentHealth = maxHealth;
            _startPosition = transform.position;
            if (pivotTransform == null) pivotTransform = transform;

            _propBlock = new MaterialPropertyBlock();
            if (bodyRenderer != null && bodyRenderer.sharedMaterial != null)
            {
                if (bodyRenderer.sharedMaterial.HasProperty(BaseColorId))
                    _originalColor = bodyRenderer.sharedMaterial.GetColor(BaseColorId);
                else if (bodyRenderer.sharedMaterial.HasProperty(ColorId))
                    _originalColor = bodyRenderer.sharedMaterial.GetColor(ColorId);
            }

            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.spatialBlend = 0.85f;
                _audioSource.playOnAwake = false;
            }
        }

        private void Update()
        {
            if (enablePatrol && !_isDown)
            {
                float offset = Mathf.Sin(Time.time * patrolSpeed) * patrolDistance;
                transform.position = _startPosition + patrolAxis.normalized * offset;
            }

            if (pivotTransform != null)
            {
                _currentTiltAngle = Mathf.Lerp(_currentTiltAngle, _targetTiltAngle, Time.deltaTime * tiltSpeed);
                pivotTransform.localRotation = Quaternion.Euler(_currentTiltAngle, 0f, 0f);
            }

            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                if (_flashTimer <= 0f)
                {
                    SetBodyColor(_originalColor);
                }
            }
        }

        public bool ApplyHit(in HitInfo hit)
        {
            if (_isDown)
            {
                return false;
            }

            _currentHealth -= hit.Damage;
            _flashTimer = 0.11f;
            SetBodyColor(hit.IsCritical ? new Color(1f, 0.35f, 0.15f, 1f) : hitFlashColor);

            // Brief knockback tilt impulse
            _currentTiltAngle = Mathf.Clamp(_currentTiltAngle + 14f, 0f, knockedDownAngle);

            AudioClip ding = hit.IsCritical ? ProceduralWeaponAudio.BullseyeClip : ProceduralWeaponAudio.HitDingClip;
            _audioSource.pitch = hit.IsCritical ? 1.15f : Random.Range(0.95f, 1.05f);
            _audioSource.PlayOneShot(ding, 0.8f);

            int points = hitPoints + (hit.IsCritical ? bullseyeBonusPoints : 0);
            bool knockedDown = _currentHealth <= 0f;
            if (knockedDown)
            {
                points += knockdownBonusPoints;
                KnockDown();
            }

            if (scoreboard != null)
            {
                scoreboard.RegisterHit(points, hit.IsCritical, knockedDown);
            }

            return true;
        }

        private void KnockDown()
        {
            _isDown = true;
            _targetTiltAngle = knockedDownAngle;

            if (_resetCoroutine != null)
            {
                StopCoroutine(_resetCoroutine);
            }
            _resetCoroutine = StartCoroutine(ResetAfterDelay());
        }

        private IEnumerator ResetAfterDelay()
        {
            yield return new WaitForSeconds(resetDelay);
            _currentHealth = maxHealth;
            _isDown = false;
            _targetTiltAngle = 0f;
            _resetCoroutine = null;
        }

        private void SetBodyColor(Color color)
        {
            if (bodyRenderer == null) return;
            bodyRenderer.GetPropertyBlock(_propBlock);
            _propBlock.SetColor(BaseColorId, color);
            _propBlock.SetColor(ColorId, color);
            bodyRenderer.SetPropertyBlock(_propBlock);
        }
    }
}
