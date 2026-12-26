using System.Collections;
using UnityEngine;
using VRFps.Core;
using VRFps.Weapons;

namespace VRFps.Combat
{
    /// <summary>
    /// Character-based shooting dummy (zombie, soldier, skeleton...). Implements IDamageable so it works with
    /// every weapon today and with networked damage later. Features: body + head hitboxes (head = CriticalHitZone),
    /// hit flash, upper-body flinch, optional ping-pong patrol with walk animation, fall-over death and auto respawn.
    /// </summary>
    public class HumanoidTargetDummy : MonoBehaviour, IDamageable
    {
        private static readonly int SpeedParam = Animator.StringToHash("Speed");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [Header("Stats")]
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float respawnDelay = 4f;
        [SerializeField] private int hitPoints = 10;
        [SerializeField] private int headshotBonusPoints = 15;
        [SerializeField] private int killBonusPoints = 50;

        [Header("References")]
        [SerializeField] private Animator animator;
        [SerializeField] private Renderer[] bodyRenderers;
        [SerializeField] private Transform flinchBone;
        [SerializeField] private Collider[] hitboxes;
        [SerializeField] private ShootingRangeScoreboard scoreboard;

        [Header("Feedback")]
        [SerializeField] private Color hitFlashColor = new Color(1f, 0.55f, 0.45f, 1f);
        [SerializeField] private Color headshotFlashColor = new Color(1f, 0.3f, 0.1f, 1f);
        [SerializeField] private float flinchDegrees = 14f;
        [SerializeField] private float deathFallDuration = 0.55f;

        [Header("Optional Patrol")]
        [SerializeField] private bool enablePatrol;
        [SerializeField] private Vector3 patrolAxis = Vector3.right;
        [SerializeField] private float patrolDistance = 3f;
        [SerializeField] private float patrolSpeed = 1.2f;
        [Tooltip("Walk speed (m/s) at which the walk animation plays at 1x; keeps feet from sliding.")]
        [SerializeField] private float walkAnimationSpeed = 1.4f;

        private float _health;
        private bool _isDead;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;
        private float _patrolOffset;
        private int _patrolDirection = 1;
        private float _flashTimer;
        private float _flinchAngle;
        private Vector3 _flinchAxisWorld = Vector3.right;
        private MaterialPropertyBlock _block;
        private AudioSource _audio;
        private Coroutine _deathRoutine;

        public bool IsDead => _isDead;

        public void Configure(
            Animator anim,
            Renderer[] renderers,
            Transform flinch,
            Collider[] colliders,
            float health)
        {
            animator = anim;
            bodyRenderers = renderers;
            flinchBone = flinch;
            hitboxes = colliders;
            maxHealth = health;
        }

        public void ConfigurePatrol(bool patrol, Vector3 axis, float distance, float speed, float walkAnimSpeed)
        {
            enablePatrol = patrol;
            patrolAxis = axis;
            patrolDistance = distance;
            patrolSpeed = speed;
            walkAnimationSpeed = walkAnimSpeed;
        }

        public void SetScoreboard(ShootingRangeScoreboard board)
        {
            scoreboard = board;
        }

        private void Awake()
        {
            _health = maxHealth;
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
            _block = new MaterialPropertyBlock();

            _audio = GetComponent<AudioSource>();
            if (_audio == null)
            {
                _audio = gameObject.AddComponent<AudioSource>();
                _audio.spatialBlend = 0.9f;
                _audio.playOnAwake = false;
            }
        }

        private void Update()
        {
            if (!_isDead)
            {
                UpdatePatrol();
            }

            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                if (_flashTimer <= 0f)
                {
                    ClearFlash();
                }
            }
        }

        private void LateUpdate()
        {
            // Additive upper-body flinch applied after the Animator has posed the skeleton
            if (flinchBone == null || _flinchAngle <= 0.01f) return;

            flinchBone.rotation = Quaternion.AngleAxis(_flinchAngle, _flinchAxisWorld) * flinchBone.rotation;
            _flinchAngle = Mathf.Lerp(_flinchAngle, 0f, Time.deltaTime * 10f);
        }

