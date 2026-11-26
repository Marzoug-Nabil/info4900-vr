using System.Collections.Generic;
using UnityEngine;

namespace KOFTE.FishPack
{
    /// <summary>
    /// Lightweight schooling (boids) for the fish in this pack.
    ///
    /// Drop it on an empty GameObject, assign one or more fish prefabs and press Play.
    /// The fish swim inside a box (Area Size, centred on this object), stay together,
    /// keep their distance, optionally steer around colliders and flee from a threat
    /// (the player, a predator, a diver...). The swim animation speed follows the swim speed.
    ///
    /// Speeds and distances are given in BODY LENGTHS, so the same settings work for
    /// tiny reef fish and for big ones. Target Length sets the real size of spawned fish.
    ///
    /// No render-pipeline code: works in Built-in, URP and HDRP.
    /// Fish face +Z (all prefabs in this pack do).
    /// If Count is 0, the fish already placed as children of this object are used instead.
    /// </summary>
    [AddComponentMenu("KOFTE/Fish Pack/Fish School")]
    [DisallowMultipleComponent]
    public class FishSchool : MonoBehaviour
    {
        [Header("Spawn")]
        [Tooltip("Prefabs to spawn. Several prefabs = a mixed school; one prefab = a single-species school.")]
        public GameObject[] fishPrefabs;
        [Min(0)] public int count = 30;
        [Tooltip("Body length of each spawned fish in world units (metres). 0 = keep the prefab's own size.")]
        [Min(0f)] public float targetLength = 0.4f;
        [Tooltip("Random size variation, multiplied on top of Target Length.")]
        public Vector2 scaleRange = new Vector2(0.9f, 1.1f);
        public bool spawnOnStart = true;
        [Tooltip("Seed for spawn positions and per-fish variation. 0 = random every time.")]
        public int seed = 0;

        [Header("Area (world units, box centred on this object)")]
        public Vector3 areaSize = new Vector3(12f, 4f, 12f);
        [Tooltip("How hard fish turn back when they reach the edge of the box.")]
        public float boundsWeight = 3f;

        [Header("Movement (body lengths)")]
        [Tooltip("Cruise speed, body lengths per second.")]
        public float minSpeed = 1.0f;
        [Tooltip("Top speed, body lengths per second.")]
        public float maxSpeed = 2.2f;
        [Tooltip("Max steering acceleration, body lengths per second squared.")]
        public float maxSteer = 3f;
        [Tooltip("How quickly the body rotates to its velocity.")]
        public float turnSmoothing = 6f;
        [Tooltip("Max up/down pitch in degrees. Fish rarely swim vertically.")]
        [Range(0f, 89f)] public float maxPitch = 30f;

        [Header("Flocking (body lengths)")]
        public float neighbourRadius = 6f;
        public float separationRadius = 1.2f;
        public float alignmentWeight = 1.0f;
        public float cohesionWeight = 1.0f;
        public float separationWeight = 1.8f;
        [Tooltip("Random wandering so the school never looks frozen.")]
        public float wanderWeight = 0.25f;

        [Header("Goal (optional)")]
        [Tooltip("If set, the school is pulled towards this transform (feeding spot, bait ball, moving target...).")]
        public Transform goal;
        public float goalWeight = 0.6f;

        [Header("Obstacle avoidance (optional)")]
        public bool avoidObstacles = false;
        public LayerMask obstacleMask = ~0;
        [Tooltip("Look-ahead distance, body lengths.")]
        public float lookAhead = 3f;
        public float avoidWeight = 4f;

        [Header("Flee (optional)")]
        [Tooltip("Player, predator or diver. Fish inside Flee Radius swim away and speed up.")]
        public Transform threat;
        [Tooltip("World units (metres) - the threat's reach does not depend on fish size.")]
        public float fleeRadius = 2.5f;
        public float fleeWeight = 5f;
        public float fleeSpeedMultiplier = 1.8f;

