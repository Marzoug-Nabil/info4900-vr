using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Filet accroché à la taille du joueur (flanc gauche). Un poisson qui pend à un crochet (court ou long),
/// ou décroché à la main de la canne ou de la flèche (PrisePoisson), et qu'on amène dans le filet y est rangé ; sa valeur (TablePrix) s'ajoute au total affiché au-dessus.
///  - On peut le prendre à la main : tenu au-dessus du bac (ZoneDepotPoissons) ou du seau (SeauVente),
///    il se vide un poisson à la fois, et c'est le bac qui le compte / le vend.
///  - Lâché, il revient tout de suite à la taille : on ne peut pas s'en séparer.
///  - Si le joueur se noie (ApneeJoueur.Noyade), les poissons sont perdus.
/// Le prefab se crée avec Outils > Issa > Créer le crochet court et le filet.
/// </summary>
[RequireComponent(typeof(Collider))]
public class Filet : MonoBehaviour
{
    [Tooltip("Position par rapport aux yeux, dans le sens du corps (m) : x < 0 = à gauche, y = vers le bas, z = devant.")]
    [SerializeField] Vector3 decalage = new Vector3(-0.25f, -0.6f, 0.05f);
    [Tooltip("Vitesse à laquelle la taille suit la rotation de la tête.")]
    [SerializeField] float suiviRotation = 3f;
    [Tooltip("Où les poissons sont rangés (fond du filet). Vide = cet objet.")]
    [SerializeField] Transform fond;
    [Tooltip("Longueur maximale d'un poisson rangé (m) : les plus gros sont réduits pour tenir dans le filet.")]
    [SerializeField] float tailleMax = 0.2f;

    [Header("Vidage au-dessus du bac")]
    [Tooltip("Temps entre deux poissons qui tombent (s).")]
    [SerializeField] float intervalleVidage = 0.3f;
    [Tooltip("Hauteur maximale au-dessus du bac à laquelle le filet se vide (m).")]
    [SerializeField] float hauteurVidage = 0.8f;

    [Header("Total affiché (même style que le montant du seau)")]
    [SerializeField] TextMeshPro texte;
    [SerializeField] string format = "{0} $";
    [SerializeField] Color couleurNormale = Color.white;
    [SerializeField] Color couleurGain = new Color(1f, 0.85f, 0.2f);

    readonly List<Poisson> poissons = new List<Poisson>();
    readonly Dictionary<Poisson, Vector3> echelles = new Dictionary<Poisson, Vector3>();
    readonly List<Collider> bacs = new List<Collider>();
    XRGrabInteractable grab;
    Transform tete, rig;
    float cap;
    float finGain = -10f;
    float tailleTexte = 1f;
    float prochainVidage;

    /// Valeur totale des poissons rangés (pas encore vendus).
    public int Total { get; private set; }
    public IReadOnlyList<Poisson> Poissons => poissons;

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void OnEnable() => ApneeJoueur.Noyade += Perdre;
    void OnDisable() => ApneeJoueur.Noyade -= Perdre;

    void Start()
    {
        grab = GetComponent<XRGrabInteractable>();
        var origine = FindFirstObjectByType<XROrigin>();
        tete = origine != null ? origine.Camera.transform : Camera.main != null ? Camera.main.transform : null;
        rig = origine != null ? origine.transform : null;
        if (tete != null) cap = CapTete();
        if (texte != null) tailleTexte = texte.transform.localScale.x;

        // Le filet colle au corps : il ne doit ni bloquer ni pousser le joueur.
        if (origine != null)
            foreach (Collider joueur in origine.GetComponentsInChildren<Collider>(true))
                foreach (Collider moi in GetComponentsInChildren<Collider>(true))
                    Physics.IgnoreCollision(joueur, moi);

        foreach (var zone in FindObjectsByType<ZoneDepotPoissons>(FindObjectsSortMode.None)) bacs.Add(zone.GetComponent<Collider>());
        foreach (var seau in FindObjectsByType<SeauVente>(FindObjectsSortMode.None)) bacs.Add(seau.GetComponent<Collider>());
        Afficher();
    }

    void OnTriggerEnter(Collider autre) => Ranger(autre.GetComponentInParent<Poisson>());
    void OnTriggerStay(Collider autre) => Ranger(autre.GetComponentInParent<Poisson>());

    // Seulement les poissons qui pendent à un crochet ou tenus à la main : ceux encore à la ligne ou à la flèche passent sans être pris.
    void Ranger(Poisson poisson)
    {
        if (poisson == null || poisson.EtatActuel == Poisson.Etat.Nage || poissons.Contains(poisson)) return;
        if (poisson.GetComponentInParent<CrochetMain>() == null && !PrisePoisson.VientDUneMain(poisson)) return;
        PrisePoisson.Desactiver(poisson); // la main le lâche

        int valeur = TablePrix.ValeurDe(poisson);
        poissons.Add(poisson);
        echelles[poisson] = poisson.transform.localScale;
        Total += valeur;

        Transform t = poisson.transform;
        t.SetParent(fond != null ? fond : transform, true); // le crochet le lâche (il n'est plus son enfant)
        var rb = poisson.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;
        ActiverCollisions(poisson, false); // ni pris par le bac, ni repris par le crochet

        float longueur = Longueur(poisson);
        if (longueur > tailleMax) t.localScale *= tailleMax / longueur;
        Vector2 place = Random.insideUnitCircle * 0.04f;
        t.localPosition = new Vector3(place.x, 0f, place.y);

        finGain = Time.time + 0.6f;
        Afficher();
        TexteFlottant.Afficher($"+{valeur} $", (texte != null ? texte.transform.position : transform.position) + Vector3.up * 0.05f,
            couleurGain, 0.3f);
    }

