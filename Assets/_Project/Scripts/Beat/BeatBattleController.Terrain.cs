using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeatCatch.Beat
{
    // The ground under the party and the monster, and the rocks and trees they walk around. The fight's rules stay in the
    // XZ plane (BeatTerrain does the geometry); only each body's height follows the ground.
    public sealed partial class BeatBattleController
    {
        // Written by BeatMeleeSetup (Set Up Colliders): the floor tiles, and the rocks and tree trunks.
        [SerializeField] private Collider[] groundColliders = Array.Empty<Collider>();
        [SerializeField] private CapsuleCollider[] obstacleColliders = Array.Empty<CapsuleCollider>();
        private const float GroundFollowMps = 3f;   // the step down into the path takes about a tenth of a second
        public const float PassageM = 1.7f;         // the widest companion needs about this much to get between two things
        private const float HeightCellM = 0.25f;    // the gauge's height grid: finer than the bank of the path is wide
        private List<BeatTerrain.Disc> obstacles = new();

        private void InitTerrain()
        {
            var found = new List<BeatTerrain.Disc>();
            foreach (var c in obstacleColliders)
            {
                Vector3 s = c.transform.lossyScale;
                found.Add(new BeatTerrain.Disc(c.transform.TransformPoint(c.center),
                    c.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z))));
            }
            obstacles = BeatTerrain.Merge(found, PassageM);
            // The attack gauge lies on the ground wherever it is, the sunken path included. The road is read now, once, so
            // laying the gauge costs no raycasts while the game runs.
            if (effects != null)
            {
                var field = new BeatHeightField(groundColliders, HeightCellM, 0.02f);
                field.Warm(roadMinX - 1f, roadMaxX + 1f, -roadHalfWidthM - 1f, roadHalfWidthM + 1f);
                effects.Ground = field.At;
            }
        }

        // One walking step: on the road, going round whatever is in the way.
        private Vector3 Walk(Vector3 from, Vector3 to, float bodyRadius) =>
            ClampToRoad(BeatTerrain.Step(from, ClampToRoad(to), bodyRadius, obstacles, roadHalfWidthM));

        // A place a body can stand: a spot inside an obstacle moves to its edge.
        private Vector3 Clear(Vector3 p, float bodyRadius) => BeatTerrain.PushOut(p, bodyRadius, obstacles, roadHalfWidthM);

        // Keeps a body out of the obstacles and moves its height toward the ground by at most `maxStep`.
        private void Settle(BeatCharacter body, float maxStep)
        {
            Vector3 p = Clear(body.transform.position, body.BodyRadiusM);
            if (body != monsterBody) p = ClampToRoad(p);   // a charge may carry the monster past the fence, as before
            p.y = Mathf.MoveTowards(p.y, BeatTerrain.Height(p, groundColliders, p.y), maxStep);
            body.transform.position = p;
        }

        private void SettleAll(float maxStep)
        {
            Settle(playerBody, maxStep);
            Settle(monsterBody, maxStep);
            foreach (var u in companions) Settle(u.Body, maxStep);
        }

        // The monster only moves to charge and to walk back; both bend round obstacles beside the lane they follow.
        private void TickMonster(double now)
        {
            Vector3 before = monsterT.position;
            bool onLane = monster.PassesThrough;
            monster.Tick(now, playerT.position, MonsterPrey());
            Vector3 after = monsterT.position;
            after.y = before.y;   // the charge is placed from where it started; the height is the ground's to set
            if (onLane || monster.PassesThrough)
            {
                after = BeatTerrain.Detour(after, monster.FanDir, monsterBody.BodyRadiusM, obstacles, roadHalfWidthM);
                // It dashes about half a metre a frame, over the edge of the path in a frame: walking height-following
                // would leave it up to 0.36 m off the ground, so the dash puts it on the ground where it is placed.
                after.y = BeatTerrain.Height(after, groundColliders, before.y);
            }
            monsterT.position = after;
        }
    }
}
