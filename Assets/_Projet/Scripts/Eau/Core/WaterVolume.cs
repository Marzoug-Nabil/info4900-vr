using UnityEngine;
using System.Collections.Generic;

namespace NaughtyWaterBuoyancy
{
    [RequireComponent(typeof(BoxCollider))]
    [RequireComponent(typeof(MeshFilter))]
    public class WaterVolume : MonoBehaviour
    {
        public const string TAG = "Water Volume";

        [SerializeField]
        private float density = 1f;

        [SerializeField]
        private int rows = 10;

        [SerializeField]
        private int columns = 10;

        [SerializeField]
        private float quadSegmentSize = 1f;

        //[SerializeField]
        //private Transform debugTrans; // Only for debugging

        private Mesh mesh;
        private Vector3[] meshLocalVertices;
        private Vector3[] meshWorldVertices;
        private WaterWaves waterWaves;

        public float Density
        {
            get
            {
                return this.density;
            }
        }

        public int Rows
        {
            get
            {
                return this.rows;
            }
        }

        public int Columns
        {
            get
            {
                return this.columns;
            }
        }

        public float QuadSegmentSize
        {
            get
            {
                return this.quadSegmentSize;
            }
        }

        public Mesh Mesh
        {
            get
            {
                if (this.mesh == null)
                {
                    MeshFilter mf = this.GetComponent<MeshFilter>();
                    if (mf != null)
                    {
                        this.mesh = Application.isPlaying ? mf.mesh : mf.sharedMesh;
                    }
                }

                return this.mesh;
            }
        }

        protected virtual void Awake()
        {
            this.waterWaves = this.GetComponent<WaterWaves>();
            if (this.waterWaves == null || this.waterWaves.CurrentMode != WaterWaves.WaveMode.GpuGerstnerWaves)
            {
                this.CacheMeshVertices();
            }
        }

        protected virtual void Update()
        {
            if (this.waterWaves == null)
            {
                this.waterWaves = this.GetComponent<WaterWaves>();
            }

            if (this.waterWaves != null && this.waterWaves.CurrentMode == WaterWaves.WaveMode.GpuGerstnerWaves)
            {
                // In GPU Gerstner mode, vertex displacement is processed on the GPU!
                // Zero CPU vertex looping, zero GC allocations.
                return;
            }

            this.CacheMeshVertices();
        }

        protected virtual void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.matrix = this.transform.localToWorldMatrix;

            Gizmos.DrawWireCube(this.GetComponent<BoxCollider>().center, this.GetComponent<BoxCollider>().size);
        }

        protected virtual void OnDrawGizmos()
        {
            if (!Application.isPlaying)
            {
                Gizmos.color = Color.cyan - new Color(0f, 0f, 0f, 0.75f);
                Gizmos.matrix = this.transform.localToWorldMatrix;

                Gizmos.DrawCube(this.GetComponent<BoxCollider>().center - Vector3.up * 0.01f, this.GetComponent<BoxCollider>().size);

                Gizmos.color = Color.cyan - new Color(0f, 0f, 0f, 0.5f);
                Gizmos.DrawWireCube(this.GetComponent<BoxCollider>().center, this.GetComponent<BoxCollider>().size);

                Gizmos.matrix = Matrix4x4.identity;
            }
            else
            {
                // Draw sufrace normal
                //var vertices = this.meshWorldVertices;
                //var triangles = this.Mesh.triangles;
                //for (int i = 0; i < triangles.Length; i += 3)
                //{
                //    Gizmos.color = Color.white;
                //    Gizmos.DrawLine(vertices[triangles[i + 0]], vertices[triangles[i + 1]]);
                //    Gizmos.DrawLine(vertices[triangles[i + 1]], vertices[triangles[i + 2]]);
                //    Gizmos.DrawLine(vertices[triangles[i + 2]], vertices[triangles[i + 0]]);

                //    Vector3 center = MathfUtils.GetAveratePoint(vertices[triangles[i + 0]], vertices[triangles[i + 1]], vertices[triangles[i + 2]]);
                //    Vector3 normal = this.GetSurfaceNormal(center);

                //    Gizmos.color = Color.green;
                //    Gizmos.DrawLine(center, center + normal);
                //}

                // Draw mesh vertices
                //if (this.meshWorldVertices != null)
                //{
                //    for (int i = 0; i < this.meshWorldVertices.Length; i++)
                //    {
                //        DebugUtils.DrawPoint(this.meshWorldVertices[i], Color.red);
                //    }
                //}

                // Test GetSurroundingTrianglePolygon(Vector3 worldPoint);
                //if (debugTrans != null)
                //{
                //    Gizmos.color = Color.blue;
                //    Gizmos.DrawSphere(debugTrans.position, 0.1f);

                //    var point = debugTrans.position;
                //    var triangle = this.GetSurroundingTrianglePolygon(point);
                //    if (triangle != null)
                //    {
                //        Gizmos.color = Color.red;

                //        Gizmos.DrawLine(triangle[0], triangle[1]);
                //        Gizmos.DrawLine(triangle[1], triangle[2]);
                //        Gizmos.DrawLine(triangle[2], triangle[0]);
                //    }
                //}
            }
        }

