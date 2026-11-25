using UnityEngine;

namespace NaughtyWaterBuoyancy
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter))]
    public class WaterWaves : MonoBehaviour
    {
        public enum WaveMode
        {
            [Tooltip("Recommended: 100% GPU vertex displacement + analytical O(1) CPU buoyancy. Zero CPU vertex processing, unlimited scale.")]
            GpuGerstnerWaves = 0,

            [Tooltip("Legacy: CPU updates mesh vertices every frame. High CPU cost on large grids.")]
            CpuLegacyMeshWaves = 1
        }

        [Header("Wave Simulation Mode")]
        [SerializeField]
        private WaveMode mode = WaveMode.GpuGerstnerWaves;

        [Header("Global Wave Multipliers")]
        [SerializeField] [Range(0f, 3f)]
        private float heightMultiplier = 1f;

        [SerializeField] [Range(0f, 3f)]
        private float speed = 1f;

        [Header("Gerstner Waves (dirX, dirZ, steepness, wavelength)")]
        [Tooltip("Primary ocean swell: direction X, direction Z, steepness (0-0.5), wavelength in meters")]
        [SerializeField]
        private Vector4 waveA = new Vector4(1f, 0.2f, 0.20f, 40f);

        [Tooltip("Secondary cross swell")]
        [SerializeField]
        private Vector4 waveB = new Vector4(0.7f, 0.7f, 0.15f, 22f);

        [Tooltip("Medium wind waves")]
        [SerializeField]
        private Vector4 waveC = new Vector4(-0.3f, 0.9f, 0.15f, 12f);

        [Tooltip("Surface chop")]
        [SerializeField]
        private Vector4 waveD = new Vector4(-0.6f, -0.6f, 0.10f, 6f);

        [Header("Legacy CPU Mode Settings (Only used if mode == CpuLegacyMeshWaves)")]
        [SerializeField] private float legacySpeed = 1f;
        [SerializeField] private float legacyHeight = 0.2f;
        [SerializeField] private float legacyNoiseWalk = 0.5f;
        [SerializeField] private float legacyNoiseStrength = 0.1f;

        private Mesh mesh;
        private Vector3[] baseVertices;
        private Vector3[] vertices;
        private Renderer waterRenderer;

        public WaveMode CurrentMode => mode;
        public float HeightMultiplier => heightMultiplier;
        public float SpeedMultiplier => speed;

        public Vector4 WaveA => waveA;
        public Vector4 WaveB => waveB;
        public Vector4 WaveC => waveC;
        public Vector4 WaveD => waveD;

        protected virtual void Awake()
        {
            this.waterRenderer = this.GetComponent<Renderer>();
            this.InitMesh();
            this.SyncMaterialParameters();
        }

        protected virtual void Start()
        {
            this.ResizeBoxCollider();
            this.SyncMaterialParameters();
        }

        protected virtual void OnValidate()
        {
            this.SyncMaterialParameters();
            this.ResizeBoxCollider();
        }

        protected virtual void Update()
        {
            if (this.mode == WaveMode.GpuGerstnerWaves)
            {
                // In GPU mode, vertices are displaced directly by the vertex shader on the GPU!
                // Zero CPU vertex loops, zero CPU-GPU bandwidth!
                return;
            }

            // Legacy CPU calculation
            if (this.baseVertices != null && this.vertices != null)
            {
                for (var i = 0; i < this.vertices.Length; i++)
                {
                    var vertex = this.baseVertices[i];
                    vertex.y += Mathf.Sin(Time.time * this.legacySpeed + this.baseVertices[i].x + this.baseVertices[i].y + this.baseVertices[i].z) *
                                (this.legacyHeight / this.transform.localScale.y);
                    vertex.y += Mathf.PerlinNoise(this.baseVertices[i].x + this.legacyNoiseWalk, this.baseVertices[i].y) * this.legacyNoiseStrength;
                    this.vertices[i] = vertex;
                }

                this.mesh.vertices = this.vertices;
                this.mesh.RecalculateNormals();
            }
        }

        public void SyncMaterialParameters()
        {
            if (this.waterRenderer == null)
            {
                this.waterRenderer = this.GetComponent<Renderer>();
            }

            if (this.waterRenderer != null)
            {
                Material mat = Application.isPlaying ? this.waterRenderer.material : this.waterRenderer.sharedMaterial;
                if (mat != null)
                {
                    if (this.mode == WaveMode.GpuGerstnerWaves)
                    {
                        mat.SetFloat("_EnableGerstnerWaves", 1f);
                        mat.EnableKeyword("_ENABLE_GERSTNER_WAVES");
                    }
                    else
                    {
                        mat.SetFloat("_EnableGerstnerWaves", 0f);
                        mat.DisableKeyword("_ENABLE_GERSTNER_WAVES");
                    }

                    mat.SetVector("_GerstnerWaveA", this.waveA);
                    mat.SetVector("_GerstnerWaveB", this.waveB);
                    mat.SetVector("_GerstnerWaveC", this.waveC);
                    mat.SetVector("_GerstnerWaveD", this.waveD);
                    mat.SetFloat("_WaveHeightMultiplier", this.heightMultiplier);
                    mat.SetFloat("_WaveSpeedMultiplier", this.speed);
                }
            }
        }

        // =====================================================================
        // Analytical Gerstner Wave Calculations (Shared between CPU Buoyancy & GPU)
        // =====================================================================

        public static void EvaluateGerstnerWave(Vector4 wave, float worldX, float worldZ, float time, float heightMult, ref Vector3 disp, ref Vector3 normal)
        {
            float dirLen = Mathf.Sqrt(wave.x * wave.x + wave.y * wave.y);
            float dirX = dirLen > 0.0001f ? wave.x / dirLen : 1f;
            float dirZ = dirLen > 0.0001f ? wave.y / dirLen : 0f;
            float steepness = wave.z;
            float wavelength = Mathf.Max(0.1f, wave.w);

            float k = 2f * Mathf.PI / wavelength;
            float c = Mathf.Sqrt(9.81f / k); // Deep water gravity wave phase velocity
            float w = c * k;
            float a = (steepness / k) * heightMult;

            float dotVal = dirX * worldX + dirZ * worldZ;
            float theta = k * dotVal - w * time;

            float cosTheta = Mathf.Cos(theta);
            float sinTheta = Mathf.Sin(theta);

            disp.x += dirX * (a * cosTheta);
            disp.y += a * sinTheta;
            disp.z += dirZ * (a * cosTheta);

            // La pente suit la hauteur, comme dans le shader : vagues à 0 = surface plate.
            float pente = steepness * heightMult;
            normal.x -= dirX * (pente * cosTheta);
            normal.z -= dirZ * (pente * cosTheta);
            normal.y -= pente * sinTheta;
        }

        public float GetWaveHeight(float worldX, float worldZ, float time)
        {
            float t = time * this.speed;
            Vector3 disp = Vector3.zero;
            Vector3 norm = new Vector3(0f, 1f, 0f);

            EvaluateGerstnerWave(this.waveA, worldX, worldZ, t, this.heightMultiplier, ref disp, ref norm);
            EvaluateGerstnerWave(this.waveB, worldX, worldZ, t, this.heightMultiplier, ref disp, ref norm);
            EvaluateGerstnerWave(this.waveC, worldX, worldZ, t, this.heightMultiplier, ref disp, ref norm);
            EvaluateGerstnerWave(this.waveD, worldX, worldZ, t, this.heightMultiplier, ref disp, ref norm);

            return disp.y;
        }

        public Vector3 GetWaveNormal(float worldX, float worldZ, float time)
        {
            float t = time * this.speed;
            Vector3 disp = Vector3.zero;
            Vector3 norm = new Vector3(0f, 1f, 0f);

            EvaluateGerstnerWave(this.waveA, worldX, worldZ, t, this.heightMultiplier, ref disp, ref norm);
            EvaluateGerstnerWave(this.waveB, worldX, worldZ, t, this.heightMultiplier, ref disp, ref norm);
            EvaluateGerstnerWave(this.waveC, worldX, worldZ, t, this.heightMultiplier, ref disp, ref norm);
            EvaluateGerstnerWave(this.waveD, worldX, worldZ, t, this.heightMultiplier, ref disp, ref norm);

            return norm.normalized;
        }

        public Vector3 GetWaveDisplacement(float worldX, float worldZ, float time)
        {
            float t = time * this.speed;
            Vector3 disp = Vector3.zero;
            Vector3 norm = new Vector3(0f, 1f, 0f);

            EvaluateGerstnerWave(this.waveA, worldX, worldZ, t, this.heightMultiplier, ref disp, ref norm);
            EvaluateGerstnerWave(this.waveB, worldX, worldZ, t, this.heightMultiplier, ref disp, ref norm);
            EvaluateGerstnerWave(this.waveC, worldX, worldZ, t, this.heightMultiplier, ref disp, ref norm);
            EvaluateGerstnerWave(this.waveD, worldX, worldZ, t, this.heightMultiplier, ref disp, ref norm);

            return disp;
        }

        private void InitMesh()
        {
            MeshFilter mf = this.GetComponent<MeshFilter>();
            if (mf != null)
            {
                this.mesh = Application.isPlaying ? mf.mesh : mf.sharedMesh;
                if (this.mesh != null)
                {
                    this.baseVertices = this.mesh.vertices;
                    this.vertices = new Vector3[this.baseVertices.Length];
                }
            }
        }

        private void ResizeBoxCollider()
        {
            var boxCollider = this.GetComponent<BoxCollider>();
            if (boxCollider != null)
            {
                float maxPossibleHeight = (this.waveA.z / (2f * Mathf.PI / Mathf.Max(0.1f, this.waveA.w)) +
                                           this.waveB.z / (2f * Mathf.PI / Mathf.Max(0.1f, this.waveB.w)) +
                                           this.waveC.z / (2f * Mathf.PI / Mathf.Max(0.1f, this.waveC.w)) +
                                           this.waveD.z / (2f * Mathf.PI / Mathf.Max(0.1f, this.waveD.w))) * this.heightMultiplier;

                Vector3 center = boxCollider.center;
                center.y = boxCollider.size.y / -2f + maxPossibleHeight;
                boxCollider.center = center;
            }
        }
    }
}
