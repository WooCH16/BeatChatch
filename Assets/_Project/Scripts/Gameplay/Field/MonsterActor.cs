using BeatCatch.Data;
using BeatCatch.Presentation;
using UnityEngine;

namespace BeatCatch.Field
{
    public sealed class MonsterActor : MonoBehaviour
    {
        [SerializeField] private CharacterController body;
        [SerializeField] private Renderer visualRenderer;
        [SerializeField] private bool useDefinitionColor = true;
        [SerializeField] private MonsterMotion motion;
        public MonsterInstance Instance { get; private set; }
        public MonsterDefinition Definition => Instance.Definition;
        public MonsterMotion Motion => motion;
        public bool FieldActive { get; private set; }
        private Vector3 destination;
        private float nextWander, vertical;
        public void Initialize(MonsterInstance instance)
        {
            if (Instance != null) throw new System.InvalidOperationException("Actor already initialized.");
            Instance = instance ?? throw new System.ArgumentNullException(nameof(instance));
            if (useDefinitionColor)
            {
                var properties = new MaterialPropertyBlock();
                properties.SetColor("_BaseColor", Definition.Color);
                visualRenderer.SetPropertyBlock(properties);
            }
            destination = transform.position;
            nextWander = Time.time + 2;
            SetFieldActive(true);
        }
        public void SetFieldActive(bool value)
        {
            FieldActive = value && Instance != null && Instance.State == MonsterState.Field;
            motion.SetPaused(!value);
            if (FieldActive) motion.SetBattleActive(false);
        }
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            body.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            body.enabled = true;
            vertical = 0;
        }
        private void Update()
        {
            if (!FieldActive) return;
            if (Time.time >= nextWander)
            {
                Vector2 offset = Random.insideUnitCircle * 1.5f;
                destination = Instance.SpawnPosition + new Vector3(offset.x, 0, offset.y);
                nextWander = Time.time + Random.Range(2f, 4f);
            }
            Vector3 direction = Vector3.ProjectOnPlane(destination - transform.position, Vector3.up);
            if (direction.magnitude > .12f)
            {
                direction = direction.normalized;
                transform.rotation = Quaternion.LookRotation(direction);
            }
            else direction = Vector3.zero;
            vertical = body.isGrounded ? -2 : vertical - 20 * Time.deltaTime;
            body.Move((direction * .65f + Vector3.up * vertical) * Time.deltaTime);
        }
    }
}
