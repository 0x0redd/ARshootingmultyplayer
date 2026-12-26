using System;
using System.Collections;
using UnityEngine;
using VRFps.Core;

namespace VRFps.Weapons
{
    /// <summary>
    /// Modular weapon component supporting both Desktop FPS viewmodel aiming and true physical VR aiming.
    /// Swap in any Asset Store weapon mesh under VisualRoot and align MuzzlePoint — no code changes required.
    /// </summary>
    public class WeaponController : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private WeaponConfig config;

        [Header("Sockets (Swap Asset Store Models under VisualRoot)")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private Light muzzleFlashLight;
        [SerializeField] private GameObject muzzleFlashVisual;
        [SerializeField] private LineRenderer laserSightLine;
        [SerializeField] private AudioSource audioSource;

        [Header("Optional Rigged FPS Model & Animations")]
        [SerializeField] private Animator weaponAnimator;
        [SerializeField] private Renderer[] embeddedFpsArmRenderers;
        [SerializeField] private bool hideEmbeddedArmsInVR = true;
        [SerializeField] private float animatedRecoilScale = 0.4f;
        [Tooltip("Float parameter on the Reload states' speed multiplier; falls back to Animator.speed when missing.")]
        [SerializeField] private string reloadSpeedParameter = "ReloadSpeed";

        [Header("Procedural Reload (weapons without a Reload animation)")]
        [SerializeField] private float proceduralReloadRoll = -30f;
        [SerializeField] private float proceduralReloadPitch = 4f;
        [SerializeField] private Vector3 proceduralReloadOffset = new Vector3(-0.045f, 0.02f, 0.05f);

        [Header("Hit Detection")]
        [SerializeField] private LayerMask hitMask = ~0;

        [Header("Procedural Sway & Bob (Desktop)")]
        [SerializeField] private float adsLerpSpeed = 14f;
        [SerializeField] private float walkBobAmplitude = 0.008f;
        [SerializeField] private float walkBobFrequency = 9.5f;

        private int _currentAmmo;
        private bool _isReloading;
        private float _reloadProgress;
        private float _nextFireTime;
        private float _recoilOffsetZ;
        private float _recoilPitchX;
        private float _bobTimer;
        private float _adsWeight;
        private bool _laserEnabled;
        private ActiveControlMode _activeMode = ActiveControlMode.Desktop;
        private Coroutine _reloadCoroutine;
        private Coroutine _muzzleFlashCoroutine;
        private float _reloadClipLength;
        private float _reloadEmptyClipLength;
        private int _reloadSpeedParamHash;
        private bool _hasReloadSpeedParam;
        private bool _usingAnimatorSpeedFallback;

        private static Material _sharedTracerMaterial;
        private static Material _sharedLaserMaterial;

        private static readonly int AnimStateDraw = Animator.StringToHash("Draw");
        private static readonly int AnimStateFire = Animator.StringToHash("Fire");
        private static readonly int AnimStateReload = Animator.StringToHash("Reload");
        private static readonly int AnimStateReloadEmpty = Animator.StringToHash("ReloadEmpty");

        public event Action<int, int> OnAmmoChanged;
        public event Action<bool, float> OnReloadProgressChanged;
        public event Action<bool> OnHitConfirmed;

        public WeaponConfig Config => config;
        public string WeaponName => config != null ? config.weaponName : gameObject.name;
        public int CurrentAmmo => _currentAmmo;
        public int MagazineSize => config != null ? config.magazineSize : 0;
        public bool IsReloading => _isReloading;
        public float ReloadProgress => _reloadProgress;
        public bool LaserEnabled => _laserEnabled;
        /// <summary>True when this weapon has no Reload animation and reloads with the procedural tilt + arms IK.</summary>
        public bool UsesProceduralReload => !HasAnimatorState(AnimStateReload);
        public Transform VisualRoot => visualRoot;
        public Transform MuzzlePoint => muzzlePoint;

        public void Configure(
            WeaponConfig weaponConfig,
            Transform visual,
            Transform muzzle,
            Light flashLight,
            GameObject flashMesh,
            LineRenderer laser,
            AudioSource source,
            Animator animator = null,
            Renderer[] fpsArmRenderers = null)
        {
            config = weaponConfig;
            visualRoot = visual;
            muzzlePoint = muzzle;
            muzzleFlashLight = flashLight;
            muzzleFlashVisual = flashMesh;
            laserSightLine = laser;
            audioSource = source;
            weaponAnimator = animator;
            embeddedFpsArmRenderers = fpsArmRenderers;
        }

        private void Awake()
        {
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                    audioSource.spatialBlend = 0.6f;
                    audioSource.playOnAwake = false;
                }
            }

