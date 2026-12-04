using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Panneau de tutoriel posé sur le pont.
//  1) Partie interactive : bienvenue, marcher, tourner, se téléporter, prendre la canne
//     (chaque étape passe toute seule quand le joueur fait l'action, ou avec « Suivant »).
//  2) Pages d'instructions à lire : pêcher à la canne, l'arc, l'objectif (« Suivant » / « Précédent »).
//  3) Mode libre : objectif, argent gagné, plus belle prise ; bouton « Instructions » pour relire les pages.
// Le prefab se crée avec le menu Outils > Nabil > 11 ; les textes se modifient dans l'Inspector.
public class PanneauTutoriel : MonoBehaviour
{
    [Header("Étapes (textes modifiables)")]
    [SerializeField] List<EtapeTutoriel> etapes = new List<EtapeTutoriel>
    {
        // --- Partie interactive ---
        new EtapeTutoriel("BIENVENUE À BORD", "Bienvenue, pêcheur !",
            "Ton but : pêcher des poissons et les vendre pour gagner {objectif}.\n\n" +
            "Ce panneau t'explique tout, étape par étape.\n" +
            "Touche « Suivant » avec ton doigt (ou vise et appuie sur la gâchette).",
            EtapeTutoriel.Condition.Suivant),
        new EtapeTutoriel("SE DÉPLACER", "Téléporte-toi",
            "1. Pousse le joystick DROIT vers l'avant.\n" +
            "2. Un rayon apparaît : vise un cercle turquoise sur le pont.\n" +
            "3. Relâche le joystick : tu y es !",
            EtapeTutoriel.Condition.Deplacement),
        new EtapeTutoriel("SE DÉPLACER", "Tourne sur toi-même",
            "Pousse le joystick DROIT vers la gauche ou vers la droite.\n" +
            "Tu peux aussi tourner la tête et le corps pour de vrai.",
            EtapeTutoriel.Condition.Rotation),
        new EtapeTutoriel("PRENDRE UN OBJET", "Prends la canne",
            "1. Va au support des cannes.\n" +
            "2. Approche ta main du manche.\n" +
            "3. Serre le bouton de CÔTÉ (grip) pour la prendre.\n" +
            "4. Desserre le grip pour la lâcher.",
            EtapeTutoriel.Condition.CannePrise),

        // --- Pages d'instructions ---
        new EtapeTutoriel("INSTRUCTIONS 1/5", "Pêcher à la canne",
            "1. Lance : canne en arrière, puis fouette vers l'avant.\n" +
            "2. Attends la GROSSE vibration (les petites : le poisson goûte).\n" +
            "3. Ferre : un coup sec vers le haut.\n" +
            "4. Autre main sur la manivelle : tourne doucement.\n" +
            "    Ça vibre fort ? Ralentis, sinon le fil casse.\n" +
            "5. Poisson épuisé : lève la canne d'un élan vers l'arrière.",
            EtapeTutoriel.Condition.Page),
        new EtapeTutoriel("INSTRUCTIONS 2/5", "Pêcher à l'arc",
            "1. Prends l'arc d'une main (grip).\n" +
            "2. De l'autre main, prends une flèche et pose-la sur la corde.\n" +
            "3. Recule la main pour tendre la corde et vise un poisson.\n" +
            "4. Desserre le grip pour tirer.\n" +
            "5. Récupère la flèche : grip fermé, petit coup sec vers toi.",
            EtapeTutoriel.Condition.Page),
        new EtapeTutoriel("INSTRUCTIONS 3/5", "Le crochet à main",
            "1. Prends le crochet (grip) : une longue perche avec un crochet au bout.\n" +
            "2. Poisson près de la surface : coup rapide pour l'attraper.\n" +
            "3. Les petits sont faciles, les gros s'échappent : prends-les à la canne.\n" +
            "4. Poisson épuisé au bout de ta ligne : crochète-le pour le sortir de l'eau.",
            EtapeTutoriel.Condition.Page),
        new EtapeTutoriel("INSTRUCTIONS 4/5", "Vendre et gagner",
            "1. Dépose ton poisson dans le seau : il est vendu !\n" +
            "2. Gagne {objectif} (au moins {minimum} poissons).\n" +
            "3. Plus un poisson est rare ou gros, plus il rapporte. Regarde le tableau des prix.\n" +
            "4. Les versions géantes, albinos et dorées valent encore plus.\n" +
            "5. Pour recommencer : garde le bouton Menu de la manette gauche.",
            EtapeTutoriel.Condition.Page),
        new EtapeTutoriel("INSTRUCTIONS 5/5", "La clé et le trésor",
            "1. Achète la clé (2000 $) sur sa caisse : prends-la quand le prix est blanc.\n" +
            "2. Lâchée, elle reste sur ta hanche droite : reprends-la quand tu veux.\n" +
            "3. Ta montre pointe maintenant vers le trésor : flèche et distance.\n" +
            "4. Plonge jusqu'au coffre, tout au fond du trou bleu.\n" +
            "5. Plus tu approches, plus il brille. Mets la clé dans la serrure !",
            EtapeTutoriel.Condition.Page),
    };

