using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public class ImmersiveCameraController : MonoBehaviour
{
    [Header("Movement Root")]
    [Tooltip("XR Origin / Player root assign করুন। খালি রাখলে parent থেকে auto-detect করার চেষ্টা করবে।")]
    [SerializeField] private Transform movementRoot;

    [Tooltip("CharacterController থাকলে সেটি দিয়ে collision-aware movement হবে।")]
    [SerializeField] private CharacterController characterController;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 8f;
    [SerializeField] private float fastMoveSpeed = 18f;
    [SerializeField] private float verticalSpeed = 6f;
    [Tooltip("বড় হলে movement আরও smooth হবে, 0 = smoothing নেই")]
    [SerializeField] private float moveSmoothing = 10f;

    [Header("Mouse Look")]
    [SerializeField] private float mouseSensitivity = 0.15f;
    [SerializeField] private float maxLookAngle = 85f;

    [Header("Controls")]
    [SerializeField] private bool rightMouseToLook = true;

    [Header("Room limits")]
    [SerializeField] private bool clampToRoom = true;
    [SerializeField] private float roomHalfSize = 66f;
    [SerializeField] private float minHeight = 0.6f;
    [SerializeField] private float maxHeight = 34f;

    [Header("Auto framing")]
    [SerializeField] private float flyTime = 0.9f;

    private float yaw;
    private float pitch;

    private Vector3 smoothVelocity;
    private bool flying;
    private Vector3 flyPos;
    private Quaternion flyRot;
    private Vector3 flyVel;
    private float currentFlyTime = 0.9f;

    // Root-space target used when this script is on a child Camera.
    private Vector3 flyRootPos;
    private Quaternion flyRootRot;

    private Transform Root
    {
        get { return movementRoot != null ? movementRoot : transform; }
    }

    private bool UsesSeparateRoot
    {
        get { return Root != transform; }
    }

    private void Awake()
    {
        ResolveMovementRoot();
    }

    private void OnEnable()
    {
        SyncAngles();
    }

    private void Start()
    {
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    private void ResolveMovementRoot()
    {
        if (movementRoot == null)
        {
            // Best option: XR Origin normally has a CharacterController.
            CharacterController parentController =
                GetComponentInParent<CharacterController>();

            if (parentController != null)
            {
                movementRoot = parentController.transform;
                characterController = parentController;
            }
            else
            {
                // Find a clearly named XR Origin in the parent hierarchy.
                Transform p = transform.parent;
                while (p != null)
                {
                    string n = p.name.ToLowerInvariant();
                    if (n.Contains("xr origin") || n.Contains("xrorigin") ||
                        n.Contains("player root"))
                    {
                        movementRoot = p;
                        break;
                    }
                    p = p.parent;
                }

                // If this controller is attached to a child Camera, moving its
                // immediate parent is safer than moving only the tracked Camera.
                if (movementRoot == null && transform.parent != null)
                    movementRoot = transform.parent;
            }
        }

        if (characterController == null && movementRoot != null)
            characterController = movementRoot.GetComponent<CharacterController>();

        if (movementRoot == null)
            movementRoot = transform;

        if (movementRoot != transform)
            Debug.Log("[ImmersiveCameraController] Movement Root: " + movementRoot.name, this);
        else
            Debug.LogWarning(
                "[ImmersiveCameraController] Movement Root is this Transform. " +
                "If using XR, assign the XR Origin root in the Inspector.",
                this);
    }

    // DataAPIManager can call this for PC preview.
    public void ConfigureForVrPreview()
    {
        clampToRoom = false;
        moveSpeed *= 0.15f;
        fastMoveSpeed *= 0.15f;
        verticalSpeed *= 0.15f;
    }

    public void FlyTo(Vector3 pos, Quaternion rot)
    {
        FlyTo(pos, rot, flyTime);
    }

    public void FlyTo(Vector3 pos, Quaternion rot, float seconds)
    {
        currentFlyTime = Mathf.Max(0.1f, seconds);
        flyPos = pos;
        flyRot = rot;
        flyVel = Vector3.zero;
        smoothVelocity = Vector3.zero;

        if (UsesSeparateRoot)
        {
            // pos is the desired Camera world position. Move the XR Origin by
            // the same offset so headset tracking remains relative to the rig.
            flyRootPos = Root.position + (pos - transform.position);

            float yawDelta = Mathf.DeltaAngle(transform.eulerAngles.y, rot.eulerAngles.y);
            flyRootRot = Quaternion.AngleAxis(yawDelta, Vector3.up) * Root.rotation;
        }
        else
        {
            flyRootPos = pos;
            flyRootRot = rot;
        }

        flying = true;
    }

    public void SnapTo(Vector3 pos, Quaternion rot)
    {
        flying = false;
        flyVel = Vector3.zero;
        smoothVelocity = Vector3.zero;

        if (UsesSeparateRoot)
        {
            Root.position += pos - transform.position;

            float yawDelta = Mathf.DeltaAngle(transform.eulerAngles.y, rot.eulerAngles.y);
            Root.rotation = Quaternion.AngleAxis(yawDelta, Vector3.up) * Root.rotation;
        }
        else
        {
            transform.SetPositionAndRotation(pos, rot);
        }

        SyncAngles();
    }

    private void SyncAngles()
    {
        // A child Camera uses local angles because its parent XR Origin owns room movement.
        Vector3 euler = UsesSeparateRoot ? transform.localEulerAngles : transform.eulerAngles;
        yaw = euler.y;
        pitch = euler.x;

        if (pitch > 180f)
            pitch -= 360f;

        pitch = Mathf.Clamp(pitch, -maxLookAngle, maxLookAngle);
    }

    private void CancelFly()
    {
        if (!flying) return;
        flying = false;
        SyncAngles();
    }

    private void Update()
    {
        if (flying)
            UpdateFly();

        HandleKeyboardMovement();
        HandleMouseLook();
        HandleCursor();
        HandleZoom();

        if (clampToRoom)
            ClampToRoom();
    }

    private void UpdateFly()
    {
        float smooth = Mathf.Max(0.2f, currentFlyTime * 0.5f);

        if (UsesSeparateRoot)
        {
            Root.position = Vector3.SmoothDamp(
                Root.position, flyRootPos, ref flyVel, smooth);

            Root.rotation = Quaternion.Slerp(
                Root.rotation, flyRootRot,
                1f - Mathf.Exp(-(2.5f / smooth) * Time.deltaTime));

            if ((Root.position - flyRootPos).sqrMagnitude < 0.0025f &&
                Quaternion.Angle(Root.rotation, flyRootRot) < 0.5f)
            {
                Root.SetPositionAndRotation(flyRootPos, flyRootRot);
                flying = false;
                SyncAngles();
            }
        }
        else
        {
            transform.position = Vector3.SmoothDamp(
                transform.position, flyPos, ref flyVel, smooth);

            transform.rotation = Quaternion.Slerp(
                transform.rotation, flyRot,
                1f - Mathf.Exp(-(2.5f / smooth) * Time.deltaTime));

            if ((transform.position - flyPos).sqrMagnitude < 0.0025f &&
                Quaternion.Angle(transform.rotation, flyRot) < 0.5f)
            {
                transform.SetPositionAndRotation(flyPos, flyRot);
                flying = false;
                SyncAngles();
            }
        }
    }

    private void HandleKeyboardMovement()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        Vector2 input = Vector2.zero;

        if (keyboard.wKey.isPressed) input.y += 1f;
        if (keyboard.sKey.isPressed) input.y -= 1f;
        if (keyboard.dKey.isPressed) input.x += 1f;
        if (keyboard.aKey.isPressed) input.x -= 1f;

        input = Vector2.ClampMagnitude(input, 1f);

        float vertical = 0f;
        if (keyboard.eKey.isPressed || keyboard.pageUpKey.isPressed) vertical += 1f;
        if (keyboard.qKey.isPressed || keyboard.pageDownKey.isPressed) vertical -= 1f;

        bool anyInput = input.sqrMagnitude > 0f || Mathf.Abs(vertical) > 0f;
        if (anyInput)
            CancelFly();

        if (flying)
            return;

        float speed = (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed)
            ? fastMoveSpeed
            : moveSpeed;

        // Use the view direction for walking, but move the XR Origin / Player root.
        Vector3 forward = transform.forward;
        Vector3 right = transform.right;

        forward.y = 0f;
        right.y = 0f;

        if (forward.sqrMagnitude > 0.001f) forward.Normalize();
        if (right.sqrMagnitude > 0.001f) right.Normalize();

        Vector3 desired = (forward * input.y + right * input.x) * speed
                        + Vector3.up * (vertical * verticalSpeed);

        if (moveSmoothing > 0f)
            smoothVelocity = Vector3.Lerp(
                smoothVelocity, desired,
                1f - Mathf.Exp(-moveSmoothing * Time.deltaTime));
        else
            smoothVelocity = desired;

        Vector3 delta = smoothVelocity * Time.deltaTime;
        MoveRoot(delta);
    }

    private void MoveRoot(Vector3 delta)
    {
        if (characterController != null &&
            characterController.enabled &&
            characterController.transform == Root)
        {
            characterController.Move(delta);
        }
        else
        {
            Root.position += delta;
        }
    }

    private void HandleMouseLook()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        bool canLook = !rightMouseToLook || mouse.rightButton.isPressed;
        if (!canLook) return;

        Vector2 mouseDelta = mouse.delta.ReadValue();
        if (mouseDelta.sqrMagnitude < 0.001f) return;

        CancelFly();

        yaw += mouseDelta.x * mouseSensitivity;
        pitch -= mouseDelta.y * mouseSensitivity;
        pitch = Mathf.Clamp(pitch, -maxLookAngle, maxLookAngle);

        if (UsesSeparateRoot)
        {
            // Mouse-look rotates the view Camera only; XR Origin movement remains separate.
            transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);
        }
        else
        {
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }
    }

    private void HandleCursor()
    {
        Mouse mouse = Mouse.current;
        Keyboard keyboard = Keyboard.current;
        if (mouse == null) return;

        if (rightMouseToLook && mouse.rightButton.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (rightMouseToLook && mouse.rightButton.wasReleasedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void HandleZoom()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.01f)
        {
            CancelFly();
            MoveRoot(transform.forward * (scroll * 0.01f * moveSpeed));
        }
    }

    private void ClampToRoom()
    {
        Transform root = Root;
        Vector3 p = root.position;

        p.x = Mathf.Clamp(p.x, -roomHalfSize, roomHalfSize);
        p.z = Mathf.Clamp(p.z, -roomHalfSize, roomHalfSize);
        p.y = Mathf.Clamp(p.y, minHeight, maxHeight);

        root.position = p;
    }
}
