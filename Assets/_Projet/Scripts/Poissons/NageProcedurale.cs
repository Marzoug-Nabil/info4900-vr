using System.Collections.Generic;
using UnityEngine;

// Nage « par le code » pour les modèles qui ont un squelette mais pas d'animation (ex. pack Pixit3D).
//  - Style Poisson : la colonne ondule de la tête à la queue, et le corps se courbe dans les virages.
//  - Style Tentacules (pieuvre, seiche) : les tentacules s'ouvrent et se referment, comme une pieuvre qui nage.
// Plus il nage vite, plus il bat de la queue. Ne fait rien si le modèle a déjà une vraie animation.
// Ajouté aux prefabs par le menu Outils > Nabil > 17.
[DisallowMultipleComponent]
public class NageProcedurale : MonoBehaviour
{
    public enum Style { Poisson, Tentacules }

    [SerializeField] Style style = Style.Poisson;
    [Tooltip("Angle total (degrés) de la queue (ou des tentacules) à vitesse normale")]
    [SerializeField] float amplitude = 30f;
    [Tooltip("Battements par seconde à vitesse normale")]
    [SerializeField] float frequence = 2.5f;
    [Tooltip("Retard de l'onde entre deux os (radians) : la vague part de la tête vers la queue")]
    [SerializeField] float retardOnde = 0.7f;
    [Tooltip("Vitesse (m/s) considérée comme « normale »")]
    [SerializeField] float vitesseNormale = 0.4f;
    [Tooltip("Largeur (en fraction de la longueur) pour garder seulement les os du milieu (colonne), pas les nageoires")]
    [SerializeField] float largeurColonne = 0.2f;
    [Tooltip("Courbure du corps dans les virages (degrés au total)")]
    [SerializeField] float courbureVirage = 15f;

    Transform[] os = new Transform[0];
    Quaternion[] repos;
    int[] niveau;          // tentacules : distance (en os) depuis le corps
    Vector3[] axes;        // tentacules : axe d'ouverture de chaque os (dans l'espace du parent)
    float phase, courbure, lacetPrecedent;
    Vector3 positionPrecedente;
    float tempsCumule;
    Poisson poisson;
    Renderer rendu;

    void Awake()
    {
        poisson = GetComponent<Poisson>();
        rendu = GetComponentInChildren<SkinnedMeshRenderer>();
        // Le modèle a déjà une vraie animation : on ne touche à rien.
        Animator a = GetComponentInChildren<Animator>();
        if (a != null && a.runtimeAnimatorController != null && a.runtimeAnimatorController.animationClips.Length > 0)
        {
            enabled = false;
            return;
        }
        if (style == Style.Tentacules) TrouverTentacules(); else TrouverColonne();
        if (os.Length < 2) enabled = false;
        positionPrecedente = transform.position;
        lacetPrecedent = transform.eulerAngles.y;
        phase = Random.Range(0f, Mathf.PI * 2f); // les poissons ne battent pas tous en même temps
    }

