using UnityEngine;

/// <summary>
/// 2D Platformer Character Controller.
/// Uses an Animator component but ALL clip transitions are driven entirely
/// by this script via Animator.Play() — no Mecanim transition arrows needed.
///
/// Setup checklist:
///   1. Add a Rigidbody2D, Animator, and Collider2D component to this GameObject.
///   2. Assign the Animator Controller that contains one state per clip
///      (Idle, Run, Jump_Launch, Jump_Airborne, Jump_Landing, TakeDamage,
///      SpecialAttack) with NO transitions between them.
///   3. Make sure your ground/platform objects are on the layer set in Ground Layer.
///   4. Ground/platform objects must have Collider2D components.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Animator))]
public class PlayerPlatformerController2D : MonoBehaviour
{
    // -----------------------------------------------------------------------
    //  Movement
    // -----------------------------------------------------------------------
    [Header("Movement Settings")]
    [Tooltip("Horizontal movement speed in units/second.")]
    public float moveSpeed = 5f;

    [Tooltip("Vertical force applied when the player jumps.")]
    public float jumpForce = 12f;

    [Tooltip("Extra downward gravity multiplier while falling (makes jumps feel snappier).")]
    public float fallGravityMultiplier = 2.5f;

    // -----------------------------------------------------------------------
    //  Input Keys  (all reassignable in the Inspector)
    // -----------------------------------------------------------------------
    [Header("Input Keys")]
    public KeyCode moveLeftKey    = KeyCode.LeftArrow;
    public KeyCode moveRightKey   = KeyCode.RightArrow;
    public KeyCode jumpKey        = KeyCode.Space;
    public KeyCode specialActionKey = KeyCode.Z;

    // -----------------------------------------------------------------------
    //  Ground Detection
    // -----------------------------------------------------------------------
    [Header("Ground Detection")]
    [Tooltip("Layer(s) that count as ground.")]
    public LayerMask groundLayer;

    // -----------------------------------------------------------------------
    //  Animator State Names  (must match the state names in the Controller)
    // -----------------------------------------------------------------------
    [Header("Animator State Names")]
    [Tooltip("Name of the Idle state in the Animator Controller.")]
    public string idleStateName        = "Idle";

    [Tooltip("Name of the Run state in the Animator Controller.")]
    public string runStateName         = "Run";

    [Tooltip("Name of the Jump Launch state in the Animator Controller.")]
    public string jumpLaunchStateName  = "Jump_Launch";

    [Tooltip("Name of the Jump Airborne state in the Animator Controller.")]
    public string jumpAirborneStateName = "Jump_Airborne";

    [Tooltip("Name of the Jump Landing state in the Animator Controller.")]
    public string jumpLandingStateName = "Jump_Landing";

    [Tooltip("Name of the Take Damage state in the Animator Controller.")]
    public string takeDamageStateName  = "TakeDamage";

    [Tooltip("Name of the Special Attack state in the Animator Controller.")]
    public string specialActionStateName = "SpecialAttack";

    [Header("Animation Settings")]
    [Tooltip("Crossfade blend time between animation clips (seconds). Set to 0 for instant cuts.")]
    public float crossFadeTime = 0.05f;

    [Header("Debug")]
    [Tooltip("Prints the state name to the Console every time a new animation plays.")]
    public bool debugLogAnimations = true;

    // -----------------------------------------------------------------------
    //  Private state
    // -----------------------------------------------------------------------

    private enum PlayerState
    {
        Idle,
        Running,
        JumpLaunch,
        Airborne,
        Landing,
        TakingDamage,
        SpecialAction
    }

    private PlayerState currentState;
    private Rigidbody2D rb;
    private Animator    animator;
    private bool        isGrounded;
    private int         groundContactCount; // how many ground colliders we're touching

    // -----------------------------------------------------------------------
    //  Unity lifecycle
    // -----------------------------------------------------------------------

    void Awake()
    {
        rb       = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
    }

