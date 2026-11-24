using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Craquement du bois quand on tourne l'arc dans la main : un son tous les X degrés tournés,
/// plus fort quand on tourne vite. S'ajoute tout seul à chaque Arc au chargement de la scène.
/// (Encoche, tension de la corde, tir et impact sont déjà dans Arc et Fleche.)
/// </summary>
[RequireComponent(typeof(Arc))]
public class SonsArc : MonoBehaviour
{
    [Tooltip("Un craquement tous les X degrés tournés.")]
    [SerializeField] float degresParSon = 20f;
    [Tooltip("En dessous de cette vitesse (°/s), l'arc ne craque pas (main qui tremble).")]
    [SerializeField] float vitesseMin = 25f;
    [Tooltip("Délai minimum entre deux craquements (s).")]
    [SerializeField] float delaiMin = 0.12f;

    XRGrabInteractable grab;
    Quaternion precedente;
    float cumul, dernierSon = -10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Installer()
    {
        foreach (var a in Object.FindObjectsByType<Arc>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (a.GetComponent<SonsArc>() == null) a.gameObject.AddComponent<SonsArc>();
    }

    void Awake() => grab = GetComponent<XRGrabInteractable>();

    void OnEnable() => precedente = transform.rotation;

    void Update()
    {
        float dt = Time.deltaTime;
        float angle = Quaternion.Angle(precedente, transform.rotation);
        precedente = transform.rotation;

        // Seulement quand l'arc est tenu (pas quand il tombe ou qu'on le pose).
        if (!grab.isSelected || dt <= 0f) { cumul = 0f; return; }

        float vitesse = angle / dt; // °/s
        if (vitesse < vitesseMin || vitesse > 900f) return; // trop vite = téléportation ou saisie

        cumul += angle;
        if (cumul < degresParSon || Time.time - dernierSon < delaiMin) return;

        cumul = 0f;
        dernierSon = Time.time;
        Sons.Jouer("ArcCraque", transform.position, Mathf.Clamp(vitesse / 200f, 0.3f, 1f));
    }
}