            if (config != null)
            {
                _currentAmmo = config.magazineSize;
            }

            if (muzzleFlashLight != null) muzzleFlashLight.enabled = false;
            if (muzzleFlashVisual != null) muzzleFlashVisual.SetActive(false);

            if (weaponAnimator == null && visualRoot != null)
            {
                weaponAnimator = visualRoot.GetComponentInChildren<Animator>(includeInactive: true);
            }

            CacheReloadAnimationInfo();
            SetupLaserLine();
        }

        private void CacheReloadAnimationInfo()
        {
            _reloadClipLength = 0f;
            _reloadEmptyClipLength = 0f;
            _hasReloadSpeedParam = false;
            if (!HasActiveAnimator()) return;

            foreach (AnimationClip clip in weaponAnimator.runtimeAnimatorController.animationClips)
            {
                if (clip == null) continue;
                string n = clip.name.ToLowerInvariant();
                if (!n.Contains("reload")) continue;
                if (n.Contains("empty")) _reloadEmptyClipLength = clip.length;
                else _reloadClipLength = clip.length;
            }

            _reloadSpeedParamHash = Animator.StringToHash(reloadSpeedParameter);
            foreach (AnimatorControllerParameter p in weaponAnimator.parameters)
            {
                if (p.nameHash == _reloadSpeedParamHash && p.type == AnimatorControllerParameterType.Float)
                {
                    _hasReloadSpeedParam = true;
                    break;
                }
            }
        }

        private void SetReloadPlaybackSpeed(float speed)
        {
            if (!HasActiveAnimator()) return;
            if (_hasReloadSpeedParam)
            {
                weaponAnimator.SetFloat(_reloadSpeedParamHash, speed);
            }
            else
            {
                weaponAnimator.speed = speed;
                _usingAnimatorSpeedFallback = !Mathf.Approximately(speed, 1f);
            }
        }

        private void OnEnable()
        {
            _isReloading = false;
            _reloadProgress = 0f;
            if (muzzleFlashLight != null) muzzleFlashLight.enabled = false;
            if (muzzleFlashVisual != null) muzzleFlashVisual.SetActive(false);
            ApplyModePose();
            PlayAnimatorStateIfExists(AnimStateDraw);
            NotifyState();
        }

        private void OnDisable()
        {
            if (_reloadCoroutine != null)
            {
                StopCoroutine(_reloadCoroutine);
                _reloadCoroutine = null;
            }

            // Switching weapons mid-reload cancels it: ammo stays as it was, the magazine is refilled only at the end.
            _isReloading = false;
            _reloadProgress = 0f;
            if (_usingAnimatorSpeedFallback) SetReloadPlaybackSpeed(1f);
        }

        public void SetControlMode(ActiveControlMode mode)
        {
            _activeMode = mode;
            // Turn laser on by default in VR to make aiming intuitive during exploration
            _laserEnabled = mode == ActiveControlMode.VR;
            ApplyModePose();
        }

        public void ToggleLaser()
        {
            _laserEnabled = !_laserEnabled;
            if (laserSightLine != null)
            {
                laserSightLine.enabled = _laserEnabled;
            }
        }

        public void NotifyState()
        {
            OnAmmoChanged?.Invoke(_currentAmmo, MagazineSize);
            OnReloadProgressChanged?.Invoke(_isReloading, _reloadProgress);
        }

        public void TickWeapon(
            in PlayerInputFrame input,
            Camera aimCamera,
            float normalizedMoveSpeed,
            bool isGrounded,
            Transform ignoreRoot)
        {
            if (config == null)
            {
                return;
            }

            // Reload input
            if (input.ReloadPressed && !_isReloading && _currentAmmo < config.magazineSize)
            {
                StartReload();
            }

            // Fire input
            bool wantsFire = config.isAutomatic ? input.FireHeld : input.FirePressed;
            if (wantsFire && !_isReloading && Time.time >= _nextFireTime)
            {
                if (_currentAmmo > 0)
                {
                    Fire(aimCamera, input.AimHeld, ignoreRoot);
                }
                else
                {
                    _nextFireTime = Time.time + 0.25f;
                    PlayClip(config.emptyClipOverride != null ? config.emptyClipOverride : ProceduralWeaponAudio.EmptyClip, 1f, 0.7f);
                    StartReload();
                }
            }

            UpdatePoseAndRecoil(input.AimHeld, normalizedMoveSpeed, isGrounded);
            UpdateLaserSight(ignoreRoot);
        }

        private void Fire(Camera aimCamera, bool isAiming, Transform ignoreRoot)
        {
            _nextFireTime = Time.time + (1f / Mathf.Max(0.1f, config.fireRate));
            _currentAmmo = Mathf.Max(0, _currentAmmo - 1);
            OnAmmoChanged?.Invoke(_currentAmmo, config.magazineSize);

            // Compute ray origin & direction:
            // Desktop fires through screen center for exact crosshair accuracy; VR fires directly along muzzle forward.
            Vector3 rayOrigin;
            Vector3 rayDir;

            if (_activeMode == ActiveControlMode.Desktop && aimCamera != null)
            {
                rayOrigin = aimCamera.transform.position;
                rayDir = aimCamera.transform.forward;
            }
            else if (muzzlePoint != null)
            {
                rayOrigin = muzzlePoint.position;
                rayDir = muzzlePoint.forward;
            }
            else
            {
                rayOrigin = transform.position;
                rayDir = transform.forward;
            }

            float spread = isAiming ? config.adsSpreadDegrees : config.hipSpreadDegrees;
            if (spread > 0.001f)
            {
                rayDir = ApplySpread(rayDir, spread);
            }

            Vector3 tracerStart = muzzlePoint != null ? muzzlePoint.position : rayOrigin;
            Vector3 tracerEnd = rayOrigin + rayDir * config.maxRange;

            if (RaycastIgnoringSelf(rayOrigin, rayDir, config.maxRange, ignoreRoot, out RaycastHit hit))
            {
                tracerEnd = hit.point;
                SpawnImpactMarker(hit.point, hit.normal);

                var damageable = hit.collider.GetComponentInParent<IDamageable>();
                if (damageable != null)
                {
                    var critZone = hit.collider.GetComponent<CriticalHitZone>();
                    bool isCritical = critZone != null || hit.collider.CompareTag("Finish") || hit.collider.name.Contains("Bullseye");
                    float critMultiplier = critZone != null ? critZone.DamageMultiplier : 2f;
                    var hitInfo = new HitInfo
                    {
                        Damage = isCritical ? config.damage * critMultiplier : config.damage,
                        HitPoint = hit.point,
                        HitNormal = hit.normal,
                        HitDirection = rayDir,
                        IsCritical = isCritical,
                        AttackerId = 0
                    };

                    if (damageable.ApplyHit(in hitInfo))
                    {
                        OnHitConfirmed?.Invoke(isCritical);
                    }
                }
                else if (hit.rigidbody != null)
                {
                    hit.rigidbody.AddForceAtPosition(rayDir * 6f, hit.point, ForceMode.Impulse);
                }
            }

            SpawnTracer(tracerStart, tracerEnd, config.tracerColor, config.tracerDuration);
            TriggerMuzzleFlash();

            // Recoil impulse
            float recoilMult = HasActiveAnimator() ? animatedRecoilScale : 1f;
            _recoilOffsetZ = Mathf.Min(_recoilOffsetZ + config.recoilKickBack * recoilMult, config.recoilKickBack * 2.5f);
            _recoilPitchX = Mathf.Min(_recoilPitchX + config.recoilKickUpDegrees * recoilMult, config.recoilKickUpDegrees * 2.8f);

            PlayAnimatorStateIfExists(AnimStateFire);

            AudioClip clip = config.fireClipOverride != null ? config.fireClipOverride : ProceduralWeaponAudio.GunshotClip;
            float pitchJitter = UnityEngine.Random.Range(0.95f, 1.05f);
            PlayClip(clip, config.fireSoundPitch * pitchJitter, 0.85f);
        }

        private bool RaycastIgnoringSelf(Vector3 origin, Vector3 dir, float range, Transform ignoreRoot, out RaycastHit bestHit)
        {
            RaycastHit[] hits = Physics.RaycastAll(origin, dir, range, hitMask, QueryTriggerInteraction.Collide);
            bestHit = default;
            float minDist = float.MaxValue;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit candidate = hits[i];
                if (candidate.collider == null) continue;
                if (ignoreRoot != null && candidate.transform.IsChildOf(ignoreRoot)) continue;

                // Ignore non-damageable trigger volumes
                if (candidate.collider.isTrigger && candidate.collider.GetComponentInParent<IDamageable>() == null)
                {
                    continue;
                }

                if (candidate.distance < minDist)
                {
                    minDist = candidate.distance;
                    bestHit = candidate;
                    found = true;
                }
            }

            return found;
        }

        private void StartReload()
        {
            if (_isReloading || config == null)
            {
                return;
            }

            if (_reloadCoroutine != null)
            {
                StopCoroutine(_reloadCoroutine);
            }

            _reloadCoroutine = StartCoroutine(ReloadRoutine());
        }

        private IEnumerator ReloadRoutine()
        {
            _isReloading = true;
            _reloadProgress = 0f;
            OnReloadProgressChanged?.Invoke(true, 0f);

            // The gameplay reload and the animation are one thing: config.reloadDuration sets the length of the
            // normal reload, the clip is played at the matching speed, and ammo/firing unlock only when it ends.
            float duration = Mathf.Max(0.2f, config.reloadDuration);
            if (HasAnimatorState(AnimStateReload))
            {
                bool emptyReload = _currentAmmo <= 0 && HasAnimatorState(AnimStateReloadEmpty) && _reloadEmptyClipLength > 0f;
                float speed = _reloadClipLength > 0f ? Mathf.Clamp(_reloadClipLength / duration, 0.5f, 2f) : 1f;
                float clipLength = emptyReload ? _reloadEmptyClipLength : _reloadClipLength;
                if (clipLength > 0f)
                {
                    duration = clipLength / speed;
                }

                SetReloadPlaybackSpeed(speed);
                PlayAnimatorStateIfExists(emptyReload ? AnimStateReloadEmpty : AnimStateReload);
            }

            AudioClip clip = config.reloadClipOverride != null ? config.reloadClipOverride : ProceduralWeaponAudio.ReloadClip;
            PlayClip(clip, 1f, 0.75f);

            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                _reloadProgress = Mathf.Clamp01(elapsed / duration);
                OnReloadProgressChanged?.Invoke(true, _reloadProgress);
                yield return null;
            }

            _currentAmmo = config.magazineSize;
            _isReloading = false;
            _reloadProgress = 0f;
            _reloadCoroutine = null;
            if (_usingAnimatorSpeedFallback) SetReloadPlaybackSpeed(1f);

            OnAmmoChanged?.Invoke(_currentAmmo, config.magazineSize);
            OnReloadProgressChanged?.Invoke(false, 0f);
        }

        private void ApplyModePose()
        {
            if (config == null) return;

            if (_activeMode == ActiveControlMode.VR)
            {
                transform.localPosition = config.vrGripPositionOffset;
                transform.localRotation = Quaternion.Euler(config.vrGripRotationOffset);
            }
            else
            {
                transform.localPosition = config.desktopHipPosition;
                transform.localRotation = Quaternion.identity;
            }

            if (laserSightLine != null)
            {
                laserSightLine.enabled = _laserEnabled;
            }

            UpdateEmbeddedArmsVisibility();
        }

        private void UpdateEmbeddedArmsVisibility()
        {
            if (embeddedFpsArmRenderers == null || embeddedFpsArmRenderers.Length == 0)
            {
                return;
            }

            bool showArms = !(_activeMode == ActiveControlMode.VR && hideEmbeddedArmsInVR);
            for (int i = 0; i < embeddedFpsArmRenderers.Length; i++)
            {
                if (embeddedFpsArmRenderers[i] != null)
                {
                    embeddedFpsArmRenderers[i].enabled = showArms;
                }
            }
        }

        private bool HasActiveAnimator()
        {
            return weaponAnimator != null && weaponAnimator.runtimeAnimatorController != null;
        }

        private bool HasAnimatorState(int stateHash)
        {
            return HasActiveAnimator() && weaponAnimator.HasState(0, stateHash);
        }

        private void PlayAnimatorStateIfExists(int stateHash)
        {
            if (!HasAnimatorState(stateHash))
            {
                return;
            }

            weaponAnimator.Play(stateHash, 0, 0f);
        }

        private void UpdatePoseAndRecoil(bool isAiming, float normalizedMoveSpeed, bool isGrounded)
        {
            float returnSpeed = config != null ? config.recoilReturnSpeed : 14f;
            _recoilOffsetZ = Mathf.Lerp(_recoilOffsetZ, 0f, Time.deltaTime * returnSpeed);
            _recoilPitchX = Mathf.Lerp(_recoilPitchX, 0f, Time.deltaTime * returnSpeed);

            // Procedural reload (no Reload animation): roll the magazine well towards the left hand and lift the
            // muzzle a little; the arms IK moves the left hand and magazine on the same timeline.
            Quaternion reloadRot = Quaternion.identity;
            Vector3 reloadPos = Vector3.zero;
            if (_isReloading && UsesProceduralReload)
            {
                float e = ProceduralReloadEnvelope(_reloadProgress);
                reloadRot = Quaternion.Euler(-proceduralReloadPitch * e, -4f * e, proceduralReloadRoll * e);
                reloadPos = proceduralReloadOffset * e;
            }

            if (_activeMode == ActiveControlMode.Desktop)
            {
                float targetAds = (isAiming && !_isReloading) ? 1f : 0f;
                _adsWeight = Mathf.Lerp(_adsWeight, targetAds, Time.deltaTime * adsLerpSpeed);

                Vector3 basePos = Vector3.Lerp(config.desktopHipPosition, config.desktopAdsPosition, _adsWeight);

                // Subtle walk bob reduced during ADS
                Vector3 bobOffset = Vector3.zero;
                if (isGrounded && normalizedMoveSpeed > 0.05f)
                {
                    _bobTimer += Time.deltaTime * walkBobFrequency * (0.7f + normalizedMoveSpeed * 0.6f);
                    float bobScale = Mathf.Lerp(1f, 0.2f, _adsWeight) * normalizedMoveSpeed;
                    bobOffset.x = Mathf.Cos(_bobTimer * 0.5f) * walkBobAmplitude * bobScale;
                    bobOffset.y = Mathf.Abs(Mathf.Sin(_bobTimer)) * walkBobAmplitude * bobScale;
                }

                transform.localPosition = basePos + bobOffset + reloadPos + new Vector3(0f, 0f, -_recoilOffsetZ);
                transform.localRotation = Quaternion.Euler(-_recoilPitchX, 0f, 0f) * reloadRot;
            }
            else
            {
                transform.localPosition = config.vrGripPositionOffset + reloadPos * 0.5f + new Vector3(0f, 0f, -_recoilOffsetZ * 0.7f);
                transform.localRotation = Quaternion.Euler(config.vrGripRotationOffset + new Vector3(-_recoilPitchX * 0.7f, 0f, 0f)) * reloadRot;
            }
        }