    [Header("Textes de l'interface")]
    [SerializeField] TMP_Text titrePanneau;
    [SerializeField] TMP_Text compteur;
    [SerializeField] TMP_Text titreEtape;
    [SerializeField] TMP_Text texteEtape;
    [SerializeField] TMP_Text astuce;
    [Tooltip("Image de l'étape (à droite du texte) ; cachée si l'étape n'a pas d'image")]
    [SerializeField] Image imageEtape;
    [SerializeField] Image barreProgression;   // Image de type « Filled »
    [SerializeField] Button boutonPrecedent;
    [SerializeField] Button boutonSuivant;
    [SerializeField] Button boutonPasser;
    [SerializeField] Button boutonRecommencer;

    [Header("Réglages")]
    [Tooltip("Temps pendant lequel « Bravo ! » reste affiché avant l'étape suivante (s)")]
    [SerializeField] float dureeBravo = 1.2f;
    [Tooltip("Temps d'affichage d'une astuce après une erreur (s)")]
    [SerializeField] float dureeAstuce = 6f;
    [Tooltip("Distance (m) à parcourir pour valider « Marche »")]
    [SerializeField] float distanceDeplacement = 1f;
    [Tooltip("Angle (degrés) à tourner pour valider « Tourne »")]
    [SerializeField] float angleRotation = 25f;
    [Tooltip("Temps minimum (s) pendant lequel une étape reste affichée avant de pouvoir passer (le temps de lire)")]
    [SerializeField] float dureeMinEtape = 3f;
    [Tooltip("Coché = le tutoriel n'est montré qu'une fois sur cet appareil")]
    [SerializeField] bool seSouvenir = false;

    [Header("Événements (sons, effets)")]
    public UnityEvent<int> quandEtapeReussie = new UnityEvent<int>();
    public UnityEvent quandTutorielFini = new UnityEvent();

    const string CleMemoire = "TutorielPecheFait";
    static readonly Color Vert = new Color(0.35f, 0.85f, 0.4f);
    static readonly Color Orange = new Color(1f, 0.65f, 0.2f);

    int etapeActuelle;
    bool modeLibre;
    float finBravo = -1f;
    float finAstuce = -1f;
    float debutEtape;

    // Joueur (pour « Marche » et « Tourne »)
    XROrigin origine;
    Vector3 positionDepart;
    float angleDepart;

    // Objets
    CanneAPeche canne;
    XRGrabInteractable priseCanne, priseArc;
    XRGrabInteractable[] objetsPrenables = new XRGrabInteractable[0];
    float prochaineRecherche;
    readonly HashSet<Appat> appatsEcoutes = new HashSet<Appat>();

    // Plus belle prise et dernières prises (mode libre)
    string meilleurNom;
    float meilleureValeur;
    readonly List<string> dernieresPrises = new List<string>();
    const int NombreDernieresPrises = 4;

    public int EtapeActuelle => etapeActuelle;
    public bool ModeLibre => modeLibre;
    bool EstPage(int i) => i >= 0 && i < etapes.Count && etapes[i].condition == EtapeTutoriel.Condition.Page;
    int PremierePage => etapes.FindIndex(e => e.condition == EtapeTutoriel.Condition.Page);

    void Awake()
    {
        if (boutonPrecedent != null) boutonPrecedent.onClick.AddListener(Precedent);
        if (boutonSuivant != null) boutonSuivant.onClick.AddListener(Suivant);
        if (boutonPasser != null) boutonPasser.onClick.AddListener(Passer);
        if (boutonRecommencer != null) boutonRecommencer.onClick.AddListener(Recommencer);
        foreach (Button b in new[] { boutonPrecedent, boutonSuivant, boutonPasser, boutonRecommencer })
        {
            TMP_Text t = b != null ? b.GetComponentInChildren<TMP_Text>(true) : null;
            if (t == null) continue;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true;
            t.fontSizeMin = 16f;
            t.fontSizeMax = Mathf.Max(16f, t.fontSize);
        }
        if (texteEtape != null)
        {
            // Les pages ont plus de lignes : le texte rétrécit tout seul pour tenir.
            texteEtape.enableAutoSizing = true;
            texteEtape.fontSizeMax = texteEtape.fontSize;
            texteEtape.fontSizeMin = Mathf.Min(20f, texteEtape.fontSize);
        }
    }

