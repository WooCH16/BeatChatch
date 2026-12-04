using System;
using UnityEngine;

namespace BeatCatch.Beat
{
    // The ground under the party and the monster, and where they may stand on it. The fight's rules stay in the XZ plane
    // (BeatWalkGrid says where a body of a given size fits); only each body's height follows the ground.
    public sealed partial class BeatBattleController
    {
        // Written by BeatMeleeSetup (Build Island): the ground (the terrain and the bridge deck), and the colliders that
        // block the way (trunks, rocks, ruins, the camp, ore, the giant tree).
        [SerializeField] private Collider[] groundColliders = Array.Empty<Collider>();
        [SerializeField] private Collider[] blockerColliders = Array.Empty<Collider>();
        private const float GroundFollowMps = 3f;   // the step down into the path takes about a tenth of a second
        private const float HeightCellM = 0.25f;    // the gauge's height grid: finer than the bank of the path is wide
        private const float FightAreaM = 15f;       // the ground read for the gauge round each fight site, either side

        // Where a body of any size can stand on the island; baked from the colliders when the game starts.
        public BeatWalkGrid WalkGrid { get; private set; }
        private BeatHeightField heightField;

        private void InitTerrain()
        {
            WalkGrid = BeatIslandGrid.Bake(groundColliders, blockerColliders, playerStart);
            // The attack gauge lies on the ground wherever it is. The ground round a fight is read when the fight is set up
            // (WarmAround), so laying the gauge costs no raycasts while the game runs.
            heightField = new BeatHeightField(groundColliders, HeightCellM, 0.02f);
            if (effects != null) effects.Ground = heightField.At;
        }

        // Reads the ground round `center` now, for the gauge of the fight that is about to happen there.
        private void WarmAround(Vector3 center) =>
            heightField.Warm(center.x - FightAreaM, center.x + FightAreaM, center.z - FightAreaM, center.z + FightAreaM);

        // One walking step: wherever the body fits, sliding along what is in the way.
        private Vector3 Walk(Vector3 from, Vector3 to, float bodyRadius) => WalkGrid.Step(from, to, bodyRadius);

        // A place a body can stand: a spot where it does not fit moves to the nearest one where it does.
        private Vector3 Clear(Vector3 p, float bodyRadius) => WalkGrid.PushOut(p, bodyRadius);

        // Keeps a body where it fits and moves its height toward the ground by at most `maxStep`.
        private void Settle(BeatCharacter body, float maxStep)
        {
            Vector3 p = Clear(body.transform.position, body.BodyRadiusM);
            p.y = Mathf.MoveTowards(p.y, BeatTerrain.Height(p, groundColliders, p.y), maxStep);
            body.transform.position = p;
        }

        private void SettleAll(float maxStep)
        {
            Settle(playerBody, maxStep);
            Settle(monsterBody, maxStep);
            foreach (var u in companions) Settle(u.Body, maxStep);
        }

        // The monster moves to charge, and to walk to a player who has moved off once no companion stands. A charge is cut
        // short where its body would stop fitting (BeatMonster asks the grid); a walking step slides along what is in the way.
        private void TickMonster(double now)
        {
            Vector3 before = monsterT.position;
            bool onLane = monster.PassesThrough;
            Vector3 prey = MonsterPrey();
            monster.ChasesPlayer = standingUnits.Count == 0;
            monster.Tick(now, playerT.position, prey);
            Vector3 after = monsterT.position;
            if (!onLane && !monster.PassesThrough)
            {
                bool walked = monster.Chasing;
                float meant = Vector3.Distance(BeatMonster.Flat(before), BeatMonster.Flat(after));
                after = Walk(before, after, monsterBody.BodyRadiusM);
                if (walked) monster.NoteChaseStep(meant, Vector3.Distance(BeatMonster.Flat(before), BeatMonster.Flat(after)));   // blocked for long: it gives up walking
            }
            after.y = before.y;   // the charge is placed from where it started; the height is the ground's to set
            // It dashes about half a metre a frame, over a slope in a frame: walking height-following would leave it up to
            // 0.36 m off the ground, so the dash puts it on the ground where it is placed.
            if (onLane || monster.PassesThrough) after.y = BeatTerrain.Height(after, groundColliders, before.y);
            monsterT.position = after;
        }
    }
}