    void LateUpdate()
    {
        bool tenu = grab != null && grab.isSelected;
        if (tenu)
        {
            Collider bac = poissons.Count > 0 && Time.time >= prochainVidage ? BacEnDessous() : null;
            if (bac != null)
            {
                Vider(bac.bounds);
                prochainVidage = Time.time + intervalleVidage;
            }
        }
        else if (tete != null)
        {
            // La taille suit le regard avec retard : tourner seulement la tête ne fait pas tourner le corps.
            cap = Mathf.LerpAngle(cap, CapTete(), 1f - Mathf.Exp(-suiviRotation * Time.deltaTime));
            Quaternion corps = Repere * Quaternion.Euler(0f, cap, 0f);
            transform.SetPositionAndRotation(tete.position + corps * decalage, corps); // lâché : revient tout de suite
        }

        if (texte == null) return;
        float gain = Mathf.Clamp01((finGain - Time.time) / 0.6f); // 1 au gain, puis revient à 0
        texte.color = Color.Lerp(couleurNormale, couleurGain, gain);
        texte.transform.localScale = Vector3.one * (tailleTexte * (1f + 0.25f * gain));
        // Face aux yeux, inclinaison comprise : on regarde le filet de haut (le seau, lui, est vu de face).
        if (tete != null)
            texte.transform.rotation = Quaternion.LookRotation(texte.transform.position - tete.position, Vector3.up);
    }

    // Dans le repère du joueur : quand la nage incline le corps, le filet reste à la taille.
    Quaternion Repere => rig != null ? rig.rotation : Quaternion.identity;
    float CapTete() => (Quaternion.Inverse(Repere) * tete.rotation).eulerAngles.y;

    Collider BacEnDessous()
    {
        Vector3 p = transform.position;
        foreach (Collider bac in bacs)
        {
            if (bac == null || !bac.gameObject.activeInHierarchy) continue;
            Bounds b = bac.bounds;
            if (p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z &&
                p.y >= b.min.y && p.y <= b.max.y + hauteurVidage)
                return bac;
        }
        return null;
    }

    // Le dernier poisson rangé tombe dans le bac, qui le compte (et le vend si c'est le seau).
    void Vider(Bounds bac)
    {
        Poisson poisson = Sortir();
        if (poisson != null)
        {
            Total -= TablePrix.ValeurDe(poisson);
            // Sous la poche (hors des colliders du filet), mais jamais sous le fond du bac.
            Vector3 depart = transform.position + Vector3.down * 0.35f;
            depart.y = Mathf.Max(depart.y, bac.center.y);
            poisson.transform.position = depart;
            poisson.LibererPhysique(); // objet physique qui tombe : le bac le détecte à l'entrée
            PrisePoisson.Activer(poisson); // tombé à côté : on peut le ramasser
        }
        if (poissons.Count == 0 || Total < 0) Total = 0;
        Afficher();
    }

    // Noyade : tout ce qu'il y avait dans le filet est perdu.
    void Perdre()
    {
        Poisson poisson;
        while (poissons.Count > 0)
            if ((poisson = Sortir()) != null) poisson.Retirer();
        Total = 0;
        Afficher();
    }

    // Retire le dernier poisson du filet et lui rend sa taille et ses collisions.
    Poisson Sortir()
    {
        Poisson poisson = poissons[poissons.Count - 1];
        poissons.RemoveAt(poissons.Count - 1);
        if (poisson == null) return null;
        if (echelles.TryGetValue(poisson, out Vector3 echelle)) poisson.transform.localScale = echelle;
        echelles.Remove(poisson);
        poisson.transform.SetParent(null, true);
        ActiverCollisions(poisson, true);
        return poisson;
    }

    static void ActiverCollisions(Poisson poisson, bool actif)
    {
        foreach (Collider c in poisson.GetComponentsInChildren<Collider>(true)) c.enabled = actif;
    }

    void Afficher()
    {
        if (texte != null) texte.text = string.Format(format, Total);
    }

    static float Longueur(Poisson poisson)
    {
        Bounds b = default;
        bool trouve = false;
        foreach (Renderer r in poisson.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!trouve) { b = r.bounds; trouve = true; } else b.Encapsulate(r.bounds);
        }
        return trouve ? Mathf.Max(b.size.x, b.size.y, b.size.z) : 0f;
    }
}