    void OnEnable() => Poisson.PoissonLivre += PoissonLivre;
    void OnDisable() => Poisson.PoissonLivre -= PoissonLivre;

    void Start()
    {
        bool dejaFait = seSouvenir && PlayerPrefs.GetInt(CleMemoire, 0) == 1;
        if (dejaFait) PasserEnModeLibre(false);
        else AllerA(0);
    }

    void Update()
    {
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
        // Test sans casque : N = étape suivante (seulement dans l'éditeur).
        if (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame && !modeLibre && finBravo < 0f)
        {
            if (EstPage(etapeActuelle)) Suivant();
            else Reussir(etapeActuelle);
        }
#endif
        ChercherObjets();
        EcouterNouveauxAppats();

        if (!modeLibre && finBravo < 0f && etapeActuelle < etapes.Count &&
            Time.time - debutEtape >= dureeMinEtape && ConditionRemplie(etapes[etapeActuelle].condition))
            Reussir(etapeActuelle);

        if (finBravo > 0f && Time.time >= finBravo)
        {
            finBravo = -1f;
            AllerOuTerminer(etapeActuelle + 1);
        }

        if (finAstuce > 0f && Time.time >= finAstuce)
        {
            finAstuce = -1f;
            if (astuce != null) astuce.text = "";
        }

        if (modeLibre) AfficherModeLibre();
    }

    // ---------- Conditions « qu'on regarde » ----------

    bool ConditionRemplie(EtapeTutoriel.Condition c)
    {
        switch (c)
        {
            case EtapeTutoriel.Condition.Deplacement:
                if (origine == null) return false;
                Vector3 d = origine.Camera != null ? origine.Camera.transform.position - positionDepart : Vector3.zero;
                d.y = 0f;
                return d.magnitude >= distanceDeplacement;
            case EtapeTutoriel.Condition.Rotation:
                return origine != null && Mathf.Abs(Mathf.DeltaAngle(angleDepart, origine.transform.eulerAngles.y)) >= angleRotation;
            case EtapeTutoriel.Condition.ObjetPris:
                foreach (XRGrabInteractable g in objetsPrenables)
                    if (TenuParUneMain(g)) return true;
                return false;
            case EtapeTutoriel.Condition.CannePrise:
                return TenuParUneMain(priseCanne); // une main, pas le support (socket)
            case EtapeTutoriel.Condition.LigneALEau:
                return AppatALEau();
            case EtapeTutoriel.Condition.ArcPris:
                return TenuParUneMain(priseArc);
            default:
                return false; // Suivant, Page et les événements de pêche
        }
    }