#if UNITY_EDITOR
        /// <summary>
        /// Editor preview / setup-tool helper: puts the weapon in its Desktop hip or ADS pose, optionally frozen at a
        /// procedural reload progress (0..1, negative = not reloading), without recoil or bob.
        /// </summary>
        public void EditorPreviewPose(bool aiming, float reloadProgress)
        {
            if (config == null) return;
            _activeMode = ActiveControlMode.Desktop;
            _isReloading = reloadProgress >= 0f;
            _reloadProgress = Mathf.Clamp01(reloadProgress);
            _recoilOffsetZ = 0f;
            _recoilPitchX = 0f;
            _adsWeight = aiming && !_isReloading ? 1f : 0f;

            Quaternion reloadRot = Quaternion.identity;
            Vector3 reloadPos = Vector3.zero;
            if (_isReloading && UsesProceduralReload)
            {
                float e = ProceduralReloadEnvelope(_reloadProgress);
                reloadRot = Quaternion.Euler(-proceduralReloadPitch * e, -4f * e, proceduralReloadRoll * e);
                reloadPos = proceduralReloadOffset * e;
            }

            transform.localPosition = Vector3.Lerp(config.desktopHipPosition, config.desktopAdsPosition, _adsWeight) + reloadPos;
            transform.localRotation = reloadRot;
        }

        public void EditorClearPreview()
        {
            _isReloading = false;
            _reloadProgress = 0f;
            _adsWeight = 0f;
            if (config != null)
            {
                transform.localPosition = config.desktopHipPosition;
                transform.localRotation = Quaternion.identity;
            }
        }
