using UnityEngine;

// Somente VISUAL e testes. Nao altera Rigidbody, CharacterController, camera ou gameplay.
[DisallowMultipleComponent]
public sealed class Scooby3DMapPreview : MonoBehaviour
{
    public Animator animator;
    public Transform playerReference;
    public bool automaticIdleWalk = true;
    public bool showButtons = true;
    [Min(0.01f)] public float walkingThreshold = 0.09f;
    [Min(0f)] public float transitionTime = 0.12f;

    [HideInInspector] public bool hasIdle, hasWalk, hasBite, hasJump, hasCrouch, hasHang;
    [HideInInspector] public bool hasCrouchEnter, hasCrouchExit, hasHangEnter, hasHangExit;
    [HideInInspector] public float biteTime = .5f, jumpTime = .8f, crouchEnterTime = .35f;
    [HideInInspector] public float crouchExitTime = .35f, hangEnterTime = .5f, hangExitTime = .5f;

    private string current = "";
    private string queuedState = "";
    private float queuedAt;
    private Vector3 previousPosition;
    private bool havePreviousPosition;
    private float speed;
    private bool crouched, hanging;

    private void Awake()
    {
        if (!animator) animator = GetComponent<Animator>();
        if (!animator) animator = GetComponentInChildren<Animator>(true);
        if (animator) animator.applyRootMotion = false;
        if (!playerReference) playerReference = transform.parent != null ? transform.parent : transform;
    }

    private void Start()
    {
        if (playerReference) { previousPosition = playerReference.position; havePreviousPosition = true; }
        Change(hasIdle ? "Idle" : "Walk", true);
    }

    private void Update()
    {
        if (playerReference)
        {
            Vector3 next = playerReference.position;
            if (havePreviousPosition && Time.deltaTime > .0001f)
            {
                Vector3 difference = next - previousPosition;
                difference.y = 0f;
                speed = difference.magnitude / Time.deltaTime;
            }
            previousPosition = next;
            havePreviousPosition = true;
        }
        if (queuedState.Length > 0)
        {
            if (Time.time < queuedAt) return;
            string state = queuedState;
            queuedState = "";
            Change(state);
        }
        if (automaticIdleWalk && !crouched && !hanging && queuedState.Length == 0)
        {
            string desired = speed > walkingThreshold && hasWalk ? "Walk" : "Idle";
            if (desired == "Idle" && !hasIdle) desired = hasWalk ? "Walk" : "";
            Change(desired);
        }
    }

    private void Change(string state, bool immediate = false)
    {
        if (!animator || !animator.runtimeAnimatorController || string.IsNullOrEmpty(state)) return;
        if (current == state && !immediate) return;
        int hash = Animator.StringToHash("Base Layer." + state);
        if (!animator.HasState(0, hash)) return;
        if (immediate) animator.Play(hash, 0, 0f);
        else animator.CrossFadeInFixedTime(hash, transitionTime, 0, 0f);
        current = state;
    }

    private void Queue(string next, float delay)
    {
        queuedState = next;
        queuedAt = Time.time + Mathf.Max(.02f, delay);
    }

    public void Auto()
    {
        automaticIdleWalk = true;
        crouched = hanging = false;
        queuedState = "";
        Change(speed > walkingThreshold && hasWalk ? "Walk" : "Idle");
    }

    public void TestIdle() { automaticIdleWalk = false; crouched = hanging = false; queuedState = ""; Change("Idle"); }
    public void TestWalk() { automaticIdleWalk = false; crouched = hanging = false; queuedState = ""; Change("Walk"); }
    public void TestBite()
    {
        if (!hasBite) return;
        automaticIdleWalk = false; crouched = hanging = false; queuedState = "";
        Change("Bite"); Queue(hasIdle ? "Idle" : "Walk", biteTime);
    }
    public void TestJump()
    {
        if (!hasJump) return;
        automaticIdleWalk = false; crouched = hanging = false; queuedState = "";
        Change("Jump"); Queue(hasIdle ? "Idle" : "Walk", jumpTime);
    }
    public void ToggleCrouch()
    {
        if (!hasCrouch) return;
        if (crouched)
        {
            crouched = false; queuedState = "";
            if (hasCrouchExit) { Change("CrouchExit"); Queue(hasIdle ? "Idle" : "Walk", crouchExitTime); }
            else Change(hasIdle ? "Idle" : "Walk");
            return;
        }
        crouched = true; hanging = false; automaticIdleWalk = false; queuedState = "";
        if (hasCrouchEnter) { Change("CrouchEnter"); Queue("Crouch", crouchEnterTime); }
        else Change("Crouch");
    }
    public void ToggleHang()
    {
        if (!hasHang) return;
        if (hanging)
        {
            hanging = false; queuedState = "";
            if (hasHangExit) { Change("HangExit"); Queue(hasIdle ? "Idle" : "Walk", hangExitTime); }
            else Change(hasIdle ? "Idle" : "Walk");
            return;
        }
        hanging = true; crouched = false; automaticIdleWalk = false; queuedState = "";
        if (hasHangEnter) { Change("HangEnter"); Queue("Hang", hangEnterTime); }
        else Change("Hang");
    }

    private void OnGUI()
    {
        if (global::SausageRun3D.InGameV25.SRDebugUIVisibilityV254.HideAnimationTest) return; // V25.4: ocultar somente o HUD de teste

        if (!Application.isPlaying || !showButtons) return;
        GUILayout.BeginArea(new Rect(10, 10, 245, 254), "Scooby 3D | Teste de animacoes", GUI.skin.window);
        GUILayout.Label("Estado: " + current + "  |  " + speed.ToString("F2") + " m/s");
        GUILayout.BeginHorizontal();
        if (hasIdle && GUILayout.Button("Parado")) TestIdle();
        if (hasWalk && GUILayout.Button("Andar")) TestWalk();
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (hasBite && GUILayout.Button("Morder")) TestBite();
        if (hasJump && GUILayout.Button("Pular")) TestJump();
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (hasCrouch && GUILayout.Button(crouched ? "Levantar" : "Agachar")) ToggleCrouch();
        if (hasHang && GUILayout.Button(hanging ? "Soltar" : "Pendurar")) ToggleHang();
        GUILayout.EndHorizontal();
        if (GUILayout.Button("Auto | Parado / Andar")) Auto();
        GUILayout.Label("Somente visual. Sem alterar fisica.");
        GUILayout.EndArea();
    }
}