        [Header("Animation")]
        [Tooltip("Scale Animator.speed with the swim speed.")]
        public bool syncAnimatorSpeed = true;
        [Tooltip("Animator speed when swimming at Min Speed.")]
        public float animatorSpeedAtMin = 0.8f;
        [Tooltip("Animator speed when swimming at Max Speed.")]
        public float animatorSpeedAtMax = 1.8f;

        struct Agent
        {
            public Transform t;
            public Animator anim;
            public Vector3 vel;       // world units / s
            public float length;      // body length, world units
            public float speedBias;   // per-fish personality: some are a bit faster
            public float wanderPhase;
        }

        readonly List<Agent> _agents = new List<Agent>();
        System.Random _rng;
        float _simTime;
        float _schoolLength = 1f;     // average body length; keeps neighbour tests symmetric

        /// <summary>Spawned (or adopted) fish, in spawn order.</summary>
        public IEnumerable<Transform> Fish
        {
            get { foreach (var a in _agents) if (a.t != null) yield return a.t; }
        }

        public int AgentCount => _agents.Count;

        /// <summary>Average body length of the school in world units.</summary>
        public float BodyLength => _schoolLength;

        void Start()
        {
            if (spawnOnStart && _agents.Count == 0) Spawn();
        }

        void Update()
        {
            Step(Time.deltaTime);
        }

        /// <summary>Spawns Count fish (or adopts existing children when Count is 0).</summary>
        public void Spawn()
        {
            Clear();
            _rng = seed != 0 ? new System.Random(seed) : new System.Random();

            if (count == 0)
            {
                foreach (Transform child in transform) Adopt(child);
                UpdateSchoolLength();
                return;
            }
            if (fishPrefabs == null || fishPrefabs.Length == 0)
            {
                Debug.LogWarning("[FishSchool] No fish prefabs assigned.", this);
                return;
            }

            for (int i = 0; i < count; i++)
            {
                var prefab = fishPrefabs[i % fishPrefabs.Length];
                if (prefab == null) continue;
                var pos = transform.TransformPoint(RandomInBox(0.8f));
                var go = Instantiate(prefab, pos, Quaternion.LookRotation(RandomDirectionFlat()), transform);
                go.name = prefab.name + "_" + i.ToString("00");

                float s = Mathf.Lerp(scaleRange.x, scaleRange.y, (float)_rng.NextDouble());
                if (targetLength > 0f)
                {
                    float native = MeasureLength(go.transform);
                    if (native > 1e-5f) s *= targetLength / native;
                }
                go.transform.localScale = prefab.transform.localScale * s;
                Adopt(go.transform);
            }
            UpdateSchoolLength();
        }

        /// <summary>Destroys spawned fish. Adopted children are only released, not destroyed.</summary>
        public void Clear()
        {
            if (count > 0)
            {
                foreach (var a in _agents)
                {
                    if (a.t == null) continue;
                    if (Application.isPlaying) Destroy(a.t.gameObject);
                    else DestroyImmediate(a.t.gameObject);
                }
            }
            _agents.Clear();
        }

        void Adopt(Transform t)
        {
            if (_rng == null) _rng = new System.Random();
            float len = Mathf.Max(MeasureLength(t), 1e-3f);
            var anim = t.GetComponentInChildren<Animator>();
            var a = new Agent
            {
                t = t,
                anim = anim,
                length = len,
                vel = t.forward * (minSpeed * len),
                speedBias = 0.85f + 0.3f * (float)_rng.NextDouble(),
                wanderPhase = (float)_rng.NextDouble() * 100f,
            };
            if (Application.isPlaying && anim != null && anim.runtimeAnimatorController != null && anim.isActiveAndEnabled)
            {
                // Desynchronise the swim cycles, otherwise the whole school wiggles in lockstep.
                anim.Play(0, 0, (float)_rng.NextDouble());
            }
            _agents.Add(a);
        }

