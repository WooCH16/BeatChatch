using BeatCatch.Input;
using UnityEngine;

namespace BeatCatch.Field
{
    public sealed class FieldPlayerMovement : MonoBehaviour
    {
        [SerializeField] private GameInputReader input;
        [SerializeField] private CharacterController body;
        [SerializeField] private Transform view;
        [SerializeField] private float speed = 3.5f;
        private Vector2 move;
        private float vertical;
        public bool CanMove { get; set; }
        public Vector2 MoveInput => move;
        private void OnEnable() { input.MoveRequested += OnMove; }
        private void OnDisable() { if (input != null) input.MoveRequested -= OnMove; ClearInput(); }
        private void OnMove(Vector2 value) { move = value; }
        public void ClearInput() { move = Vector2.zero; vertical = 0; }
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            ClearInput();
            body.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            body.enabled = true;
        }
        private void Update()
        {
            if (!CanMove || input.Mode != InputMode.Field) { ClearInput(); return; }
            Vector3 forward = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(view.right, Vector3.up).normalized;
            Vector3 direction = Vector3.ClampMagnitude(forward * move.y + right * move.x, 1);
            if (direction.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(direction);
            vertical = body.isGrounded ? -2 : vertical - 20 * Time.deltaTime;
            body.Move((direction * speed + Vector3.up * vertical) * Time.deltaTime);
        }
    }
}
