using UnityEngine;

namespace KOFTE.FishPack
{
    /// <summary>
    /// Moves this transform to the centre of a FishSchool every frame.
    /// Use it as the Goal of a predator school so the predator chases the prey,
    /// or as a camera look-at target.
    /// </summary>
    [AddComponentMenu("KOFTE/Fish Pack/School Centroid Target")]
    public class SchoolCentroidTarget : MonoBehaviour
    {
        public FishSchool school;
        [Tooltip("Follow smoothing. 0 = snap.")]
        public float smoothing = 2f;

        void LateUpdate()
        {
            if (school == null || school.AgentCount == 0) return;
            Vector3 sum = Vector3.zero; int n = 0;
            foreach (var f in school.Fish) { sum += f.position; n++; }
            if (n == 0) return;
            Vector3 c = sum / n;
            transform.position = smoothing <= 0f
                ? c
                : Vector3.Lerp(transform.position, c, 1f - Mathf.Exp(-smoothing * Time.deltaTime));
        }
    }
}