#endif

        private static float ProceduralReloadEnvelope(float progress)
        {
            float tIn = Mathf.Clamp01(progress / 0.15f);
            float tOut = Mathf.Clamp01((1f - progress) / 0.18f);
            return Mathf.SmoothStep(0f, 1f, Mathf.Min(tIn, tOut));
        }

        private void UpdateLaserSight(Transform ignoreRoot)
        {
            if (laserSightLine == null || muzzlePoint == null)
            {
                return;
            }

            laserSightLine.enabled = _laserEnabled && !_isReloading;
            if (!laserSightLine.enabled)
            {
                return;
            }

            Vector3 start = muzzlePoint.position;
            Vector3 dir = muzzlePoint.forward;
            float length = 45f;
            if (RaycastIgnoringSelf(start, dir, length, ignoreRoot, out RaycastHit hit))
            {
                length = hit.distance;
            }

            laserSightLine.useWorldSpace = true;
            laserSightLine.positionCount = 2;
            laserSightLine.SetPosition(0, start);
            laserSightLine.SetPosition(1, start + dir * length);
        }

        private void SetupLaserLine()
        {
            if (laserSightLine == null) return;

            laserSightLine.startWidth = 0.004f;
            laserSightLine.endWidth = 0.002f;
            laserSightLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            laserSightLine.receiveShadows = false;
            laserSightLine.material = GetSharedLaserMaterial();
            laserSightLine.startColor = new Color(1f, 0.15f, 0.15f, 0.85f);
            laserSightLine.endColor = new Color(1f, 0.15f, 0.15f, 0.15f);
            laserSightLine.enabled = _laserEnabled;
        }

        private void TriggerMuzzleFlash()
        {
            if (_muzzleFlashCoroutine != null)
            {
                StopCoroutine(_muzzleFlashCoroutine);
            }
            _muzzleFlashCoroutine = StartCoroutine(MuzzleFlashRoutine());
        }

        private IEnumerator MuzzleFlashRoutine()
        {
            if (muzzleFlashLight != null) muzzleFlashLight.enabled = true;
            if (muzzleFlashVisual != null)
            {
                muzzleFlashVisual.SetActive(true);
                muzzleFlashVisual.transform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            }

            yield return new WaitForSeconds(0.045f);

            if (muzzleFlashLight != null) muzzleFlashLight.enabled = false;
            if (muzzleFlashVisual != null) muzzleFlashVisual.SetActive(false);
            _muzzleFlashCoroutine = null;
        }

        private static Vector3 ApplySpread(Vector3 direction, float spreadDegrees)
        {
            float yaw = UnityEngine.Random.Range(-spreadDegrees, spreadDegrees);
            float pitch = UnityEngine.Random.Range(-spreadDegrees, spreadDegrees);
            return (Quaternion.Euler(pitch, yaw, 0f) * direction).normalized;
        }

        private void SpawnTracer(Vector3 start, Vector3 end, Color color, float duration)
        {
            var go = new GameObject("BulletTracer");
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            lr.startWidth = 0.012f;
            lr.endWidth = 0.006f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.material = GetSharedTracerMaterial();
            lr.startColor = color;
            lr.endColor = new Color(color.r, color.g, color.b, 0.15f);
            Destroy(go, Mathf.Max(0.02f, duration));
        }

        private void SpawnImpactMarker(Vector3 point, Vector3 normal)
        {
            var spark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            spark.name = "ImpactSpark";
            Destroy(spark.GetComponent<Collider>());
            spark.transform.position = point + normal * 0.01f;
            spark.transform.localScale = Vector3.one * 0.055f;

            var renderer = spark.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = GetSharedTracerMaterial();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Destroy(spark, 0.14f);
        }

        private static Material GetSharedTracerMaterial()
        {
            if (_sharedTracerMaterial == null)
            {
                _sharedTracerMaterial = VRFps.Core.RenderPipelineShaders.CreateUnlit(new Color(1f, 0.9f, 0.45f, 1f));
            }
            return _sharedTracerMaterial;
        }

        private static Material GetSharedLaserMaterial()
        {
            if (_sharedLaserMaterial == null)
            {
                _sharedLaserMaterial = VRFps.Core.RenderPipelineShaders.CreateUnlit(new Color(1f, 0.15f, 0.15f, 0.85f));
            }
            return _sharedLaserMaterial;
        }

        private void PlayClip(AudioClip clip, float pitch, float volume)
        {
            if (audioSource == null || clip == null) return;
            audioSource.pitch = pitch;
            audioSource.PlayOneShot(clip, volume);
        }
    }
}