        private void UpdatePatrol()
        {
            float speed = 0f;
            if (enablePatrol && patrolDistance > 0.01f && patrolSpeed > 0.01f)
            {
                _patrolOffset += _patrolDirection * patrolSpeed * Time.deltaTime;
                if (_patrolOffset > patrolDistance) { _patrolOffset = patrolDistance; _patrolDirection = -1; }
                else if (_patrolOffset < -patrolDistance) { _patrolOffset = -patrolDistance; _patrolDirection = 1; }

                Vector3 axis = patrolAxis.normalized;
                transform.position = _spawnPosition + axis * _patrolOffset;

                Quaternion face = Quaternion.LookRotation(axis * _patrolDirection, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, face, 360f * Time.deltaTime);
                speed = patrolSpeed;
            }

            if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
            {
                bool walking = speed > 0.01f;
                animator.SetFloat(SpeedParam, walking ? 1f : 0f, 0.15f, Time.deltaTime);
                animator.speed = walking ? Mathf.Clamp(speed / Mathf.Max(0.1f, walkAnimationSpeed), 0.4f, 2f) : 1f;
            }
        }

        public bool ApplyHit(in HitInfo hit)
        {
            if (_isDead) return false;

            _health -= hit.Damage;

            Flash(hit.IsCritical ? headshotFlashColor : hitFlashColor);

            Vector3 dir = hit.HitDirection.sqrMagnitude > 0.0001f ? hit.HitDirection.normalized : transform.forward;
            Vector3 axis = Vector3.Cross(Vector3.up, dir);
            if (axis.sqrMagnitude > 0.0001f)
            {
                _flinchAxisWorld = axis.normalized;
                _flinchAngle = Mathf.Min(_flinchAngle + flinchDegrees * (hit.IsCritical ? 1.6f : 1f), flinchDegrees * 2.5f);
            }

            AudioClip clip = hit.IsCritical ? ProceduralWeaponAudio.BullseyeClip : ProceduralWeaponAudio.HitDingClip;
            _audio.pitch = hit.IsCritical ? 1.1f : Random.Range(0.92f, 1.04f);
            _audio.PlayOneShot(clip, 0.8f);

            int points = hitPoints + (hit.IsCritical ? headshotBonusPoints : 0);
            bool killed = _health <= 0f;
            if (killed)
            {
                points += killBonusPoints;
                Die(dir);
            }

            if (scoreboard != null)
            {
                scoreboard.RegisterHit(points, hit.IsCritical, killed);
            }

            return true;
        }

        private void Die(Vector3 hitDirection)
        {
            _isDead = true;
            if (_deathRoutine != null) StopCoroutine(_deathRoutine);
            _deathRoutine = StartCoroutine(DeathRoutine(hitDirection));
        }

        private IEnumerator DeathRoutine(Vector3 hitDirection)
        {
            SetHitboxesEnabled(false);
            if (animator != null) animator.enabled = false; // freeze the current pose

            // Fall away from the shooter, pivoting at the feet
            Vector3 fallAxis = Vector3.Cross(Vector3.up, hitDirection);
            if (fallAxis.sqrMagnitude < 0.0001f) fallAxis = transform.right;
            fallAxis.Normalize();

            Vector3 pivot = transform.position;
            Quaternion startRot = transform.rotation;
            Vector3 startPos = transform.position;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / Mathf.Max(0.05f, deathFallDuration);
                float eased = t * t; // accelerate like gravity
                Quaternion fall = Quaternion.AngleAxis(Mathf.Lerp(0f, 88f, Mathf.Clamp01(eased)), fallAxis);
                transform.SetPositionAndRotation(pivot + fall * (startPos - pivot), fall * startRot);
                yield return null;
            }

            yield return new WaitForSeconds(respawnDelay);
            Respawn();
        }

        private void Respawn()
        {
            _health = maxHealth;
            _isDead = false;
            _flinchAngle = 0f;
            _patrolOffset = 0f;
            _patrolDirection = 1;
            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
            if (animator != null) animator.enabled = true;
            SetHitboxesEnabled(true);
            ClearFlash();
            _deathRoutine = null;
        }

        private void SetHitboxesEnabled(bool enabled)
        {
            if (hitboxes == null) return;
            for (int i = 0; i < hitboxes.Length; i++)
            {
                if (hitboxes[i] != null) hitboxes[i].enabled = enabled;
            }
        }

        private void Flash(Color color)
        {
            if (bodyRenderers == null) return;
            _flashTimer = 0.1f;
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                Renderer r = bodyRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, color);
                _block.SetColor(ColorId, color);
                r.SetPropertyBlock(_block);
            }
        }

        private void ClearFlash()
        {
            if (bodyRenderers == null) return;
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                if (bodyRenderers[i] != null) bodyRenderers[i].SetPropertyBlock(null);
            }
        }
    }
}
