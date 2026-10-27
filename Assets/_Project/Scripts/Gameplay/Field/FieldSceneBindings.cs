using UnityEngine;

namespace BeatCatch.Field
{
    public sealed class FieldSceneBindings : MonoBehaviour
    {
        [SerializeField] private MonsterSpawner spawner;
        [SerializeField] private Transform playerSpawn;
        public MonsterSpawner Spawner => spawner;
        public Transform PlayerSpawn => playerSpawn;
    }
}
