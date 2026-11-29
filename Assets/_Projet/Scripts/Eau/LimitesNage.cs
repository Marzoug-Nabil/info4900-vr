using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Sur EauJour, avec les murs invisibles « LimitesNage » posés par Outils > Issa > Créer l'eau :
// quand le joueur arrive contre un bord de la zone de nage, les manettes vibrent doucement
// pour qu'il comprenne qu'il est au bout (les murs, eux, l'arrêtent).
[DisallowMultipleComponent]
public sealed class LimitesNage : MonoBehaviour
{
    [SerializeField, Tooltip("Distance au bord de l'eau (m) à partir de laquelle les manettes vibrent. Les murs sont à 0,6 m du bord.")]
    private float distanceBord = 1f;
    [SerializeField, Tooltip("Temps entre deux vibrations tant qu'on reste contre le bord (s).")]
    private float intervalle = 0.5f;

    private readonly List<NearFarInteractor> manettes = new List<NearFarInteractor>();
    private Collider zone;
    private Transform tete;
    private float prochaineVibration;

    private void Start()
    {
        zone = GetComponent<Collider>(); // zone de nage de 200 m (WaterVolume)
        var origine = FindFirstObjectByType<XROrigin>();
        if (origine == null || zone == null)
            return;
        tete = origine.Camera.transform;
        manettes.AddRange(origine.GetComponentsInChildren<NearFarInteractor>(true));
    }

    private void Update()
    {
        if (tete == null || Time.time < prochaineVibration)
            return;

        Bounds b = zone.bounds;
        Vector3 p = tete.position;
        if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z)
            return; // hors de la zone (sur une autre eau, ou pas encore dedans)

        float bord = Mathf.Min(p.x - b.min.x, b.max.x - p.x, p.z - b.min.z, b.max.z - p.z);
        if (bord > distanceBord)
            return;

        foreach (var manette in manettes)
            Haptique.Vibrer(manette, 0.3f, 0.06f);
        prochaineVibration = Time.time + intervalle;
    }
}
