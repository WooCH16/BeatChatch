using UnityEngine;

namespace BeatCatch.Flow
{
    public sealed class BattleSceneBindings : MonoBehaviour
    {
        [SerializeField] private Transform playerAnchor;
        [SerializeField] private Transform monsterAnchor;
        [SerializeField] private Transform cameraPose;
        public Transform PlayerAnchor => playerAnchor;
        public Transform MonsterAnchor => monsterAnchor;
        public Transform CameraPose => cameraPose;
    }
}
