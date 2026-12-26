using UnityEngine;
using VRFps.Core;

namespace VRFps.Player
{
    /// <summary>
    /// CharacterController-based FPS locomotion shared across Desktop and Meta Quest 3S VR.
    /// Reads PlayerInputFrame so future multiplayer networking can drive this motor identically.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FPSPlayerMotor : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private DualModePlayerRig playerRig;
        [SerializeField] private PlayerInputRouter inputRouter;

        [Header("Movement Speeds")]
        [SerializeField] private float walkSpeed = 4.6f;
        [SerializeField] private float sprintSpeed = 7.2f;
        [SerializeField] private float crouchSpeed = 2.6f;
        [SerializeField] private float acceleration = 18f;
        [SerializeField] private float airControlFactor = 0.35f;

        [Header("Jump & Gravity")]
        [SerializeField] private float jumpHeight = 1.35f;
        [SerializeField] private float gravity = -22f;
        [SerializeField] private float coyoteTime = 0.12f;
        [SerializeField] private float jumpBufferTime = 0.12f;

        [Header("Standing & Crouch Dimensions")]
        [SerializeField] private float standingHeight = 1.8f;
        [SerializeField] private float crouchingHeight = 1.15f;
        [SerializeField] private float desktopStandingEyeHeight = 1.62f;
        [SerializeField] private float desktopCrouchingEyeHeight = 1.0f;
        [SerializeField] private float vrCrouchOffsetDrop = 0.52f;
        [SerializeField] private float crouchTransitionSpeed = 12f;
        [SerializeField] private LayerMask ceilingCheckMask = ~0;

        [Header("Desktop Look")]
        [SerializeField] private float mouseSensitivity = 0.14f;
        [SerializeField] private float minPitch = -85f;
        [SerializeField] private float maxPitch = 85f;
        [SerializeField] private float sprintFovBoost = 6f;
        [SerializeField] private float fovTransitionSpeed = 10f;

        [Header("VR Turning")]
        [SerializeField] private VRTurnMode vrTurnMode = VRTurnMode.Snap;
        [SerializeField] private float vrSnapTurnAngle = 45f;
        [SerializeField] private float vrSnapTurnThreshold = 0.65f;
        [SerializeField] private float vrSnapResetThreshold = 0.25f;
        [SerializeField] private float vrSmoothTurnSpeed = 110f;

        private CharacterController _controller;
        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;
        private float _cameraPitch;
        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private bool _isCrouching;
        private bool _snapTurnReady = true;

        public bool IsGrounded => _controller != null && _controller.isGrounded;
        public bool IsCrouching => _isCrouching;
        public bool IsSprinting { get; private set; }
        public float CurrentHorizontalSpeed => _horizontalVelocity.magnitude;
        public float NormalizedMoveSpeed => walkSpeed > 0.01f ? Mathf.Clamp01(CurrentHorizontalSpeed / sprintSpeed) : 0f;
        public VRTurnMode TurnMode
        {
            get => vrTurnMode;
            set => vrTurnMode = value;
        }

        public void ConfigureReferences(DualModePlayerRig rig, PlayerInputRouter router)
        {
            playerRig = rig;
            inputRouter = router;
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (playerRig == null) playerRig = GetComponent<DualModePlayerRig>();
            if (inputRouter == null) inputRouter = GetComponent<PlayerInputRouter>();

            _controller.height = standingHeight;
            _controller.center = new Vector3(0f, standingHeight * 0.5f, 0f);
        }

        private void Update()
        {
            if (inputRouter == null || playerRig == null)
            {
                return;
            }

            PlayerInputFrame input = inputRouter.CurrentFrame;
            bool isVR = playerRig.ActiveMode == ActiveControlMode.VR;

            if (isVR)
            {
                HandleVRTurn(input.TurnAxis);
            }
            else
            {
                HandleDesktopLook(input.LookDelta);
            }

            HandleCrouchAndHeight(input.CrouchHeld, isVR);
            HandleMovementAndJump(input, isVR);
            UpdateDesktopCameraFov(isVR);
        }

        private void HandleDesktopLook(Vector2 lookDelta)
        {
            if (lookDelta.sqrMagnitude <= 0f)
            {
                return;
            }

            float yawDelta = lookDelta.x * mouseSensitivity;
            float pitchDelta = lookDelta.y * mouseSensitivity;

            transform.Rotate(Vector3.up, yawDelta, Space.World);
            _cameraPitch = Mathf.Clamp(_cameraPitch - pitchDelta, minPitch, maxPitch);

            if (playerRig.PlayerCamera != null)
            {
                playerRig.PlayerCamera.transform.localRotation = Quaternion.Euler(_cameraPitch, 0f, 0f);
            }
        }

        private void HandleVRTurn(Vector2 turnAxis)
        {
            float turnX = turnAxis.x;

            if (vrTurnMode == VRTurnMode.Snap)
            {
                if (_snapTurnReady && Mathf.Abs(turnX) >= vrSnapTurnThreshold)
                {
                    float angle = Mathf.Sign(turnX) * vrSnapTurnAngle;
                    RotateRigAroundHead(angle);
                    _snapTurnReady = false;
                }
                else if (!_snapTurnReady && Mathf.Abs(turnX) <= vrSnapResetThreshold)
                {
                    _snapTurnReady = true;
                }
            }
            else
            {
                if (Mathf.Abs(turnX) > 0.15f)
                {
                    RotateRigAroundHead(turnX * vrSmoothTurnSpeed * Time.deltaTime);
                }
            }
        }

