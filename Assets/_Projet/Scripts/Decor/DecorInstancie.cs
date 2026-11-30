using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Dessine le décor du fond marin (DonneesDecor) en GPU instancing : des milliers de coraux et d'algues
/// en quelques appels de rendu, sans un GameObject par copie (Quest).
/// Chaque image, seules les copies proches de la caméra (distanceMax du modèle, le brouillard cache le reste)
/// et pas derrière elle sont dessinées ; au-delà de distanceLoin, avec la version simplifiée du modèle (meshLoin).
/// </summary>
public class DecorInstancie : MonoBehaviour
{
    public DonneesDecor donnees;
    [Tooltip("Multiplie la distance d'affichage de tous les modèles (moins = plus rapide).")]
    [Range(0.3f, 2f)] public float facteurDistance = 1f;

    const int TailleLot = 1023; // maximum d'un appel de rendu instancié

    class Etat
    {
        public Vector3[] positions;
        public float[] rayons;
        public Lot pres = new Lot(), loin = new Lot();
    }

    class Lot
    {
        public Matrix4x4[] matrices = new Matrix4x4[TailleLot];
        public Vector4[] couleurs = new Vector4[TailleLot];
        public List<MaterialPropertyBlock> blocs = new List<MaterialPropertyBlock>();
        public int n, numero;
    }

    Etat[] etats;
    static readonly int IdCouleur = Shader.PropertyToID("_Couleur");

    /// Nombre de copies dessinées à la dernière image (diagnostic).
    public int CopiesDessinees { get; private set; }

    void OnEnable() => Preparer();

    public void Preparer()
    {
        if (donnees == null) { etats = null; return; }
        etats = new Etat[donnees.modeles.Count];
        for (int m = 0; m < etats.Length; m++)
        {
            var modele = donnees.modeles[m];
            var e = new Etat { positions = new Vector3[modele.copies.Count], rayons = new float[modele.copies.Count] };
            float rayonMesh = modele.mesh != null ? modele.mesh.bounds.extents.magnitude : 1f;
            for (int i = 0; i < modele.copies.Count; i++)
            {
                Matrix4x4 c = modele.copies[i];
                e.positions[i] = c.GetColumn(3);
                e.rayons[i] = rayonMesh * c.lossyScale.x;
            }
            etats[m] = e;
        }
    }

    void Update()
    {
        CopiesDessinees = 0;
        if (donnees == null || etats == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 oeil = cam.transform.position, avant = cam.transform.forward;
        Matrix4x4 repere = transform.localToWorldMatrix;
        bool identite = repere.isIdentity;
        Vector3 oeilLocal = identite ? oeil : transform.InverseTransformPoint(oeil);
        Vector3 avantLocal = identite ? avant : transform.InverseTransformDirection(avant);

        for (int m = 0; m < etats.Length; m++)
        {
            var modele = donnees.modeles[m];
            var e = etats[m];
            if (modele.mesh == null || modele.materiau == null || e.positions.Length == 0) continue;
            float dMax = modele.distanceMax * facteurDistance;
            float dMax2 = dMax * dMax;
            float dLoin2 = modele.meshLoin != null ? modele.distanceLoin * modele.distanceLoin : float.MaxValue;
            e.pres.n = e.pres.numero = e.loin.n = e.loin.numero = 0;
            var rp = new RenderParams(modele.materiau)
            {
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = new Bounds(oeil, Vector3.one * (dMax * 2f + 20f)),
                layer = gameObject.layer
            };
            for (int i = 0; i < e.positions.Length; i++)
            {
                Vector3 d = e.positions[i] - oeilLocal;
                float d2 = d.sqrMagnitude;
                if (d2 > dMax2) continue;
                // Derrière la caméra (avec une marge pour le champ de vision large du casque) : pas dessiné.
                float r = e.rayons[i];
                if (d2 > r * r * 4f && Vector3.Dot(d, avantLocal) < -r - 0.35f * Mathf.Sqrt(d2)) continue;

                bool loin = d2 > dLoin2;
                Lot lot = loin ? e.loin : e.pres;
                lot.matrices[lot.n] = identite ? modele.copies[i] : repere * modele.copies[i];
                lot.couleurs[lot.n] = modele.couleurs[i];
                if (++lot.n == TailleLot) Dessiner(lot, loin ? modele.meshLoin : modele.mesh, rp);
            }
            if (e.pres.n > 0) Dessiner(e.pres, modele.mesh, rp);
            if (e.loin.n > 0) Dessiner(e.loin, modele.meshLoin, rp);
        }
    }

    void Dessiner(Lot lot, Mesh mesh, RenderParams rp)
    {
        // Un bloc par lot : on n'écrase pas les couleurs d'un lot déjà envoyé dans la même image.
        while (lot.blocs.Count <= lot.numero) lot.blocs.Add(new MaterialPropertyBlock());
        var bloc = lot.blocs[lot.numero++];
        bloc.SetVectorArray(IdCouleur, lot.couleurs);
        rp.matProps = bloc;
        Graphics.RenderMeshInstanced(rp, mesh, 0, lot.matrices, lot.n);
        CopiesDessinees += lot.n;
        lot.n = 0;
    }
}
