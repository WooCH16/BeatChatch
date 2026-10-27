using BeatCatch.Field;
using BeatCatch.Flow;
using UnityEngine;

namespace BeatCatch.Presentation
{
    public sealed class PlayerVisualMotion : MonoBehaviour
    {
        [SerializeField] private FieldPlayerMovement movement;
        [SerializeField] private FieldBattleFlow flow;
        [SerializeField] private Animator animator;
        private Vector3 previousPosition;
        private static readonly int Walking = Animator.StringToHash("Walking");

        private void OnEnable() { previousPosition = movement.transform.position; }
        private void LateUpdate()
        {
            Vector3 delta = Vector3.ProjectOnPlane(movement.transform.position - previousPosition, Vector3.up);
            previousPosition = movement.transform.position;
            animator.speed = flow.IsPaused ? 0 : 1;
            animator.SetBool(Walking, movement.CanMove && delta.sqrMagnitude > .000001f);
        }
    }
}
