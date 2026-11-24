using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Casier (piège) pour les crustacés. Posé au fond de l'eau, il attire les crabes et homards proches.
// Ceux qui arrivent à l'entrée sont capturés (ils restent dedans, enfants du casier).
// On remonte le casier, puis on le passe au-dessus de la glacière (ZoneDepotPoissons) : les prises sont aspirées.
//
// Pour l'objet que le joueur attrape (Noah) : ce script ne gère pas la prise en main,
// il suffit de le mettre sur l'objet casier.
public class Casier : MonoBehaviour
{
    public static readonly List<Casier> Actifs = new List<Casier>();

    [Header("Règles")]
    [SerializeField] int capacite = 3;
    [Tooltip("Distance à laquelle l'appât attire les crustacés (m)")]
    [SerializeField] float rayonAttraction = 4f;

    [Header("Intérieur")]
    [Tooltip("Où mettre les prises. Vide = le casier lui-même")]
    [SerializeField] Transform interieur;
    [Tooltip("Taille de l'intérieur (m), pour répartir les prises")]
    [SerializeField] Vector3 tailleInterieur = new Vector3(0.4f, 0.1f, 0.4f);

    [Header("Événements")]
    public UnityEvent<Poisson> quandCapture = new UnityEvent<Poisson>();
    public UnityEvent quandPlein = new UnityEvent();

    readonly List<Poisson> captures = new List<Poisson>();
    ZoneNage zone;

    public int Nombre { get { Nettoyer(); return captures.Count; } }
    public int Capacite => capacite;
    public IReadOnlyList<Poisson> Captures { get { Nettoyer(); return captures; } }
    public bool EstDansLEau => zone == null || transform.position.y < zone.SurfaceY;
    public bool Accepte => isActiveAndEnabled && EstDansLEau && Nombre < capacite;
    public Vector3 Entree => transform.position;

    public float ValeurContenu
    {
        get
        {
            float v = 0f;
            foreach (Poisson p in Captures) v += p.Valeur;
            return v;
        }
    }

    void Awake() => zone = FindFirstObjectByType<ZoneNage>();
    void OnEnable() => Actifs.Add(this);
    void OnDisable() => Actifs.Remove(this);

    // Le casier qui accepte encore des prises, le plus proche de 'position'.
    public static Casier ChercherProche(Vector3 position, float rayonMax)
    {
        Casier meilleur = null;
        float meilleureDistance = float.MaxValue;
        foreach (Casier c in Actifs)
        {
            if (c == null || !c.Accepte) continue;
            Vector3 d = c.Entree - position;
            d.y = 0f;
            float distance = d.magnitude;
            if (distance > Mathf.Min(rayonMax, c.rayonAttraction) || distance >= meilleureDistance) continue;
            meilleur = c;
            meilleureDistance = distance;
        }
        return meilleur;
    }

    // Appelé par le crustacé quand il arrive à l'entrée.
    public bool Capturer(Poisson p)
    {
        if (p == null || !Accepte) return false;
        Transform dedans = interieur != null ? interieur : transform;
        if (!p.Attraper(dedans)) return false;

        // Place la prise au hasard à l'intérieur.
        Vector3 local = new Vector3(
            Random.Range(-0.5f, 0.5f) * tailleInterieur.x,
            Random.Range(-0.5f, 0.5f) * tailleInterieur.y,
            Random.Range(-0.5f, 0.5f) * tailleInterieur.z);
        p.transform.position = dedans.TransformPoint(local);
        p.transform.rotation = dedans.rotation * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        captures.Add(p);
        quandCapture?.Invoke(p);
        if (captures.Count >= capacite) quandPlein?.Invoke();
        return true;
    }

    // Livre toutes les prises d'un coup (si on n'utilise pas la glacière).
    public void Vider()
    {
        Nettoyer();
        foreach (Poisson p in captures.ToArray()) p.Livrer();
        captures.Clear();
    }

    // Enlève les prises qui ne sont plus dans le casier (aspirées par la glacière, etc.).
    void Nettoyer()
    {
        captures.RemoveAll(p => p == null || !p.gameObject.activeInHierarchy || !p.transform.IsChildOf(transform) ||
                                p.EtatActuel == Poisson.Etat.Nage);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, rayonAttraction);
        Transform dedans = interieur != null ? interieur : transform;
        Gizmos.matrix = dedans.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.zero, tailleInterieur);
    }
}
