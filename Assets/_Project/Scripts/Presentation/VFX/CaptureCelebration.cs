using BeatCatch.Flow;
using BeatCatch.Rhythm;
using UnityEngine;

namespace BeatCatch.Presentation
{
    // A presentation listener; never awards captures or changes the monster instance.
    public sealed class CaptureCelebration : MonoBehaviour
    {
        [SerializeField] private FieldBattleFlow flow;
        [SerializeField] private RhythmJudgementController judgement;
        [SerializeField] private Material material;
        private ParticleSystem particles;
        private void OnEnable() { judgement.CaptureResolved += Resolved; }
        private void OnDisable()
        {
            if (judgement != null) judgement.CaptureResolved -= Resolved;
            if (particles != null) Destroy(particles.gameObject);
        }
        private void Resolved(CaptureResult result)
        {
            if (result.Status != CaptureStatus.Captured || flow.CurrentMonster == null || material == null) return;
            if (particles == null)
            {
                var go = new GameObject("CaptureStars");
                go.transform.SetParent(transform, false);
                particles = go.AddComponent<ParticleSystem>();
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = particles.main;
                main.playOnAwake = false; main.loop = false; main.duration = .6f;
                main.startLifetime = .65f; main.startSpeed = 2.4f; main.startSize = .09f;
                main.startColor = new Color(1, .83f, .28f); main.gravityModifier = .3f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var emission = particles.emission; emission.enabled = false;
                var shape = particles.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .4f;
                var renderer = go.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = material;
            }
            particles.transform.position = flow.CurrentMonster.transform.position + Vector3.up;
            particles.Emit(40);
        }
    }
}
