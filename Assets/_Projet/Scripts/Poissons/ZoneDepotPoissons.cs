using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Point de dépôt (glacière, caisse sur le bateau) : un poisson attrapé qui entre ici
// est aspiré (il glisse et rétrécit), puis compté, payé au joueur (portefeuille Argent) et retiré.
// Un poisson encore au bout d'une ligne (ou d'une flèche) doit rester un moment dans la zone :
// il n'est pas aspiré s'il ne fait que passer pendant qu'on tire la canne.
// À mettre sur un objet avec un Box Collider (Is Trigger coché).
[RequireComponent(typeof(Collider))]
public class ZoneDepotPoissons : MonoBehaviour
{
    [Header("Aspiration")]
    [Tooltip("Point où le poisson est aspiré (ex. l'ouverture de la glacière). Vide = cet objet.")]
    [SerializeField] Transform pointAspiration;
    [SerializeField] float dureeAspiration = 0.6f;
    [Tooltip("Temps (s) qu'un poisson encore accroché (hameçon, flèche) doit rester dans la zone avant d'être aspiré")]
    [SerializeField] float delaiPoissonAccroche = 0.5f;

    [Tooltip("Appelé avec (nombre de poissons, poids total en kg) à chaque poisson ajouté")]
    public UnityEvent<int, float> quandPoissonAjoute = new UnityEvent<int, float>();
    [Tooltip("Appelé au début de l'aspiration (pour un son)")]
    public UnityEvent quandAspiration = new UnityEvent();

    public int NombrePoissons { get; private set; }
    public float PoidsTotal { get; private set; }
    public int PointsTotal { get; private set; }
    public float ValeurTotale { get; private set; }

    readonly HashSet<Poisson> enCours = new HashSet<Poisson>();
    readonly Dictionary<Poisson, float> arrivees = new Dictionary<Poisson, float>();

    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    // Poisson libre : aspiré dès qu'il entre. Poisson accroché : après delaiPoissonAccroche.
    void OnTriggerEnter(Collider autre) => Verifier(autre);
    void OnTriggerStay(Collider autre) => Verifier(autre);

    void OnTriggerExit(Collider autre)
    {
        Poisson poisson = autre.GetComponentInParent<Poisson>();
        if (poisson != null) arrivees.Remove(poisson);
    }

    void Verifier(Collider autre)
    {
        Poisson poisson = autre.GetComponentInParent<Poisson>();
        if (poisson == null || poisson.EtatActuel == Poisson.Etat.Nage || enCours.Contains(poisson)) return;

        // Poisson accroché à quelque chose (hameçon, flèche) : il doit rester un moment dans la zone.
        if (poisson.transform.parent != null)
        {
            if (!arrivees.TryGetValue(poisson, out float arrivee))
            {
                arrivees[poisson] = Time.time;
                return;
            }
            if (Time.time - arrivee < delaiPoissonAccroche) return;
        }

        arrivees.Remove(poisson);
        StartCoroutine(Aspirer(poisson));
    }

    IEnumerator Aspirer(Poisson poisson)
    {
        enCours.Add(poisson);
        quandAspiration?.Invoke();
        int prix = TablePrix.ValeurDe(poisson); // calculé avant que le poisson disparaisse

        // Le poisson n'obéit plus à la physique pendant l'aspiration.
        poisson.transform.SetParent(null, true);
        Rigidbody rb = poisson.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        Transform cible = pointAspiration != null ? pointAspiration : transform;
        Vector3 depart = poisson.transform.position;
        Vector3 echelle = poisson.transform.localScale;

        for (float t = 0f; t < dureeAspiration; t += Time.deltaTime)
        {
            if (poisson == null || !poisson.gameObject.activeInHierarchy) { enCours.Remove(poisson); yield break; }
            float courbe = 1f - Mathf.Exp(-6f * t / dureeAspiration); // rapide au début, puis ralentit
            poisson.transform.position = Vector3.Lerp(depart, cible.position, courbe);
            poisson.transform.localScale = Vector3.Lerp(echelle, Vector3.zero, courbe);
            yield return null;
        }

        NombrePoissons++;
        PoidsTotal += poisson.Poids;
        ValeurTotale += poisson.Valeur;
        if (poisson.Espece != null) PointsTotal += poisson.Espece.points;

        enCours.Remove(poisson);

        // Vente : le portefeuille avance, un « +12 $ » monte et le son de vente joue (comme l'ancien seau).
        Argent.Ajouter(prix);
        TexteFlottant.Afficher($"+{prix} $", cible.position + Vector3.up * 0.5f, new Color(1f, 0.85f, 0.2f));
        Sons.Jouer("Vente", cible.position);

        poisson.Livrer(); // compte dans le carnet, puis retourne dans le générateur
        quandPoissonAjoute?.Invoke(NombrePoissons, PoidsTotal);
    }

    public void ReinitialiserCompte()
    {
        NombrePoissons = 0;
        PoidsTotal = 0f;
        ValeurTotale = 0f;
        PointsTotal = 0;
    }
}
