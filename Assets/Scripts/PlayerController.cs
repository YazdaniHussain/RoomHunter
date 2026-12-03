using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// WASD / arrow-key movement with a CharacterController.
/// Turns to face the move direction and feeds "Speed" to the Animator.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public float runSpeed = 4.5f;
    public float turnSpeed = 720f;           // degrees per second
    public float gravity = -20f;
    [Range(0.1f, 1f)] public float trapSlowMultiplier = 0.4f;

    public bool ControlEnabled { get; set; } = true;
    public bool IsSlowed => slowTimer > 0f;
    public float CurrentSpeed { get; private set; }

    private CharacterController controller;
    private Animator animator;
    private bool hasSpeedParam;
    private float verticalVelocity;
    private float slowTimer;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    public void SetAnimator(Animator a)
    {
        animator = a;
        hasSpeedParam = AnimatorUtil.HasParameter(a, "Speed");
    }

    /// <summary>Called by GameManager when the player walks into a trap room.</summary>
    public void ApplySlow(float seconds)
    {
        slowTimer = Mathf.Max(slowTimer, seconds);
    }

    private void Update()
    {
        // 1) Read input -> direction on the floor (camera looks north, so W = +Z)
        Vector2 input = ControlEnabled ? ReadMoveInput() : Vector2.zero;
        Vector3 direction = new Vector3(input.x, 0f, input.y);
        if (direction.sqrMagnitude > 1f) direction.Normalize(); // no faster diagonals

        // 2) Speed, reduced while a trap is active
        if (slowTimer > 0f) slowTimer -= Time.deltaTime;
        float speed = runSpeed * (IsSlowed ? trapSlowMultiplier : 1f);

        // 3) Gravity keeps us on the floor
        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = direction * speed;
        velocity.y = verticalVelocity;
        controller.Move(velocity * Time.deltaTime); // collides with walls automatically

        // 4) Face the way we are moving
        if (direction.sqrMagnitude > 0.001f)
        {
            Quaternion target = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
        }

        // 5) Animation: Speed > 0.1 -> run, else idle
        CurrentSpeed = direction.magnitude * speed;
        if (animator != null)
        {
            if (hasSpeedParam) animator.SetFloat("Speed", CurrentSpeed, 0.1f, Time.deltaTime);
            animator.speed = IsSlowed ? 0.6f : 1f; // sluggish legs while trapped
        }
    }

    /// <summary>Keyboard on laptops, on-screen joystick on phones - whichever is pushed harder.</summary>
    private static Vector2 ReadMoveInput()
    {
        Vector2 keys = ReadKeyboard();
        Vector2 touch = TouchJoystick.Value;
        return touch.sqrMagnitude > keys.sqrMagnitude ? touch : keys;
    }

    /// <summary>Works with the new Input System AND the old Input Manager.</summary>
    private static Vector2 ReadKeyboard()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb == null) return Vector2.zero;
        float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
                - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
        float y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
                - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
        return new Vector2(x, y);
#else
        return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
    }
}

/// <summary>Avoids warnings when an Animator is missing a parameter.</summary>
public static class AnimatorUtil
{
    public static bool HasParameter(Animator animator, string name)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return false;
        foreach (AnimatorControllerParameter p in animator.parameters)
            if (p.name == name) return true;
        return false;
    }
}
