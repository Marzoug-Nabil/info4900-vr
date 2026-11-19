using System;
using UnityEngine;
using UnityEngine.Events;

// Composant principal d'un poisson : poids, hitbox, et les méthodes pour l'attraper.
//
// Pour la flèche / l'hameçon / le filet :
//     Poisson poisson = collider.GetComponentInParent<Poisson>();
//     if (poisson != null && poisson.Attraper(transform)) { ... }
//
// Au point de dépôt : poisson.Livrer() (ZoneDepotPoissons le fait automatiquement).
[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
public class Poisson : MonoBehaviour
{
    public enum Etat
    {
        Nage,    // déplacé par PoissonComportement
        Attrape, // accroché à une flèche, un hameçon ou une main
        Libre    // objet physique : tombe, peut être pris ou mis dans un filet
    }

    // Déclenché quand un poisson est attrapé.
    public static event Action<Poisson> PoissonAttrape;
    // Déclenché quand un poisson est livré (dépôt, filet). Sert pour le score.
    public static event Action<Poisson> PoissonLivre;
    // Déclenché quand un poisson sort de l'eau en sautant (pour un son, par exemple).
    public static event Action<Poisson> PoissonSaute;

    [SerializeField] EspecePoisson espece;

    [Header("Hitbox")]
    [Tooltip("Crée ou ajuste une capsule autour du modèle au démarrage")]
    [SerializeField] bool ajusterHitboxAuto = true;
    [Tooltip("Hitbox un peu plus grande que le modèle (plus facile à viser en VR)")]
    [SerializeField] float margeHitbox = 1.15f;
    [Tooltip("Coché = trigger (OnTriggerEnter). Décoché = la flèche le touche comme une surface (OnCollisionEnter).")]
    [SerializeField] bool hitboxTrigger = false;

    [Header("Retours (sons, particules...)")]
    public UnityEvent quandAttrape = new UnityEvent();
    public UnityEvent quandLivre = new UnityEvent();
    public UnityEvent quandSaute = new UnityEvent();

    public EspecePoisson Espece => espece;
    public float Poids { get; private set; }
    public Etat EtatActuel { get; private set; } = Etat.Nage;
    public bool PeutEtreAttrape => EtatActuel == Etat.Nage;
    public GenerateurPoissons Generateur { get; set; }

    Rigidbody rb;
    CapsuleCollider hitbox;
    PoissonComportement comportement;
    PoissonMordeur mordeur;
    Vector3 echelleDeBase;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        comportement = GetComponent<PoissonComportement>();
        mordeur = GetComponent<PoissonMordeur>();
        echelleDeBase = transform.localScale;

        hitbox = GetComponent<CapsuleCollider>();
        if (hitbox == null || ajusterHitboxAuto) AjusterHitbox();

        PhysiqueNage();
    }

    // Appelé par le générateur à chaque apparition.
    public void Initialiser(EspecePoisson nouvelleEspece, ZoneNage zone)
    {
        if (nouvelleEspece != null) espece = nouvelleEspece;

        Poids = espece != null ? espece.PoidsAleatoire() : 1f;
        float echelle = espece != null ? espece.EchellePourPoids(Poids) : 1f;
        transform.localScale = echelleDeBase * echelle;

        EtatActuel = Etat.Nage;
        PhysiqueNage();

        if (comportement != null)
        {
            comportement.enabled = true;
            comportement.Initialiser(zone);
        }

        if (mordeur != null)
        {
            mordeur.enabled = true;
            mordeur.Reinitialiser();
        }
    }

    // Arrête le poisson et l'accroche à 'porteur' (flèche, hameçon, main). Porteur peut être null.
    // Retourne false si le poisson était déjà attrapé.
    public bool Attraper(Transform porteur = null)
    {
        if (!PeutEtreAttrape) return false;

        EtatActuel = Etat.Attrape;
        if (comportement != null) comportement.enabled = false;

        // Si la flèche s'est déjà plantée dans le poisson, on ne l'accroche pas à elle.
        if (porteur != null && !porteur.IsChildOf(transform))
            transform.SetParent(porteur, true);

        quandAttrape?.Invoke();
        PoissonAttrape?.Invoke(this);
        return true;
    }

    // Transforme un poisson attrapé en objet physique (il tombe, on peut le prendre).
    public void LibererPhysique()
    {
        if (EtatActuel == Etat.Nage) return;

        transform.SetParent(null, true);
        EtatActuel = Etat.Libre;
        rb.isKinematic = false;
        rb.useGravity = true;
        hitbox.isTrigger = false;
    }

    // Livre le poisson (compte pour l'objectif) puis le retire.
    public void Livrer()
    {
        if (EtatActuel == Etat.Nage) return; // il faut l'attraper d'abord

        quandLivre?.Invoke();
        PoissonLivre?.Invoke(this);
        Retirer();
    }

    // Appelé par PoissonComportement quand le poisson sort de l'eau.
    public void SignalerSaut()
    {
        quandSaute?.Invoke();
        PoissonSaute?.Invoke(this);
    }

    // Retire le poisson sans le compter (ex. réinitialisation du jeu).
    public void Retirer()
    {
        // Décroche les objets plantés (flèches) pour qu'ils ne reviennent pas avec le poisson.
        foreach (Rigidbody enfant in GetComponentsInChildren<Rigidbody>())
            if (enfant != rb) enfant.transform.SetParent(null, true);

        transform.SetParent(null, true);
        if (Generateur != null) Generateur.Rendre(this);
        else Destroy(gameObject);
    }

    void PhysiqueNage()
    {
        rb.isKinematic = true; // déplacé par script, pas par la physique
        rb.useGravity = false;
        hitbox.isTrigger = hitboxTrigger;
    }

    // Ajuste une capsule autour de tous les Renderers du modèle.
    // Public pour que le script d'éditeur puisse l'appeler.
    public void AjusterHitbox()
    {
        hitbox = GetComponent<CapsuleCollider>();
        if (hitbox == null) hitbox = gameObject.AddComponent<CapsuleCollider>();

        Renderer[] rendus = GetComponentsInChildren<Renderer>();
        if (rendus.Length == 0) return;

        // Mesure sans rotation pour suivre les axes du poisson.
        Quaternion rotation = transform.rotation;
        transform.rotation = Quaternion.identity;

        Bounds boite = rendus[0].bounds;
        for (int i = 1; i < rendus.Length; i++) boite.Encapsulate(rendus[i].bounds);

        Vector3 echelle = transform.lossyScale;
        Vector3 centre = transform.InverseTransformPoint(boite.center);
        Vector3 taille = new Vector3(
            boite.size.x / Mathf.Max(echelle.x, 0.0001f),
            boite.size.y / Mathf.Max(echelle.y, 0.0001f),
            boite.size.z / Mathf.Max(echelle.z, 0.0001f));

        transform.rotation = rotation;

        // Capsule le long de l'axe le plus long (en général Z = longueur du poisson).
        int axe = 2;
        if (taille.x >= taille.y && taille.x >= taille.z) axe = 0;
        else if (taille.y >= taille.x && taille.y >= taille.z) axe = 1;

        float longueur = taille[axe];
        float epaisseur = Mathf.Max(taille[(axe + 1) % 3], taille[(axe + 2) % 3]);

        hitbox.direction = axe;
        hitbox.center = centre;
        hitbox.radius = epaisseur * 0.5f * margeHitbox;
        hitbox.height = Mathf.Max(longueur * margeHitbox, hitbox.radius * 2f);
        hitbox.isTrigger = hitboxTrigger;
    }
}
