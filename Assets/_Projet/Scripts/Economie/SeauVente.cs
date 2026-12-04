using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Seau de vente : un poisson attrapé qui y tombe (ou qu'on y lâche) est vendu.
/// Il glisse au fond en rétrécissant, le joueur reçoit son prix (TablePrix), un « +12 $ » monte
/// et le son de vente joue. À mettre sur un objet avec un collider Is Trigger qui couvre l'ouverture du seau.
/// Un poisson encore au bout d'une ligne ou d'une flèche doit rester un moment dans la zone avant d'être vendu.
/// </summary>
[RequireComponent(typeof(Collider))]
public class SeauVente : MonoBehaviour
{
    [Tooltip("Où le poisson glisse (fond du seau). Vide = cet objet.")]
    [SerializeField] Transform pointAspiration;
    [SerializeField] float dureeAspiration = 0.4f;
    [Tooltip("Temps (s) qu'un poisson encore accroché doit rester dans la zone avant d'être vendu")]
    [SerializeField] float delaiPoissonAccroche = 0.5f;
    [Tooltip("Coché : le poisson vendu compte aussi dans le carnet de pêche (objectif de la scène).")]
    [SerializeField] bool compterDansCarnet = true;
    [Tooltip("Où apparaît le « +12 $ » (vide = au-dessus du seau).")]
    [SerializeField] Transform pointTexte;

    [Tooltip("Appelé avec le montant gagné")]
    public UnityEvent<int> quandVendu = new UnityEvent<int>();

    public int NombreVendus { get; private set; }

    readonly HashSet<Poisson> enCours = new HashSet<Poisson>();
    readonly Dictionary<Poisson, float> arrivees = new Dictionary<Poisson, float>();

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void OnTriggerEnter(Collider autre) => Verifier(autre);
    void OnTriggerStay(Collider autre) => Verifier(autre);

    void OnTriggerExit(Collider autre)
    {
        var poisson = autre.GetComponentInParent<Poisson>();
        if (poisson != null) arrivees.Remove(poisson);
    }

    void Verifier(Collider autre)
    {
        var poisson = autre.GetComponentInParent<Poisson>();
        if (poisson == null || poisson.EtatActuel == Poisson.Etat.Nage || enCours.Contains(poisson)) return;

        if (poisson.transform.parent != null || PrisePoisson.EstTenu(poisson)) // encore accroché (hameçon, flèche, main)
        {
            if (!arrivees.TryGetValue(poisson, out float arrivee))
            {
                arrivees[poisson] = Time.time;
                return;
            }
            if (Time.time - arrivee < delaiPoissonAccroche) return;
        }

        arrivees.Remove(poisson);
        StartCoroutine(Vendre(poisson));
    }

    IEnumerator Vendre(Poisson poisson)
    {
        enCours.Add(poisson);
        PrisePoisson.Desactiver(poisson); // la main le lâche
        int valeur = TablePrix.ValeurDe(poisson); // calculé avant que le poisson disparaisse

        poisson.transform.SetParent(null, true);
        var rb = poisson.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        Transform cible = pointAspiration != null ? pointAspiration : transform;
        Vector3 depart = poisson.transform.position;
        Vector3 echelle = poisson.transform.localScale;

        for (float t = 0f; t < dureeAspiration; t += Time.deltaTime)
        {
            if (poisson == null || !poisson.gameObject.activeInHierarchy) { enCours.Remove(poisson); yield break; }
            float k = t / dureeAspiration;
            poisson.transform.position = Vector3.Lerp(depart, cible.position, k);
            poisson.transform.localScale = Vector3.Lerp(echelle, Vector3.zero, k);
            yield return null;
        }

        enCours.Remove(poisson);
        Argent.Ajouter(valeur);
        NombreVendus++;

        Vector3 texte = pointTexte != null ? pointTexte.position : transform.position + Vector3.up * 0.5f;
        TexteFlottant.Afficher($"+{valeur} $", texte, new Color(1f, 0.85f, 0.2f));
        Sons.Jouer("Vente", transform.position);
        quandVendu?.Invoke(valeur);

        if (compterDansCarnet) poisson.Livrer();
        else poisson.Retirer();
    }
}
