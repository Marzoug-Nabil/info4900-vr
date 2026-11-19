using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Point de dépôt (glacière, caisse sur le bateau) : un poisson attrapé qui entre ici
// est aspiré (il glisse et rétrécit), puis compté et retiré.
// À mettre sur un objet avec un Box Collider (Is Trigger coché).
[RequireComponent(typeof(Collider))]
public class ZoneDepotPoissons : MonoBehaviour
{
    [Header("Aspiration")]
    [Tooltip("Point où le poisson est aspiré (ex. l'ouverture de la glacière). Vide = cet objet.")]
    [SerializeField] Transform pointAspiration;
    [SerializeField] float dureeAspiration = 0.6f;

    [Tooltip("Appelé avec (nombre de poissons, poids total en kg) à chaque poisson ajouté")]
    public UnityEvent<int, float> quandPoissonAjoute = new UnityEvent<int, float>();
    [Tooltip("Appelé au début de l'aspiration (pour un son)")]
    public UnityEvent quandAspiration = new UnityEvent();

    public int NombrePoissons { get; private set; }
    public float PoidsTotal { get; private set; }
    public int PointsTotal { get; private set; }

    readonly HashSet<Poisson> enCours = new HashSet<Poisson>();

    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    void OnTriggerEnter(Collider autre)
    {
        Poisson poisson = autre.GetComponentInParent<Poisson>();
        if (poisson == null || poisson.EtatActuel == Poisson.Etat.Nage || enCours.Contains(poisson)) return;
        StartCoroutine(Aspirer(poisson));
    }

    IEnumerator Aspirer(Poisson poisson)
    {
        enCours.Add(poisson);
        quandAspiration?.Invoke();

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
        if (poisson.Espece != null) PointsTotal += poisson.Espece.points;

        enCours.Remove(poisson);
        poisson.Livrer(); // compte dans le carnet, puis retourne dans le générateur
        quandPoissonAjoute?.Invoke(NombrePoissons, PoidsTotal);
    }

    public void ReinitialiserCompte()
    {
        NombrePoissons = 0;
        PoidsTotal = 0f;
        PointsTotal = 0;
    }
}
