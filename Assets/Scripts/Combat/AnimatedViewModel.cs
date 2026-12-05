using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HomeAlone.Combat
{
    /// <summary>
    /// Drives a rigged first-person arms+weapon model from a single long clip, playing only the segment we need.
    /// Idle = first frame of the clip; reload = [0, reloadEnd] stretched to the requested duration.
    /// </summary>
    public class AnimatedViewModel : MonoBehaviour
    {
        public float idleTime = 0f;
        public float reloadEnd = 2.2f;

        PlayableGraph graph;
        AnimationClipPlayable pl;
        bool ready;
        bool playing;
        float t, length;

        public bool IsPlaying => playing;

        public void Init(AnimationClip clip)
        {
            var animator = GetComponentInChildren<Animator>();
            if (animator == null) animator = gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            graph = PlayableGraph.Create("ViewModel");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "out", animator);
            pl = AnimationClipPlayable.Create(graph, clip);
            output.SetSourcePlayable(pl);
            ready = true;
            Pose(idleTime);
            foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.updateWhenOffscreen = true;
        }

        void Pose(float time)
        {
            if (!ready) return;
            pl.SetTime(time);
            graph.Evaluate(0f);
        }

        public void PlayReload(float seconds)
        {
            if (!ready) return;
            playing = true;
            t = 0f;
            length = Mathf.Max(0.2f, seconds);
        }

        void LateUpdate()
        {
            if (!ready || !playing) return;
            t += Time.deltaTime / length;
            if (t >= 1f) { playing = false; Pose(idleTime); return; }
            Pose(Mathf.Lerp(0f, reloadEnd, t));
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
