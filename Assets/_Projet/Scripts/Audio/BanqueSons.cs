using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Liste de tous les sons du jeu, rangés par nom (ex. « ArcTir », « PloufPetit »).
/// Un nom peut avoir plusieurs variantes : une est choisie au hasard à chaque fois.
/// L'asset est dans Audio/Resources/BanqueSons.asset ; il est regénéré par Outils → Ayoube.
/// </summary>
[CreateAssetMenu(menuName = "Projet/Banque de sons", fileName = "BanqueSons")]
public class BanqueSons : ScriptableObject
{
    [System.Serializable]
    public class Son
    {
        public string nom;
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Variation aléatoire de la hauteur (0.05 = ±5 %), pour éviter la répétition.")]
        [Range(0f, 0.5f)] public float variation = 0.05f;
        [Tooltip("Coché : son 3D placé dans le monde. Décoché : son 2D (interface, musique).")]
        public bool spatial = true;
        public float distanceMin = 1f;
        public float distanceMax = 20f;
    }

    public Son[] sons;

    Dictionary<string, Son> index;

    public Son Trouver(string nom)
    {
        if (index == null)
        {
            index = new Dictionary<string, Son>();
            foreach (var s in sons) index[s.nom] = s;
        }
        return index.TryGetValue(nom, out var son) ? son : null;
    }

    void OnValidate() => index = null; // la liste a changé dans l'Inspector
}