    void Start()
    {
        ChangeState(PlayerState.Idle);
    }

    void Update()
    {
        UpdateGroundedState();
        HandleStateTransitions();
        HandleMovement();
        HandleFacing();
        HandleFallGravity(); 
    }

    // -----------------------------------------------------------------------
    //  Ground detection via collision callbacks
    // -----------------------------------------------------------------------

    void OnCollisionEnter2D(Collision2D collision)
    {
        // Check if this collider is on a ground layer
        if (((1 << collision.gameObject.layer) & groundLayer) != 0)
        {
            // Check if any contact point is below the character (ground contact)
            foreach (ContactPoint2D contact in collision.contacts)
            {
                // If the contact normal is pointing upward (we're standing on top)
                if (contact.normal.y > 0.5f)
                {
                    groundContactCount++;
                    return; // Only count once per collision
                }
            }
        }
    }

    void OnCollisionExit2D(Collision2D collision)
    {
        // Check if this was a ground collision
        if (((1 << collision.gameObject.layer) & groundLayer) != 0)
        {
            groundContactCount--;
            if (groundContactCount < 0) groundContactCount = 0; // Safety clamp
        }
    }

    void UpdateGroundedState()
    {
        bool wasGrounded = isGrounded;
        isGrounded = groundContactCount > 0;

        if (debugLogAnimations && wasGrounded != isGrounded)
            Debug.Log($"[Ground] isGrounded changed: {wasGrounded} → {isGrounded} (contacts: {groundContactCount})", this);
    }

    // -----------------------------------------------------------------------
    //  State machine — ALL transition logic lives here, not in Mecanim
    // -----------------------------------------------------------------------

    void HandleStateTransitions()
    {
        // ----- States that must finish before anything else can interrupt -----

        // Damage: wait for clip to end, then return to ground state
        if (currentState == PlayerState.TakingDamage)
        {
            if (IsCurrentAnimationDone())
                TransitionToGroundedState();
            return;
        }

        // Landing: wait for clip to end, then return to ground state
        if (currentState == PlayerState.Landing)
        {
            if (IsCurrentAnimationDone())
                TransitionToGroundedState();
            return;
        }

        // Jump launch: wait for clip to end, then float into Airborne
        if (currentState == PlayerState.JumpLaunch)
        {
            if (IsCurrentAnimationDone())
                ChangeState(PlayerState.Airborne);
            return;
        }

        // Special action: wait for clip to end, then return to ground state
        if (currentState == PlayerState.SpecialAction)
        {
            if (IsCurrentAnimationDone())
                TransitionToGroundedState();
            return;
        }

        // ----- Landing detection (Airborne → Landing) -----
        // Landing triggers when we detect actual collision contact with the ground layer.
        if (currentState == PlayerState.Airborne)
        {
            if (isGrounded)
                ChangeState(PlayerState.Landing);
            return;
        }

        // ----- Fell off a ledge without jumping -----
        if (!isGrounded &&
            currentState != PlayerState.Airborne &&
            currentState != PlayerState.JumpLaunch)
        {
            ChangeState(PlayerState.Airborne);
            return;
        }

        // ----- Ground-based inputs -----
        if (isGrounded)
        {
            // Jump
            if (Input.GetKeyDown(jumpKey))
            {
                rb.velocity = new Vector2(rb.velocity.x, jumpForce);
                ChangeState(PlayerState.JumpLaunch);
                return;
            }

            // Special action
            if (Input.GetKeyDown(specialActionKey))
            {
                ChangeState(PlayerState.SpecialAction);
                return;
            }

            // Idle / Run
            float h = GetHorizontalInput();
            PlayerState targetState = (h != 0f) ? PlayerState.Running : PlayerState.Idle;
            if (currentState != targetState)
                ChangeState(targetState);
        }
    }

    // -----------------------------------------------------------------------
    //  Movement & physics
    // -----------------------------------------------------------------------

