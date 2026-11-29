using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Carnet de pêche : compte les poissons livrés par espèce, garde les records,
// et signale quand l'objectif de la scène est atteint (ex. faire venir le bateau).
// Un seul par scène. Il écoute Poisson.PoissonLivre tout seul.
public class CarnetPeche : MonoBehaviour
{
    public static CarnetPeche Instance { get; private set; }

    [Serializable]
    public class Entree
    {
        public EspecePoisson espece;
        public int nombre;
        public float recordKg;
        public float valeur;      // valeur totale des poissons de cette espèce
    }

    [Header("Objectif de la scène (0 = pas utilisé)")]
    [Tooltip("Argent à gagner (valeur des poissons livrés). Palier du niveau 2 : 200 $.")]
    [SerializeField] float objectifArgent = 200f;
    [Tooltip("Avec un objectif d'argent : nombre MINIMUM de poissons en plus. Sans : nombre à atteindre.")]
    [SerializeField] int objectifNombre = 5;
    [SerializeField] float objectifPoidsKg = 0f;

    [Header("Événements (interface, sons, GameManager)")]
    public UnityEvent<EspecePoisson> quandNouvelleEspece = new UnityEvent<EspecePoisson>();   // première prise de cette espèce
    public UnityEvent<EspecePoisson, float> quandNouveauRecord = new UnityEvent<EspecePoisson, float>(); // plus gros poisson de l'espèce
    public UnityEvent quandMisAJour = new UnityEvent();
    public UnityEvent quandObjectifAtteint = new UnityEvent();                   // ex. le bateau arrive

    public static event Action<CarnetPeche> CarnetMisAJour;

    readonly Dictionary<EspecePoisson, Entree> entrees = new Dictionary<EspecePoisson, Entree>();

    public int NombreTotal { get; private set; }
    public float PoidsTotal { get; private set; }
    public float ValeurTotale { get; private set; }   // valeur au marché de toutes les prises
    public int PointsTotal { get; private set; }
    public bool ObjectifAtteint { get; private set; }
    public int ObjectifNombre => objectifNombre;
    public float ObjectifArgent => objectifArgent;
    public float ObjectifPoidsKg => objectifPoidsKg;
    public IEnumerable<Entree> Entrees => entrees.Values;

    // Progression vers l'objectif, de 0 à 1 (pour une barre dans l'interface).
    public float Progression
    {
        get
        {
            if (objectifArgent > 0f)
            {
                // Objectif d'argent (+ minimum de poissons) : on avance au rythme du plus lent des deux.
                float pa = ValeurTotale / objectifArgent;
                if (objectifNombre > 0) pa = Mathf.Min(pa, (float)NombreTotal / objectifNombre);
                return Mathf.Clamp01(pa);
            }
            float p = 0f;
            if (objectifNombre > 0) p = Mathf.Max(p, (float)NombreTotal / objectifNombre);
            if (objectifPoidsKg > 0f) p = Mathf.Max(p, PoidsTotal / objectifPoidsKg);
            return Mathf.Clamp01(p);
        }
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    void OnEnable() => Poisson.PoissonLivre += Enregistrer;
    void OnDisable() => Poisson.PoissonLivre -= Enregistrer;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public Entree Lire(EspecePoisson espece) =>
        espece != null && entrees.TryGetValue(espece, out Entree e) ? e : null;

    void Enregistrer(Poisson poisson)
    {
        EspecePoisson espece = poisson.Espece;
        if (espece == null) return;

        if (!entrees.TryGetValue(espece, out Entree entree))
        {
            entree = new Entree { espece = espece };
            entrees[espece] = entree;
            quandNouvelleEspece?.Invoke(espece);
        }

        entree.nombre++;
        entree.valeur += poisson.Valeur;
        if (poisson.Poids > entree.recordKg)
        {
            bool ancienRecord = entree.recordKg > 0f;
            entree.recordKg = poisson.Poids;
            if (ancienRecord) quandNouveauRecord?.Invoke(espece, poisson.Poids);
        }

        NombreTotal++;
        PoidsTotal += poisson.Poids;
        ValeurTotale += poisson.Valeur;
        PointsTotal += espece.points;

        quandMisAJour?.Invoke();
        CarnetMisAJour?.Invoke(this);

        bool atteint = objectifArgent > 0f
            ? ValeurTotale >= objectifArgent && (objectifNombre <= 0 || NombreTotal >= objectifNombre)
            : (objectifNombre > 0 && NombreTotal >= objectifNombre) ||
              (objectifPoidsKg > 0f && PoidsTotal >= objectifPoidsKg);
        if (atteint && !ObjectifAtteint)
        {
            ObjectifAtteint = true;
            quandObjectifAtteint?.Invoke();
        }
    }

    // Remet tout à zéro (rejouer la scène).
    public void Reinitialiser()
    {
        entrees.Clear();
        NombreTotal = 0;
        PoidsTotal = 0f;
        ValeurTotale = 0f;
        PointsTotal = 0;
        ObjectifAtteint = false;
        quandMisAJour?.Invoke();
        CarnetMisAJour?.Invoke(this);
    }
}
