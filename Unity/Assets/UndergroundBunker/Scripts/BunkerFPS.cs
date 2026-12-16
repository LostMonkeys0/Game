using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Simple first-person controller: WASD / arrows move, mouse looks, Shift runs, Space jumps,
// W / S climbs ladders. Click to lock the mouse, Esc to free it. Works with the old and the new Input System.
[RequireComponent(typeof(CharacterController))]
public class BunkerFPS : MonoBehaviour
{
    public float walkSpeed = 3.2f, runSpeed = 5.5f, climbSpeed = 2.4f, jumpSpeed = 4.5f, gravity = 18f, mouseSensitivity = 0.12f;
    [HideInInspector] public int ladders;
    CharacterController cc; Transform cam; float pitch, vy; Vector3 spawn;

    void Start()
    {
        cc = GetComponent<CharacterController>(); cam = GetComponentInChildren<Camera>().transform; spawn = transform.position;
    }

    void Update()
    {
        ReadInput(out Vector2 move, out Vector2 look, out bool run, out bool jump, out bool click, out bool esc);
        if (click) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        if (esc) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            transform.Rotate(0, look.x * mouseSensitivity, 0);
            pitch = Mathf.Clamp(pitch - look.y * mouseSensitivity, -85, 85); cam.localEulerAngles = new Vector3(pitch, 0, 0);
        }
        Vector3 dir = transform.right * move.x + transform.forward * move.y;
        float speed = run ? runSpeed : walkSpeed;
        Vector3 vel = dir * speed;
        if (ladders > 0 && Mathf.Abs(move.y) > 0.1f) { vy = move.y * climbSpeed; vel = dir * 0.6f; }
        else
        {
            if (cc.isGrounded) { vy = -1f; if (jump) vy = jumpSpeed; }
            vy -= gravity * Time.deltaTime;
        }
        vel.y = vy;
        cc.Move(vel * Time.deltaTime);
        if (transform.position.y < -40) { cc.enabled = false; transform.position = spawn; cc.enabled = true; }
    }

    // used by traps: put the player somewhere else safely
    public void Teleport(Vector3 p) { cc.enabled = false; transform.position = p + Vector3.up * 0.1f; vy = 0; cc.enabled = true; }

    static void ReadInput(out Vector2 move, out Vector2 look, out bool run, out bool jump, out bool click, out bool esc)
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current; var m = Mouse.current;
        move = Vector2.zero; look = Vector2.zero; run = jump = click = esc = false;
        if (k != null)
        {
            move.x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
            move.y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0);
            run = k.leftShiftKey.isPressed; jump = k.spaceKey.wasPressedThisFrame; esc = k.escapeKey.wasPressedThisFrame;
        }
        if (m != null) { look = m.delta.ReadValue(); click = m.leftButton.wasPressedThisFrame; }
#else
        move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        look = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
        run = Input.GetKey(KeyCode.LeftShift); jump = Input.GetKeyDown(KeyCode.Space);
        click = Input.GetMouseButtonDown(0); esc = Input.GetKeyDown(KeyCode.Escape);
#endif
        if (move.sqrMagnitude > 1) move.Normalize();
    }
}
