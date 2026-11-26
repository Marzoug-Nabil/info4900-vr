using UnityEngine;

namespace KOFTE.FishPack
{
    /// <summary>Slowly circles a target. Used by the demo scene only.</summary>
    [AddComponentMenu("KOFTE/Fish Pack/Demo Orbit Camera")]
    public class DemoOrbitCamera : MonoBehaviour
    {
        public Transform target;
        public float distance = 14f;
        public float height = 2f;
        [Tooltip("Degrees per second.")]
        public float orbitSpeed = 4f;
        public float startAngle = 0f;

        float _angle;

        void Start() { _angle = startAngle; Apply(); }

        void LateUpdate()
        {
            _angle += orbitSpeed * Time.deltaTime;
            Apply();
        }

        void Apply()
        {
            Vector3 c = target != null ? target.position : Vector3.zero;
            float r = _angle * Mathf.Deg2Rad;
            transform.position = c + new Vector3(Mathf.Sin(r) * distance, height, -Mathf.Cos(r) * distance);
            transform.LookAt(c);
        }
    }
}