        void UpdateSchoolLength()
        {
            float sum = 0f; int n = 0;
            foreach (var a in _agents) { if (a.t == null) continue; sum += a.length; n++; }
            _schoolLength = n > 0 ? sum / n : 1f;
        }

        /// <summary>Body length from the bind-pose mesh bounds (skinned bounds are padded).</summary>
        static float MeasureLength(Transform root)
        {
            float best = 0f;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                Mesh m = null;
                if (r is SkinnedMeshRenderer smr) m = smr.sharedMesh;
                else { var mf = r.GetComponent<MeshFilter>(); if (mf != null) m = mf.sharedMesh; }
                if (m == null) continue;
                Vector3 size = Vector3.Scale(m.bounds.size, r.transform.lossyScale);
                best = Mathf.Max(best, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
            }
            return best;
        }

        /// <summary>
        /// Advances the simulation by dt seconds. Called from Update; can also be called
        /// manually (e.g. to pre-warm the school or to drive it from your own loop).
        /// </summary>
        public void Step(float dt)
        {
            if (dt <= 0f || _agents.Count == 0) return;
            _simTime += dt;

            float L = _schoolLength;
            float nr2 = Sq(neighbourRadius * L);
            float sr = separationRadius * L, sr2 = sr * sr;
            Vector3 half = areaSize * 0.5f;
            Vector3 goalPos = goal != null ? goal.position : Vector3.zero;
            Vector3 threatPos = threat != null ? threat.position : Vector3.zero;
            float fleeR2 = fleeRadius * fleeRadius;

            for (int i = 0; i < _agents.Count; i++)
            {
                var a = _agents[i];
                if (a.t == null) continue;
                Vector3 p = a.t.position;
                float vMin = minSpeed * a.length, vMax = maxSpeed * a.length;

                // --- flocking (neighbours) ---
                Vector3 align = Vector3.zero, centre = Vector3.zero, separate = Vector3.zero;
                int n = 0;
                for (int j = 0; j < _agents.Count; j++)
                {
                    if (i == j) continue;
                    var b = _agents[j];
                    if (b.t == null) continue;
                    Vector3 d = b.t.position - p;
                    float d2 = d.sqrMagnitude;
                    if (d2 > nr2) continue;
                    align += b.vel;
                    centre += b.t.position;
                    n++;
                    if (d2 < sr2 && d2 > 1e-8f) separate -= d * (sr / d2);   // stronger when closer
                }

                // Steering terms are accelerations in world units/s^2; dividing distances by L
                // keeps the weights meaning the same thing at any fish size.
                Vector3 steer = Vector3.zero;
                if (n > 0)
                {
                    steer += (align / n - a.vel) * alignmentWeight;
                    steer += (centre / n - p) * (cohesionWeight / Mathf.Max(neighbourRadius, 0.01f));
                    steer += separate * (separationWeight * vMax / Mathf.Max(separationRadius * L, 1e-4f) * 0.25f);
                }

                // --- wander ---
                float w = _simTime * 0.35f + a.wanderPhase;
                Vector3 wander = new Vector3(Mathf.PerlinNoise(w, 0.3f) - 0.5f,
                                             (Mathf.PerlinNoise(0.7f, w) - 0.5f) * 0.4f,
                                             Mathf.PerlinNoise(w, 1.9f) - 0.5f);
                steer += wander * (wanderWeight * 4f * a.length);

                // --- stay inside the box ---
                Vector3 local = transform.InverseTransformPoint(p);
                Vector3 back = Vector3.zero;
                for (int k = 0; k < 3; k++)
                {
                    float soft = half[k] * 0.8f;
                    float over = Mathf.Abs(local[k]) - soft;
                    if (over > 0f) back[k] = -Mathf.Sign(local[k]) * over / Mathf.Max(half[k] - soft, 1e-3f);
                }
                steer += transform.TransformDirection(back) * (boundsWeight * vMax);

                // --- goal ---
                if (goal != null) steer += (goalPos - p).normalized * (goalWeight * vMax);

                // --- obstacles ---
                if (avoidObstacles && a.vel.sqrMagnitude > 1e-8f)
                {
                    Vector3 fwd = a.vel.normalized;
                    float reach = lookAhead * a.length;
                    if (Physics.SphereCast(p, a.length * 0.3f, fwd, out var hit, reach,
                                           obstacleMask, QueryTriggerInteraction.Ignore))
                    {
                        float urgency = 1f - hit.distance / reach;
                        Vector3 side = Vector3.ProjectOnPlane(hit.normal, fwd);
                        if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(fwd, Vector3.up);
                        steer += (side.normalized + hit.normal) * (avoidWeight * urgency * vMax);
                    }
                }

                // --- flee ---
                float speedMul = 1f;
                if (threat != null)
                {
                    Vector3 away = p - threatPos;
                    float d2 = away.sqrMagnitude;
                    if (d2 < fleeR2 && d2 > 1e-8f)
                    {
                        float urgency = 1f - Mathf.Sqrt(d2) / fleeRadius;
                        steer += away.normalized * (fleeWeight * urgency * vMax);
                        speedMul = Mathf.Lerp(1f, fleeSpeedMultiplier, urgency);
                    }
                }

                // --- integrate ---
                steer = Vector3.ClampMagnitude(steer, maxSteer * a.length * speedMul);
                Vector3 v = a.vel + steer * dt;

                // Limit pitch: real fish swim mostly level.
                float flat = new Vector2(v.x, v.z).magnitude;
                float maxY = Mathf.Tan(maxPitch * Mathf.Deg2Rad) * Mathf.Max(flat, 1e-5f);
                v.y = Mathf.Clamp(v.y, -maxY, maxY);

                float speed = Mathf.Clamp(v.magnitude, vMin * a.speedBias, vMax * a.speedBias * speedMul);
                v = (v.sqrMagnitude > 1e-10f ? v.normalized : a.t.forward) * speed;
                a.vel = v;

                a.t.position = p + v * dt;
                var target = Quaternion.LookRotation(v, Vector3.up);
                a.t.rotation = Quaternion.Slerp(a.t.rotation, target, 1f - Mathf.Exp(-turnSmoothing * dt));

                if (syncAnimatorSpeed && a.anim != null)
                {
                    float t01 = Mathf.InverseLerp(vMin, vMax, speed);
                    a.anim.speed = Mathf.LerpUnclamped(animatorSpeedAtMin, animatorSpeedAtMax, t01);
                }

                _agents[i] = a;
            }
        }

