using System;
using System.Collections.Generic;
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

    // Version rare d'un poisson (tirée au hasard à l'apparition).
    public enum Variante
    {
        Normale,
        Geant,   // x2 poids, plus gros, prix x1,5
        Albinos, // blanc et lumineux, prix x5
        Dore     // doré et brillant, prix x10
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
    public Variante VarianteActuelle { get; private set; } = Variante.Normale;
    public bool EstRare => VarianteActuelle != Variante.Normale;
    public float MultiplicateurPrix => VarianteActuelle switch
    {
        Variante.Geant => 1.5f,
        Variante.Albinos => 5f,
        Variante.Dore => 10f,
        _ => 1f
    };
    // Valeur de vente : prix d'un poisson de l'espèce x bonus de la version rare (géant, albinos, doré).
    public float Valeur => espece != null ? Mathf.Round(espece.prixParPoisson * MultiplicateurPrix) : 0f;
    // Nom à afficher, ex. « Saumon géant », « Morue albinos ».
    public string NomAffiche
    {
        get
        {
            string nom = espece != null ? espece.nomAffiche : "Poisson";
            return VarianteActuelle switch
            {
                Variante.Geant => nom + " géant",
                Variante.Albinos => nom + " albinos",
                Variante.Dore => nom + " doré",
                _ => nom
            };
        }
    }
    public Etat EtatActuel { get; private set; } = Etat.Nage;
    // Un poisson de décor (espèce non attrapable) nage mais ne peut jamais être attrapé.
    public bool PeutEtreAttrape => EtatActuel == Etat.Nage && (espece == null || espece.attrapable);
    public GenerateurPoissons Generateur { get; set; }

    // Performance : un poisson loin ou hors de vue est calculé une image sur « Cadence » (réglé par OptimiseurPoissons).
    public int Cadence { get; set; } = 1;
    public bool CalculeCetteImage => Cadence <= 1 || (Time.frameCount + decalageCadence) % Cadence == 0;
    static int compteur;
    int decalageCadence; // les poissons ne sont pas tous calculés à la même image

    Rigidbody rb;
    CapsuleCollider hitbox;
    PoissonComportement comportement;
    public PoissonComportement Comportement => comportement;
    CrustaceComportement crustace;
    PoissonMordeur mordeur;
    Vector3 echelleDeBase;
    Renderer[] rendus;
    Material[][] materiauxOriginaux;

    // Matériaux des versions rares, créés une seule fois par matériau d'origine.
    static readonly Dictionary<Material, Material> cacheAlbinos = new Dictionary<Material, Material>();
    static readonly Dictionary<Material, Material> cacheDore = new Dictionary<Material, Material>();

    void Awake()
    {
        decalageCadence = compteur++ & 1023;
        rendus = GetComponentsInChildren<Renderer>(true);
        materiauxOriginaux = new Material[rendus.Length][];
        for (int i = 0; i < rendus.Length; i++) materiauxOriginaux[i] = rendus[i].sharedMaterials;

        rb = GetComponent<Rigidbody>();
        comportement = GetComponent<PoissonComportement>();
        crustace = GetComponent<CrustaceComportement>();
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

        // Version rare ?
        VarianteActuelle = Variante.Normale;
        if (espece != null && espece.peutEtreRare && Generateur != null)
            VarianteActuelle = Generateur.TirerVariante();
        if (VarianteActuelle == Variante.Geant)
        {
            Poids *= 2f;
            echelle *= 1.3f;
        }
        AppliquerMateriaux();

        transform.localScale = echelleDeBase * echelle;

        EtatActuel = Etat.Nage;
        PhysiqueNage();

        if (comportement != null)
        {
            comportement.enabled = true;
            comportement.Initialiser(zone);
        }

        if (crustace != null)
        {
            crustace.enabled = true;
            crustace.Initialiser(zone);
        }

        if (mordeur != null)
        {
            mordeur.enabled = true;
            mordeur.Reinitialiser();
        }
    }

    // Remet les matériaux d'origine, ou ceux de la version albinos / dorée.
    void AppliquerMateriaux()
    {
        for (int i = 0; i < rendus.Length; i++)
        {
            if (rendus[i] == null || rendus[i] is ParticleSystemRenderer) continue;
            Material[] origine = materiauxOriginaux[i];
            if (VarianteActuelle != Variante.Albinos && VarianteActuelle != Variante.Dore)
            {
                rendus[i].sharedMaterials = origine;
                continue;
            }
            Material[] mats = new Material[origine.Length];
            for (int j = 0; j < origine.Length; j++) mats[j] = MateriauRare(origine[j], VarianteActuelle);
            rendus[i].sharedMaterials = mats;
        }
    }

    static Material MateriauRare(Material origine, Variante v)
    {
        if (origine == null) return null;
        var cache = v == Variante.Dore ? cacheDore : cacheAlbinos;
        if (cache.TryGetValue(origine, out Material m) && m != null) return m;

        m = new Material(origine) { name = origine.name + (v == Variante.Dore ? "_Dore" : "_Albinos") };
        string prop = m.HasProperty("_BaseColor") ? "_BaseColor" : m.HasProperty("_Color") ? "_Color" : null;
        Color couleur = v == Variante.Dore ? new Color(1f, 0.75f, 0.15f) : new Color(0.95f, 0.95f, 0.92f);
        if (prop != null)
        {
            Color c = m.GetColor(prop);
            if (c.grayscale > 0.12f) // les parties très sombres (yeux) restent
            {
                Color nouvelle = Color.Lerp(c, couleur, 0.85f);
                nouvelle.a = c.a;
                m.SetColor(prop, nouvelle);
            }
        }
        if (v == Variante.Dore)
        {
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.7f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.8f);
        }
        if (m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", couleur * (v == Variante.Dore ? 0.8f : 0.35f));
        }
        cache[origine] = m;
        return m;
    }

    // Arrête le poisson et l'accroche à 'porteur' (flèche, hameçon, main). Porteur peut être null.
    // Retourne false si le poisson était déjà attrapé.
    public bool Attraper(Transform porteur = null)
    {
        if (!PeutEtreAttrape) return false;

        EtatActuel = Etat.Attrape;
        if (comportement != null) comportement.enabled = false;
        if (crustace != null) crustace.enabled = false;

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
        PrisePoisson.Desactiver(this);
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