        private void RotateRigAroundHead(float angleDegrees)
        {
            if (playerRig.PlayerCamera != null)
            {
                Vector3 headWorldPos = playerRig.PlayerCamera.transform.position;
                transform.RotateAround(headWorldPos, Vector3.up, angleDegrees);
            }
            else
            {
                transform.Rotate(Vector3.up, angleDegrees, Space.World);
            }
        }

        private void HandleCrouchAndHeight(bool wantsCrouch, bool isVR)
        {
            bool targetCrouch = wantsCrouch;
            if (!targetCrouch && _isCrouching && !CanStandUp())
            {
                targetCrouch = true;
            }

            _isCrouching = targetCrouch;

            float targetColliderHeight = _isCrouching ? crouchingHeight : standingHeight;
            if (isVR && playerRig.PlayerCamera != null)
            {
                // Respect real-world physical ducking in VR too
                float headLocalY = playerRig.PlayerCamera.transform.localPosition.y +
                                   (playerRig.CameraOffset != null ? playerRig.CameraOffset.localPosition.y : 0f);
                if (headLocalY > 0.6f)
                {
                    targetColliderHeight = Mathf.Clamp(headLocalY + 0.12f, crouchingHeight, standingHeight);
                }
            }

            float newHeight = Mathf.Lerp(_controller.height, targetColliderHeight, Time.deltaTime * crouchTransitionSpeed);
            _controller.height = newHeight;
            _controller.center = new Vector3(0f, newHeight * 0.5f, 0f);

            if (playerRig.CameraOffset != null)
            {
                float targetOffsetY = isVR
                    ? (_isCrouching ? -vrCrouchOffsetDrop : 0f)
                    : (_isCrouching ? desktopCrouchingEyeHeight : desktopStandingEyeHeight);

                Vector3 offsetPos = playerRig.CameraOffset.localPosition;
                offsetPos.y = Mathf.Lerp(offsetPos.y, targetOffsetY, Time.deltaTime * crouchTransitionSpeed);
                playerRig.CameraOffset.localPosition = offsetPos;
            }
        }

        private bool CanStandUp()
        {
            float radius = Mathf.Max(0.1f, _controller.radius * 0.9f);
            float checkDistance = standingHeight - _controller.height + 0.05f;
            if (checkDistance <= 0.01f)
            {
                return true;
            }

            Vector3 origin = transform.position + Vector3.up * (_controller.height - radius);
            return !Physics.SphereCast(origin, radius, Vector3.up, out _, checkDistance, ceilingCheckMask, QueryTriggerInteraction.Ignore);
        }

        private void HandleMovementAndJump(in PlayerInputFrame input, bool isVR)
        {
            bool grounded = _controller.isGrounded;
            if (grounded)
            {
                _coyoteTimer = coyoteTime;
                if (_verticalVelocity < 0f)
                {
                    _verticalVelocity = -2f;
                }
            }
            else
            {
                _coyoteTimer -= Time.deltaTime;
            }

            if (input.JumpPressed)
            {
                _jumpBufferTimer = jumpBufferTime;
            }
            else
            {
                _jumpBufferTimer -= Time.deltaTime;
            }

            // Compute head-relative XZ basis so movement works identically for PC and VR
            Transform basis = (isVR && playerRig.PlayerCamera != null) ? playerRig.PlayerCamera.transform : transform;
            Vector3 forward = basis.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = transform.forward;
            forward.Normalize();

            Vector3 right = basis.right;
            right.y = 0f;
            if (right.sqrMagnitude < 0.0001f) right = transform.right;
            right.Normalize();

            Vector2 moveInput = Vector2.ClampMagnitude(input.Move, 1f);
            Vector3 moveDir = (forward * moveInput.y + right * moveInput.x);

            bool movingForward = moveInput.y > 0.1f;
            IsSprinting = input.SprintHeld && !_isCrouching && movingForward && moveInput.sqrMagnitude > 0.01f;

            float targetSpeed = _isCrouching ? crouchSpeed : (IsSprinting ? sprintSpeed : walkSpeed);
            Vector3 desiredHorizontal = moveDir * targetSpeed;

            float accel = grounded ? acceleration : acceleration * airControlFactor;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, desiredHorizontal, accel * Time.deltaTime);

            if (_jumpBufferTimer > 0f && _coyoteTimer > 0f && !_isCrouching)
            {
                _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                _jumpBufferTimer = 0f;
                _coyoteTimer = 0f;
            }

            _verticalVelocity += gravity * Time.deltaTime;

            Vector3 totalMotion = _horizontalVelocity + Vector3.up * _verticalVelocity;
            _controller.Move(totalMotion * Time.deltaTime);
        }

        private void UpdateDesktopCameraFov(bool isVR)
        {
            if (isVR || playerRig.PlayerCamera == null)
            {
                return;
            }

            float targetFov = playerRig.DesktopFieldOfView + (IsSprinting ? sprintFovBoost : 0f);
            playerRig.PlayerCamera.fieldOfView = Mathf.Lerp(
                playerRig.PlayerCamera.fieldOfView,
                targetFov,
                Time.deltaTime * fovTransitionSpeed);
        }
    }
}
