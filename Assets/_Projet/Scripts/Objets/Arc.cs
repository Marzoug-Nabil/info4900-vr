using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Arc.
/// - Une main tient l'arc (grip sur la poignée).
/// - L'autre main prend une flèche et approche sa queue de la corde : la flèche s'encoche.
/// - Reculer la main pour tendre la corde, relâcher le grip pour tirer.
///   La flèche reste reliée à cette main par une corde (voir Fleche : rappel et rattrapage).
/// - Pendant la tension, ViseurArc montre la trajectoire et le point d'impact (ajouté automatiquement).
/// Repère local : origine = poignée, +Z = direction du tir, +Y = haut. La corde est derrière (-Z).
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class Arc : MonoBehaviour
{
    [Header("Corde (positions locales)")]
    public Vector3 attacheHaut = new Vector3(0f, 0.6f, -0.1f);
    public Vector3 attacheBas = new Vector3(0f, -0.6f, -0.1f);
    public Vector3 encocheRepos = new Vector3(0f, 0f, -0.1f);
    public LineRenderer corde;              // espace local
    [Tooltip("Os du modèle qui déforme la corde (optionnel).")]
    public Transform osCorde;

    [Header("Tir")]
    public float tensionMax = 0.6f;
    public float vitesseMax = 45f;
    [Tooltip("Distance entre la queue de la flèche et la corde pour l'encocher.")]
    public float distanceEncoche = 0.15f;
    public float tensionMinTir = 0.08f;

    XRGrabInteractable grab;
    Fleche flecheEncochee;
    float tension;
    float prochaineVibration;

    Vector3 Encoche => encocheRepos + Vector3.back * tension;

    // Pour le viseur (ViseurArc).
    public Fleche FlecheEncochee => flecheEncochee;
    public float Tension01 => tensionMax > 0f ? tension / tensionMax : 0f;
    /// Vitesse que la flèche aurait si on la lâchait maintenant.
    public Vector3 VitesseTir => transform.forward * (vitesseMax * Tension01);

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        corde.useWorldSpace = false;
        corde.positionCount = 3;
        if (GetComponent<ViseurArc>() == null) gameObject.AddComponent<ViseurArc>();
        // Lâché : la vitesse de la main, sans l'amplifier (×1,5 avant) ni la lisser trop longtemps.
        grab.throwVelocityScale = 1f;
        grab.throwSmoothingDuration = 0.1f;
        // Lâché : plus enfant du râtelier (voir CanneAPeche : le bateau qui bouge fausse la chute).
        grab.retainTransformParent = false;
        grab.selectExited.AddListener(_ => transform.SetParent(null, true));
    }

    void LateUpdate()
    {
        if (flecheEncochee != null)
            SuivreMain();
        else if (grab.isSelected)
            ChercherFleche();

        DessinerCorde();
    }

    void ChercherFleche()
    {
        Vector3 encoche = transform.TransformPoint(encocheRepos);
        foreach (var f in Fleche.Toutes)
        {
            if (!f.EstTenue || f.EstEncochee) continue;
            if (Vector3.Distance(f.queue.position, encoche) > distanceEncoche) continue;

            flecheEncochee = f;
            f.Encocher(this);
            foreach (var c in GetComponentsInChildren<Collider>())
                foreach (var cf in f.Colliders)
                    Physics.IgnoreCollision(c, cf);
            Haptique.Vibrer(f.MainQuiTient, 0.3f, 0.05f);
            Sons.Jouer("ArcEncoche", f.queue.position, 0.8f);
            return;
        }
    }

    void SuivreMain()
    {
        var main = flecheEncochee.MainQuiTient;
        if (main == null || !grab.isSelected)
        {
            Desencocher();
            return;
        }

        Vector3 local = transform.InverseTransformPoint(main.GetAttachTransform(flecheEncochee.Grab).position);
        float zQueue = local.z - flecheEncochee.DistancePriseQueue;

        // Main trop loin de l'axe de la corde : on désencoche.
        if (new Vector2(local.x, local.y).magnitude > 0.3f || zQueue > 0.15f)
        {
            Desencocher();
            return;
        }

        tension = Mathf.Clamp(encocheRepos.z - zQueue, 0f, tensionMax);
        flecheEncochee.Placer(transform.TransformPoint(Encoche), transform.rotation);

        if (Time.time >= prochaineVibration && tension > 0.02f)
        {
            prochaineVibration = Time.time + 0.06f;
            float k = tension / tensionMax;
            Haptique.Vibrer(main, 0.05f + 0.25f * k, 0.05f);
            Haptique.Vibrer(grab.firstInteractorSelecting, 0.03f + 0.1f * k, 0.05f);
        }
    }

    /// Appelé par la flèche quand la main la lâche.
    public void FlecheRelachee(Fleche f)
    {
        if (f != flecheEncochee) return;
        float t = tension;
        flecheEncochee = null;
        tension = 0f;

        if (t >= tensionMinTir)
        {
            f.Tirer(transform.forward * (vitesseMax * t / tensionMax));
            Haptique.Vibrer(grab.firstInteractorSelecting, 0.6f, 0.1f);
            Sons.Jouer("ArcTir", transform.position, 0.5f + 0.5f * t / tensionMax);
        }
        else
        {
            f.Desencocher();
        }
    }

    /// Bouton de réinitialisation : la flèche encochée est libérée sans être tirée.
    public void Reinitialiser() => Desencocher();

    void Desencocher()
    {
        if (flecheEncochee != null) flecheEncochee.Desencocher();
        flecheEncochee = null;
        tension = 0f;
    }

    void DessinerCorde()
    {
        corde.SetPosition(0, attacheHaut);
        corde.SetPosition(1, Encoche);
        corde.SetPosition(2, attacheBas);
        if (osCorde != null) osCorde.position = transform.TransformPoint(Encoche);
    }
}