    // La canne et l'arc apparaissent au lancement du jeu : on les cherche une fois par seconde.
    void ChercherObjets()
    {
        if (Time.time < prochaineRecherche) return;
        prochaineRecherche = Time.time + 1f;

        if (origine == null)
        {
            origine = FindAnyObjectByType<XROrigin>();
            MemoriserPositionJoueur();
        }
        if (canne == null)
        {
            canne = FindAnyObjectByType<CanneAPeche>();
            if (canne != null) priseCanne = canne.GetComponent<XRGrabInteractable>();
        }
        if (priseArc == null)
        {
            Arc arc = FindAnyObjectByType<Arc>();
            if (arc != null) priseArc = arc.GetComponent<XRGrabInteractable>();
        }
        objetsPrenables = FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None);
    }

    void MemoriserPositionJoueur()
    {
        if (origine == null) return;
        positionDepart = origine.Camera != null ? origine.Camera.transform.position : origine.transform.position;
        angleDepart = origine.transform.eulerAngles.y;
    }

    // Vrai seulement si une MAIN tient l'objet. Un support (XRSocketInteractor) qui garde l'objet ne compte pas.
    static bool TenuParUneMain(XRGrabInteractable g)
    {
        if (g == null || !g.isSelected) return false;
        foreach (IXRSelectInteractor i in g.interactorsSelecting)
            if (!(i is XRSocketInteractor)) return true;
        return false;
    }

    static bool AppatALEau()
    {
        foreach (Appat a in Appat.Actifs)
            if (a != null && a.EstDansLEau) return true;
        return false;
    }

    // ---------- Événements du jeu ----------

    void EcouterNouveauxAppats()
    {
        foreach (Appat a in Appat.Actifs)
        {
            if (a == null || appatsEcoutes.Contains(a)) continue;
            appatsEcoutes.Add(a);
            a.quandMord.AddListener(() => Evenement(EtapeTutoriel.Condition.Morsure));
            a.quandFerre.AddListener(() => Evenement(EtapeTutoriel.Condition.Ferre));
            a.quandEpuise.AddListener(() => Evenement(EtapeTutoriel.Condition.Epuise));
            a.quandRamene.AddListener(() => Evenement(EtapeTutoriel.Condition.Ramene));
            // Astuces : aussi utiles pendant la pêche libre.
            a.quandRate.AddListener(() => Astuce("Raté ! Ferre juste après la GROSSE vibration, pas pendant les petites."));
            a.quandRupture.AddListener(() => Astuce("Le fil a cassé : trop de tension ! Mouline plus doucement quand ça vibre fort."));
        }
    }

    void PoissonLivre(Poisson p)
    {
        if (p != null && p.Valeur > meilleureValeur)
        {
            meilleureValeur = p.Valeur;
            meilleurNom = p.NomAffiche;
        }
        if (p != null)
        {
            dernieresPrises.Insert(0, $"{p.NomAffiche}  ·  {p.Valeur:0} $" + (p.EstRare ? "  (rare !)" : ""));
            if (dernieresPrises.Count > NombreDernieresPrises) dernieresPrises.RemoveAt(dernieresPrises.Count - 1);
        }
        Evenement(EtapeTutoriel.Condition.Livre);
    }

    // (Pour des étapes de pêche ajoutées dans l'Inspector : un événement valide son étape dans la partie en cours.)
    void Evenement(EtapeTutoriel.Condition c)
    {
        if (modeLibre || etapeActuelle >= etapes.Count) return;
        int index = etapes.FindIndex(e => e.condition == c);
        if (index < 0 || index < etapeActuelle) return;
        if (etapes[index].chapitre != etapes[etapeActuelle].chapitre) return;
        etapeActuelle = index;
        Reussir(index);
    }

    void Astuce(string message)
    {
        if (astuce == null) return;
        astuce.color = Orange;
        astuce.text = message;
        finAstuce = Time.time + dureeAstuce;
    }

    // ---------- Affichage ----------

    void Reussir(int index)
    {
        quandEtapeReussie?.Invoke(index);
        if (titreEtape != null) { titreEtape.text = "Bravo !"; titreEtape.color = Vert; }
        if (barreProgression != null) barreProgression.fillAmount = (index + 1f) / etapes.Count;
        if (boutonSuivant != null) boutonSuivant.gameObject.SetActive(false);
        if (boutonPrecedent != null) boutonPrecedent.gameObject.SetActive(false);
        finBravo = Time.time + dureeBravo;
    }

    void AllerOuTerminer(int index)
    {
        if (index >= etapes.Count) PasserEnModeLibre(true);
        else AllerA(index);
    }

    void AllerA(int index)
    {
        modeLibre = false;
        finBravo = -1f;
        etapeActuelle = Mathf.Clamp(index, 0, etapes.Count - 1);
        debutEtape = Time.time;
        EtapeTutoriel e = etapes[etapeActuelle];
        bool page = EstPage(etapeActuelle);

        // « Marche » et « Tourne » se mesurent à partir d'ici.
        if (e.condition == EtapeTutoriel.Condition.Deplacement || e.condition == EtapeTutoriel.Condition.Rotation)
            MemoriserPositionJoueur();

        if (titrePanneau != null) titrePanneau.text = string.IsNullOrEmpty(e.chapitre) ? "TUTORIEL" : e.chapitre;
        if (compteur != null) compteur.text = $"{etapeActuelle + 1} / {etapes.Count}";
        if (titreEtape != null) { titreEtape.text = e.titre; titreEtape.color = Color.white; }
        if (texteEtape != null) texteEtape.text = Remplir(e.texte);
        if (barreProgression != null) barreProgression.fillAmount = (float)etapeActuelle / etapes.Count;
        AfficherImage(e.image);

        bool dernierePage = page && etapeActuelle == etapes.Count - 1;
        Bouton(boutonSuivant, e.condition == EtapeTutoriel.Condition.Suivant || page, dernierePage ? "Terminer" : "Suivant");
        Bouton(boutonPrecedent, page && EstPage(etapeActuelle - 1), "Précédent");
        if (boutonPasser != null) boutonPasser.gameObject.SetActive(true);
    }

    void AfficherImage(Sprite sprite)
    {
        if (imageEtape == null) return;
        imageEtape.sprite = sprite;
        imageEtape.gameObject.SetActive(sprite != null);
    }

    static void Bouton(Button b, bool visible, string texte)
    {
        if (b == null) return;
        b.gameObject.SetActive(visible);
        TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
        if (t != null) t.text = texte;
    }

    // Remplace {objectif} et {minimum} par l'objectif du carnet.
    static string Remplir(string texte)
    {
        CarnetPeche carnet = CarnetPeche.Instance;
        string objectif = carnet == null ? "assez d'argent"
            : carnet.ObjectifArgent > 0f ? $"{carnet.ObjectifArgent:0} $"
            : carnet.ObjectifNombre > 0 ? $"{carnet.ObjectifNombre} poissons" : "assez d'argent";
        string minimum = carnet != null && carnet.ObjectifNombre > 0 ? carnet.ObjectifNombre.ToString() : "quelques";
        return texte.Replace("{objectif}", objectif).Replace("{minimum}", minimum);
    }

    void PasserEnModeLibre(bool vientDeFinir)
    {
        modeLibre = true;
        finBravo = -1f;
        if (seSouvenir) { PlayerPrefs.SetInt(CleMemoire, 1); PlayerPrefs.Save(); }
        if (titrePanneau != null) titrePanneau.text = "CARNET DE PÊCHE";
        if (compteur != null) compteur.text = "";
        if (titreEtape != null)
        {
            titreEtape.text = vientDeFinir ? "À toi de jouer !" : "Pêche libre";
            titreEtape.color = Vert;
        }
        if (barreProgression != null) barreProgression.fillAmount = 0f;
        AfficherImage(null);
        Bouton(boutonSuivant, PremierePage >= 0, "Instructions");
        Bouton(boutonPrecedent, false, "Précédent");
        if (boutonPasser != null) boutonPasser.gameObject.SetActive(false);
        if (vientDeFinir) quandTutorielFini?.Invoke();
        AfficherModeLibre();
    }

    void AfficherModeLibre()
    {
        CarnetPeche carnet = CarnetPeche.Instance;
        string texte;
        if (carnet == null)
        {
            texte = "Attrape des poissons et dépose-les dans le seau pour les vendre.";
        }
        else
        {
            string objectif = carnet.ObjectifArgent > 0f
                ? $"{carnet.ValeurTotale:0} / {carnet.ObjectifArgent:0} $" +
                  (carnet.ObjectifNombre > 0 ? $"   ({carnet.NombreTotal} / {carnet.ObjectifNombre} poissons min.)" : "")
                : carnet.ObjectifNombre > 0 ? $"{carnet.NombreTotal} / {carnet.ObjectifNombre} poissons" : $"{carnet.Progression * 100f:0} %";
            texte = $"Objectif : {objectif}";
            if (barreProgression != null) barreProgression.fillAmount = carnet.Progression;
        }
        if (!string.IsNullOrEmpty(meilleurNom))
            texte += $"\nPlus belle prise : {meilleurNom} ({meilleureValeur:0} $)";
        if (dernieresPrises.Count > 0)
            texte += "\n\nDernières prises :\n" + string.Join("\n", dernieresPrises);
        else
            texte += "\n\nLance ta ligne ! Tes prises s'afficheront ici.";
        if (texteEtape != null) texteEtape.text = texte;
    }

    // ---------- Boutons ----------

    public void Suivant()
    {
        if (modeLibre)
        {
            // En mode libre, ce bouton s'appelle « Instructions » : on relit les pages.
            int page = PremierePage;
            if (page >= 0) AllerA(page);
            return;
        }
        if (finBravo > 0f || etapeActuelle >= etapes.Count) return;
        EtapeTutoriel.Condition c = etapes[etapeActuelle].condition;
        if (c == EtapeTutoriel.Condition.Page)
        {
            quandEtapeReussie?.Invoke(etapeActuelle);
            AllerOuTerminer(etapeActuelle + 1);   // les pages passent tout de suite
        }
        else if (c == EtapeTutoriel.Condition.Suivant)
        {
            Reussir(etapeActuelle);
        }
    }

    public void Precedent()
    {
        if (modeLibre || !EstPage(etapeActuelle - 1)) return;
        AllerA(etapeActuelle - 1);
    }

    public void Passer() => PasserEnModeLibre(false);

    public void Recommencer()
    {
        if (seSouvenir) PlayerPrefs.DeleteKey(CleMemoire);
        finAstuce = -1f;
        if (astuce != null) astuce.text = "";
        AllerA(0);
    }
}