        public Vector3[] GetSurroundingTrianglePolygon(Vector3 worldPoint)
        {
            if (this.meshWorldVertices == null || this.meshWorldVertices.Length == 0)
            {
                this.CacheMeshVertices();
                if (this.meshWorldVertices == null || this.meshWorldVertices.Length == 0)
                {
                    return null;
                }
            }

            Vector3 localPoint = this.transform.InverseTransformPoint(worldPoint);
            int x = Mathf.CeilToInt(localPoint.x / this.QuadSegmentSize);
            int z = Mathf.CeilToInt(localPoint.z / this.QuadSegmentSize);
            if (x <= 0 || z <= 0 || x >= (this.Columns + 1) || z >= (this.Rows + 1))
            {
                return null;
            }

            int indexA = this.GetIndex(z, x);
            int indexB = this.GetIndex(z - 1, x - 1);
            int indexC = this.GetIndex(z - 1, x);
            int indexD = this.GetIndex(z, x - 1);

            int maxIndex = this.meshWorldVertices.Length;
            if (indexA >= maxIndex || indexB >= maxIndex || indexC >= maxIndex || indexD >= maxIndex ||
                indexA < 0 || indexB < 0 || indexC < 0 || indexD < 0)
            {
                return null;
            }

            Vector3[] trianglePolygon = new Vector3[3];
            if ((worldPoint - this.meshWorldVertices[indexA]).sqrMagnitude <
                ((worldPoint - this.meshWorldVertices[indexB]).sqrMagnitude))
            {
                trianglePolygon[0] = this.meshWorldVertices[indexA];
            }
            else
            {
                trianglePolygon[0] = this.meshWorldVertices[indexB];
            }

            trianglePolygon[1] = this.meshWorldVertices[indexC];
            trianglePolygon[2] = this.meshWorldVertices[indexD];

            return trianglePolygon;
        }

        public Vector3[] GetClosestPointsOnWaterSurface(Vector3 worldPoint, int pointsCount)
        {
            MinHeap<Vector3> allPoints = new MinHeap<Vector3>(new Vector3HorizontalDistanceComparer(worldPoint));
            for (int i = 0; i < this.meshWorldVertices.Length; i++)
            {
                allPoints.Add(this.meshWorldVertices[i]);
            }

            Vector3[] closestPoints = new Vector3[pointsCount];
            for (int i = 0; i < closestPoints.Length; i++)
            {
                closestPoints[i] = allPoints.Remove();
            }

            return closestPoints;
        }

        public Vector3 GetSurfaceNormal(Vector3 worldPoint)
        {
            if (this.waterWaves == null)
            {
                this.waterWaves = this.GetComponent<WaterWaves>();
            }

            if (this.waterWaves != null && this.waterWaves.CurrentMode == WaterWaves.WaveMode.GpuGerstnerWaves)
            {
                return this.waterWaves.GetWaveNormal(worldPoint.x, worldPoint.z, Time.timeSinceLevelLoad);
            }

            Vector3[] meshPolygon = this.GetSurroundingTrianglePolygon(worldPoint);
            if (meshPolygon != null)
            {
                Vector3 planeV1 = meshPolygon[1] - meshPolygon[0];
                Vector3 planeV2 = meshPolygon[2] - meshPolygon[0];
                Vector3 planeNormal = Vector3.Cross(planeV1, planeV2).normalized;
                if (planeNormal.y < 0f)
                {
                    planeNormal *= -1f;
                }

                return planeNormal;
            }

            return this.transform.up;
        }

        public float GetWaterLevel(Vector3 worldPoint)
        {
            if (this.waterWaves == null)
            {
                this.waterWaves = this.GetComponent<WaterWaves>();
            }

            if (this.waterWaves != null && this.waterWaves.CurrentMode == WaterWaves.WaveMode.GpuGerstnerWaves)
            {
                return this.HauteurAffichee(worldPoint);
            }

            Vector3[] meshPolygon = this.GetSurroundingTrianglePolygon(worldPoint);
            if (meshPolygon != null)
            {
                Vector3 planeV1 = meshPolygon[1] - meshPolygon[0];
                Vector3 planeV2 = meshPolygon[2] - meshPolygon[0];
                Vector3 planeNormal = Vector3.Cross(planeV1, planeV2).normalized;
                if (planeNormal.y < 0f)
                {
                    planeNormal *= -1f;
                }

                // Plane equation
                float yOnWaterSurface = (-(worldPoint.x * planeNormal.x) - (worldPoint.z * planeNormal.z) + Vector3.Dot(meshPolygon[0], planeNormal)) / planeNormal.y;
                //Vector3 pointOnWaterSurface = new Vector3(point.x, yOnWaterSurface, point.z);
                //DebugUtils.DrawPoint(pointOnWaterSurface, Color.magenta);

                return yOnWaterSurface;
            }

            return this.transform.position.y;
        }

