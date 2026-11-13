using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Canne à pêche.
/// - Grip sur le manche : prendre la canne.
/// - Gâchette enfoncée : le doigt bloque la ligne. Faire le geste de lancer et RELÂCHER la gâchette
///   pendant le mouvement vers l'avant : la ligne part.
/// - Autre main : grip sur la manivelle du moulinet et faire des cercles pour ramener la ligne.
/// La tige plie (ressort) et le flotteur se balance comme un pendule.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class CanneAPeche : MonoBehaviour
{
    [Header("Références")]
    public Transform baseTige;          // haut du manche
    public Transform bout;              // bout de la canne sans flexion
    public Rigidbody flotteur;
    public LineRenderer ligne;          // espace local
    public LineRenderer tige;           // espace local
    public XRSimpleInteractable zoneManivelle;
    public Transform axeManivelle;      // tourne autour de son axe X local

    [Header("Flexion de la tige")]
    public float raideur = 150f;
    public float amortissement = 6f;
    public float flexionMax = 0.5f;

    [Header("Lancer")]
    [Tooltip("Multiplie la vitesse du flotteur au moment où on relâche la gâchette.")]
    public float multiplicateurLancer = 1.6f;
    public float longueurRepos = 0.5f;
    public float longueurMax = 20f;

    [Header("Moulinet")]
    public float metresParTour = 0.8f;

    enum Etat { Repos, Pret, Lance, Recuperation }
    Etat etat = Etat.Repos;
    float longueur;

    XRGrabInteractable grab;
    Vector3 boutFlex, vitesseFlex, boutFlexPrecedent, vitesseBoutFlex;

    IXRSelectInteractor mainManivelle;
    float angleManivelle, angleMainPrecedent, degresDepuisVibration;

    const int PointsLigne = 20;
    const int PointsTige = 12;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        grab.activated.AddListener(GachetteEnfoncee);
        grab.deactivated.AddListener(GachetteRelachee);
        grab.selectEntered.AddListener(CannePrise);
        grab.selectExited.AddListener(CanneLachee);

        zoneManivelle.selectEntered.AddListener(ManivellePrise);
        zoneManivelle.selectExited.AddListener(ManivelleLachee);
        zoneManivelle.enabled = false; // la manivelle marche seulement quand la canne est tenue

        // Le flotteur vit indépendamment de la canne pendant le jeu.
        flotteur.transform.SetParent(null, true);
        var colliderFlotteur = flotteur.GetComponent<Collider>();
        foreach (var c in GetComponentsInChildren<Collider>())
            Physics.IgnoreCollision(c, colliderFlotteur);

        ligne.useWorldSpace = false;
        ligne.positionCount = PointsLigne;
        tige.useWorldSpace = false;
        tige.positionCount = PointsTige;

        boutFlex = boutFlexPrecedent = bout.position;
        longueur = longueurRepos;
        flotteur.isKinematic = false;
        flotteur.position = bout.position + Vector3.down * longueurRepos;
    }

    void OnDestroy()
    {
        if (flotteur != null) Destroy(flotteur.gameObject);
    }

    // ---------- Événements XR ----------

    void CannePrise(SelectEnterEventArgs args) => zoneManivelle.enabled = true;

    void CanneLachee(SelectExitEventArgs args)
    {
        zoneManivelle.enabled = false;
        if (etat == Etat.Pret) etat = Etat.Repos;
    }

    void GachetteEnfoncee(ActivateEventArgs args)
    {
        if (etat == Etat.Repos) etat = Etat.Pret;
    }

    void GachetteRelachee(DeactivateEventArgs args)
    {
        if (etat != Etat.Pret) return;
        etat = Etat.Lance;
        flotteur.linearVelocity *= multiplicateurLancer;
        Haptique.Vibrer(args.interactorObject, 0.3f, 0.05f);
    }

    void ManivellePrise(SelectEnterEventArgs args)
    {
        mainManivelle = args.interactorObject;
        angleMainPrecedent = AngleMain();
    }

    void ManivelleLachee(SelectExitEventArgs args) => mainManivelle = null;

    // ---------- Boucle ----------

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Flexion : le bout simulé suit le vrai bout avec un ressort amorti (en petits pas pour rester stable).
        int pas = Mathf.CeilToInt(dt / 0.005f);
        float h = dt / pas;
        Vector3 cible = bout.position;
        for (int i = 0; i < pas; i++)
        {
            Vector3 acceleration = (cible - boutFlex) * raideur - vitesseFlex * amortissement;
            vitesseFlex += acceleration * h;
            boutFlex += vitesseFlex * h;
        }
        Vector3 ecart = boutFlex - cible;
        if (ecart.magnitude > flexionMax) boutFlex = cible + ecart.normalized * flexionMax;

        vitesseBoutFlex = (boutFlex - boutFlexPrecedent) / dt;
        boutFlexPrecedent = boutFlex;

        TournerManivelle();
    }

    void FixedUpdate()
    {
        // Bobine libre : la ligne sort tant que le flotteur s'éloigne.
        if (etat == Etat.Lance)
        {
            float d = Vector3.Distance(flotteur.position, boutFlex);
            longueur = Mathf.Min(Mathf.Max(longueur, d), longueurMax);
        }
        ContraindreLigne();
    }

    void LateUpdate()
    {
        DessinerTige();
        DessinerLigne();
    }

    // ---------- Moulinet ----------

    void TournerManivelle()
    {
        if (mainManivelle == null) return;

        float angle = AngleMain();
        float delta = Mathf.DeltaAngle(angleMainPrecedent, angle);
        angleMainPrecedent = angle;
        if (Mathf.Abs(delta) > 90f) return; // saut bizarre (main trop proche de l'axe)

        angleManivelle += delta;
        axeManivelle.localRotation = Quaternion.Euler(angleManivelle, 0f, 0f);

        if (etat == Etat.Lance) etat = Etat.Recuperation; // tourner referme la bobine
        if (etat != Etat.Recuperation) return;

        longueur -= Mathf.Abs(delta) / 360f * metresParTour;

        degresDepuisVibration += Mathf.Abs(delta);
        if (degresDepuisVibration >= 90f)
        {
            degresDepuisVibration = 0f;
            Haptique.Vibrer(mainManivelle, 0.15f, 0.03f);
        }

        if (longueur <= longueurRepos)
        {
            longueur = longueurRepos;
            etat = Etat.Repos;
            Haptique.Vibrer(mainManivelle, 0.5f, 0.1f);
        }
    }

    /// Angle de la main autour de l'axe de la manivelle (axe X de la canne).
    float AngleMain()
    {
        Vector3 main = mainManivelle.GetAttachTransform(zoneManivelle).position;
        Vector3 v = main - axeManivelle.position;
        return Mathf.Atan2(Vector3.Dot(v, transform.forward), Vector3.Dot(v, transform.up)) * Mathf.Rad2Deg;
    }

    // ---------- Ligne ----------

    /// La ligne agit comme une corde : le flotteur ne peut pas aller plus loin que « longueur ».
    void ContraindreLigne()
    {
        Vector3 versFlotteur = flotteur.position - boutFlex;
        float d = versFlotteur.magnitude;
        if (d <= longueur || d < 0.0001f) return;

        Vector3 dir = versFlotteur / d;
        flotteur.position = boutFlex + dir * longueur;

        // Enlève la vitesse qui éloigne le flotteur du bout (en tenant compte du mouvement du bout).
        float sortante = Vector3.Dot(flotteur.linearVelocity - vitesseBoutFlex, dir);
        if (sortante > 0f) flotteur.linearVelocity -= dir * sortante;
    }

    void DessinerTige()
    {
        Vector3 p0 = baseTige.position;
        Vector3 p1 = p0 + (bout.position - p0) * 0.6f; // la base reste droite
        Vector3 p2 = boutFlex;
        for (int i = 0; i < PointsTige; i++)
        {
            float t = i / (PointsTige - 1f);
            tige.SetPosition(i, transform.InverseTransformPoint(Bezier(p0, p1, p2, t)));
        }
    }

    void DessinerLigne()
    {
        Vector3 a = boutFlex;
        Vector3 b = flotteur.transform.position;
        float d = Vector3.Distance(a, b);
        float mou = Mathf.Max(0f, longueur - d);
        float creux = Mathf.Min(Mathf.Sqrt(mou * d) * 0.5f, 3f);

        for (int i = 0; i < PointsLigne; i++)
        {
            float t = i / (PointsLigne - 1f);
            Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (creux * 4f * t * (1f - t));
            ligne.SetPosition(i, transform.InverseTransformPoint(p));
        }
    }

    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }
}