        static float Sq(float x) => x * x;

        Vector3 RandomInBox(float fill)
        {
            return new Vector3(((float)_rng.NextDouble() - 0.5f) * areaSize.x * fill,
                               ((float)_rng.NextDouble() - 0.5f) * areaSize.y * fill,
                               ((float)_rng.NextDouble() - 0.5f) * areaSize.z * fill);
        }

        Vector3 RandomDirectionFlat()
        {
            float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
            return new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
        }

        void OnValidate()
        {
            minSpeed = Mathf.Max(0.01f, minSpeed);
            maxSpeed = Mathf.Max(minSpeed, maxSpeed);
            neighbourRadius = Mathf.Max(0.01f, neighbourRadius);
            separationRadius = Mathf.Clamp(separationRadius, 0.01f, neighbourRadius);
            if (scaleRange.y < scaleRange.x) scaleRange.y = scaleRange.x;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
            Gizmos.DrawWireCube(Vector3.zero, areaSize);
            Gizmos.matrix = Matrix4x4.identity;
            if (threat != null)
            {
                Gizmos.color = new Color(1f, 0.35f, 0.25f, 0.8f);
                Gizmos.DrawWireSphere(threat.position, fleeRadius);
            }
            if (goal != null)
            {
                Gizmos.color = new Color(0.4f, 1f, 0.4f, 0.8f);
                Gizmos.DrawLine(transform.position, goal.position);
            }
        }
    }
}
