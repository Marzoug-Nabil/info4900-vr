using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Liste des copies du décor du fond marin (coraux, algues, rochers…), par modèle : position, rotation, taille
/// et couleur de chaque copie. Remplie par Outils > Noah > Créer le fond marin, dessinée par DecorInstancie.
/// </summary>
public class DonneesDecor : ScriptableObject
{
    [System.Serializable]
    public class Modele
    {
        public string nom;
        public Mesh mesh;
        public Material materiau;
        [Tooltip("Distance d'affichage maximale de ce modèle (m) : les petits disparaissent plus tôt.")]
        public float distanceMax = 45f;
        [Tooltip("Version simplifiée, dessinée au-delà de distanceLoin (vide = toujours le modèle complet).")]
        public Mesh meshLoin;
        public float distanceLoin = 9f;
        public List<Matrix4x4> copies = new List<Matrix4x4>();
        public List<Color> couleurs = new List<Color>();
    }

    public List<Modele> modeles = new List<Modele>();

    public int NombreCopies
    {
        get { int n = 0; foreach (var m in modeles) n += m.copies.Count; return n; }
    }
}