    void HandleMovement()
    {
        bool lockMovement = currentState == PlayerState.Landing   ||
                            currentState == PlayerState.TakingDamage ||
                            currentState == PlayerState.SpecialAction;

        float h = lockMovement ? 0f : GetHorizontalInput();
        rb.velocity = new Vector2(h * moveSpeed, rb.velocity.y);
    }

    void HandleFacing()
    {
        if (Input.GetKey(moveRightKey))
            transform.localScale = new Vector3( Mathf.Abs(transform.localScale.x),
                                                transform.localScale.y,
                                                transform.localScale.z);
        else if (Input.GetKey(moveLeftKey))
            transform.localScale = new Vector3(-Mathf.Abs(transform.localScale.x),
                                                transform.localScale.y,
                                                transform.localScale.z);
    }

    void HandleFallGravity()
    {
        if (!isGrounded && rb.velocity.y < 0f)
            rb.velocity += Vector2.up * Physics2D.gravity.y * (fallGravityMultiplier - 1f) * Time.deltaTime;
    }

    float GetHorizontalInput()
    {
        if (Input.GetKey(moveRightKey)) return  1f;
        if (Input.GetKey(moveLeftKey))  return -1f;
        return 0f;
    }

    // -----------------------------------------------------------------------
    //  Animation helpers — drives Animator.Play() / CrossFade() directly
    // -----------------------------------------------------------------------

    void ChangeState(PlayerState newState)
    {
        currentState = newState;
        switch (newState)
        {
            case PlayerState.Idle:          PlayState(idleStateName);          break;
            case PlayerState.Running:       PlayState(runStateName);           break;
            case PlayerState.JumpLaunch:    PlayState(jumpLaunchStateName);    break;
            case PlayerState.Airborne:      PlayState(jumpAirborneStateName);  break;
            case PlayerState.Landing:       PlayState(jumpLandingStateName);   break;
            case PlayerState.TakingDamage:  PlayState(takeDamageStateName);    break;
            case PlayerState.SpecialAction: PlayState(specialActionStateName); break;
        }
    }

    void PlayState(string stateName)
    {
        if (string.IsNullOrEmpty(stateName)) return;

        if (debugLogAnimations)
            Debug.Log($"[Anim] Playing '{stateName}' | state: {currentState}", this);

        if (crossFadeTime > 0f)
            animator.CrossFade(stateName, crossFadeTime, 0, 0f);
        else
            animator.Play(stateName, 0, 0f);
    }

    /// <summary>
    /// Returns true when the current Animator state has finished playing
    /// (normalizedTime >= 1) and is not looping. Used for one-shot clips
    /// like Jump_Launch, Jump_Landing, TakeDamage, SpecialAttack.
    /// </summary>
    bool IsCurrentAnimationDone()
    {
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        return !info.loop && info.normalizedTime >= 1f;
    }

    /// <summary>Determines Idle or Running based on current input and enters that state.</summary>
    void TransitionToGroundedState()
    {
        ChangeState(GetHorizontalInput() != 0f ? PlayerState.Running : PlayerState.Idle);
    }

    // -----------------------------------------------------------------------
    //  Public API — call from external hit/damage systems
    // -----------------------------------------------------------------------

    /// <summary>
    /// Trigger the damage animation and state. Call this from a hitbox or
    /// damage manager when the player is struck.
    /// </summary>
    public void OnTakeDamage()
    {
        if (currentState == PlayerState.TakingDamage) return;
        ChangeState(PlayerState.TakingDamage);
    }

    // -----------------------------------------------------------------------
    //  Editor helpers
    // -----------------------------------------------------------------------

    void OnGUI()
    {
        if (!debugLogAnimations) return;
        GUILayout.BeginArea(new Rect(10, 10, 300, 120));
        GUILayout.Label($"State: {currentState}");
        GUILayout.Label($"isGrounded: {isGrounded}");
        GUILayout.Label($"velocity.y: {(rb != null ? rb.velocity.y.ToString("F2") : "?")}");
        GUILayout.EndArea();
    }
}