        // Cases voisines à tester, la case du point en premier : les vagues déplacent aussi l'eau horizontalement.
        private static readonly Vector2Int[] CasesProches =
        {
            new Vector2Int(0, 0), new Vector2Int(-1, 0), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(0, 1),
            new Vector2Int(-1, -1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(1, 1)
        };

        // Hauteur de l'eau telle qu'elle est AFFICHÉE : le maillage n'a qu'un sommet tous les QuadSegmentSize mètres,
        // le GPU déplace ces sommets (vagues de Gerstner) puis remplit les triangles en ligne droite.
        // La vague « idéale » au point peut s'écarter de l'image de plus de 10 cm (mesuré) : la caméra passait
        // alors sous la surface affichée et on voyait le vide sous l'eau.
        private float HauteurAffichee(Vector3 worldPoint)
        {
            float temps = Time.timeSinceLevelLoad;
            float pas = this.QuadSegmentSize;
            Vector3 local = this.transform.InverseTransformPoint(worldPoint);
            int colonne = Mathf.FloorToInt(local.x / pas), rangee = Mathf.FloorToInt(local.z / pas);

            foreach (Vector2Int voisine in CasesProches)
            {
                int c = colonne + voisine.x, r = rangee + voisine.y;
                if (c < 0 || r < 0 || c >= this.Columns || r >= this.Rows)
                    continue;

                // Même découpage que WaterMeshGenerator : (r,c) (r+1,c) (r,c+1) puis (r+1,c) (r+1,c+1) (r,c+1).
                Vector3 a = this.SommetAffiche(r, c, pas, temps);
                Vector3 b = this.SommetAffiche(r + 1, c, pas, temps);
                Vector3 d = this.SommetAffiche(r, c + 1, pas, temps);
                if (HauteurDansTriangle(worldPoint, a, b, d, out float hauteur))
                    return hauteur;
                Vector3 e = this.SommetAffiche(r + 1, c + 1, pas, temps);
                if (HauteurDansTriangle(worldPoint, b, e, d, out hauteur))
                    return hauteur;
            }

            // Hors du maillage (sur l'horizon) : vague calculée directement.
            return this.transform.position.y + this.waterWaves.GetWaveHeight(worldPoint.x, worldPoint.z, temps);
        }

        // Sommet du maillage après le déplacement des vagues, comme dans le vertex shader.
        private Vector3 SommetAffiche(int rangee, int colonne, float pas, float temps)
        {
            Vector3 sommet = this.transform.TransformPoint(new Vector3(colonne * pas, 0f, rangee * pas));
            return sommet + this.waterWaves.GetWaveDisplacement(sommet.x, sommet.z, temps);
        }

        // Si le point (vu de dessus) est dans le triangle abc, donne la hauteur du triangle à cet endroit.
        private static bool HauteurDansTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c, out float hauteur)
        {
            hauteur = 0f;
            float det = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            if (Mathf.Abs(det) < 1e-6f)
                return false;
            float l1 = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.z - c.z)) / det;
            float l2 = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / det;
            float l3 = 1f - l1 - l2;
            const float marge = -0.0001f;
            if (l1 < marge || l2 < marge || l3 < marge)
                return false;
            hauteur = l1 * a.y + l2 * b.y + l3 * c.y;
            return true;
        }

        public bool IsPointUnderWater(Vector3 worldPoint)
        {
            return this.GetWaterLevel(worldPoint) - worldPoint.y > 0f;
        }

        private int GetIndex(int row, int column)
        {
            return row * (this.Columns + 1) + column;
        }

        private void CacheMeshVertices()
        {
            if (this.Mesh == null) return;
            this.meshLocalVertices = this.Mesh.vertices;
            if (this.meshLocalVertices != null && this.meshLocalVertices.Length > 0)
            {
                this.meshWorldVertices = this.ConvertPointsToWorldSpace(meshLocalVertices);
            }
        }

        private Vector3[] ConvertPointsToWorldSpace(Vector3[] localPoints)
        {
            Vector3[] worldPoints = new Vector3[localPoints.Length];
            for (int i = 0; i < localPoints.Length; i++)
            {
                worldPoints[i] = this.transform.TransformPoint(localPoints[i]);
            }

            return worldPoints;
        }

        private class Vector3HorizontalDistanceComparer : IComparer<Vector3>
        {
            private Vector3 distanceToVector;

            public Vector3HorizontalDistanceComparer(Vector3 distanceTo)
            {
                this.distanceToVector = distanceTo;
            }

            public int Compare(Vector3 v1, Vector3 v2)
            {
                v1.y = 0;
                v2.y = 0;
                float v1Distance = (v1 - distanceToVector).sqrMagnitude;
                float v2Distance = (v2 - distanceToVector).sqrMagnitude;

                if (v1Distance < v2Distance)
                {
                    return -1;
                }
                else if (v1Distance > v2Distance)
                {
                    return 1;
                }
                else
                {
                    return 0;
                }
            }
        }
    }
}