    HashSet<Transform> TousLesOs()
    {
        var tous = new HashSet<Transform>();
        foreach (SkinnedMeshRenderer smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            foreach (Transform b in smr.bones)
                if (b != null) tous.Add(b);
        return tous;
    }

    // Os de la colonne, rangés de la tête (devant, +Z) à la queue.
    void TrouverColonne()
    {
        HashSet<Transform> tous = TousLesOs();
        if (tous.Count < 2) return;

        float min = float.MaxValue, max = float.MinValue;
        foreach (Transform b in tous)
        {
            float z = transform.InverseTransformPoint(b.position).z;
            min = Mathf.Min(min, z);
            max = Mathf.Max(max, z);
        }
        float longueur = Mathf.Max(0.0001f, max - min);

        var colonne = new List<Transform>();
        foreach (Transform b in tous)
        {
            Vector3 p = transform.InverseTransformPoint(b.position);
            if (Mathf.Abs(p.x) <= largeurColonne * longueur) colonne.Add(b);
        }
        colonne.Sort((x, y) => transform.InverseTransformPoint(y.position).z.CompareTo(transform.InverseTransformPoint(x.position).z));

        os = colonne.ToArray();
        repos = new Quaternion[os.Length];
        for (int i = 0; i < os.Length; i++) repos[i] = os[i].localRotation;
    }

    // Tous les os sauf la racine ; chaque os s'ouvre / se ferme autour d'un axe qui l'éloigne du centre du corps.
    void TrouverTentacules()
    {
        HashSet<Transform> tous = TousLesOs();
        if (tous.Count < 2) return;

        Vector3 centre = Vector3.zero;
        foreach (Transform b in tous) centre += b.position;
        centre /= tous.Count;

        var liste = new List<Transform>();
        var niveaux = new List<int>();
        var lesAxes = new List<Vector3>();
        foreach (Transform b in tous)
        {
            if (b.parent == null || !tous.Contains(b.parent)) continue; // racine : le corps ne bouge pas
            int n = 0;
            for (Transform t = b.parent; t != null && tous.Contains(t); t = t.parent) n++;

            Vector3 dir = b.position - b.parent.position;
            Vector3 radial = b.position - centre;
            Vector3 axe = Vector3.Cross(dir, radial);
            if (axe.sqrMagnitude < 1e-8f) axe = Vector3.Cross(dir, transform.forward);
            if (axe.sqrMagnitude < 1e-8f) axe = transform.right;

            liste.Add(b);
            niveaux.Add(n);
            lesAxes.Add(b.parent.InverseTransformDirection(axe.normalized));
        }
        os = liste.ToArray();
        niveau = niveaux.ToArray();
        axes = lesAxes.ToArray();
        repos = new Quaternion[os.Length];
        for (int i = 0; i < os.Length; i++) repos[i] = os[i].localRotation;
    }

    void LateUpdate()
    {
        tempsCumule += Time.deltaTime;
        if (poisson != null && !poisson.CalculeCetteImage) return; // loin ou hors de vue
        if (rendu != null && !rendu.isVisible) return; // personne ne voit les os bouger
        float dt = Mathf.Min(tempsCumule, 0.1f);
        tempsCumule = 0f;
        if (dt <= 0f || os.Length < 2) return;

        float vitesse = Vector3.Distance(transform.position, positionPrecedente) / dt;
        positionPrecedente = transform.position;
        float effort = Mathf.Clamp(vitesse / Mathf.Max(0.01f, vitesseNormale), 0.4f, 3f);

        if (style == Style.Tentacules)
        {
            // Pieuvre : battements lents et amples, l'onde descend le long des tentacules.
            phase += dt * frequence * 0.5f * effort * Mathf.PI * 2f;
            for (int i = 0; i < os.Length; i++)
            {
                float angle = amplitude * 0.5f * Mathf.Sin(phase - niveau[i] * retardOnde);
                os[i].localRotation = Quaternion.AngleAxis(angle, axes[i]) * repos[i];
            }
            return;
        }

        phase += dt * frequence * effort * Mathf.PI * 2f;

        // Le corps se courbe du côté où il tourne.
        float lacet = transform.eulerAngles.y;
        float vitesseLacet = Mathf.DeltaAngle(lacetPrecedent, lacet) / dt;
        lacetPrecedent = lacet;
        float courbureVoulue = Mathf.Clamp(vitesseLacet / 90f, -1f, 1f) * courbureVirage;
        courbure = Mathf.Lerp(courbure, courbureVoulue, 1f - Mathf.Exp(-5f * dt));

        // Chaque os tourne un peu ; ça s'additionne le long de la colonne. Presque rien à la tête, plus vers la queue.
        Vector3 hautMonde = transform.up;
        int n = os.Length;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / (n - 1);
            float angle = amplitude / n * (0.2f + 1.6f * t) * Mathf.Sin(phase - i * retardOnde)
                        - courbure / n;
            Vector3 axe = os[i].parent != null ? os[i].parent.InverseTransformDirection(hautMonde) : hautMonde;
            os[i].localRotation = Quaternion.AngleAxis(angle, axe) * repos[i];
        }
    }

    void OnDisable()
    {
        if (repos == null) return;
        for (int i = 0; i < os.Length; i++)
            if (os[i] != null) os[i].localRotation = repos[i];
    }
}
