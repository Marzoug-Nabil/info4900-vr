using TMPro;
using UnityEngine;

/// <summary>
/// Montre de plongée au poignet gauche (main virtuelle de Noah, os « Wrist ») : visible seulement quand le joueur
/// a la bouteille d'oxygène. Elle affiche le temps restant sous l'eau (2:30 au départ, rechargé à la surface),
/// en blanc, puis jaune sous 30 s et rouge sous 10 s.
/// Le prefab se crée avec Outils > Issa > Créer la bouteille d'oxygène et la montre.
/// </summary>
public class MontrePlongee : MonoBehaviour
{
    [SerializeField] TextMeshPro texte;
    [Tooltip("Partie visible de la montre (cadran, bracelet) : cachée sans bouteille.")]
    [SerializeField] GameObject visuel;
    [Tooltip("Position sur le poignet (m), dans le repère de l'os : x = vers les doigts, y = dos de la main.")]
    [SerializeField] Vector2 decalage = new Vector2(0.005f, 0.028f); // la main n'a pas d'avant-bras : sur le dos, au poignet
    [SerializeField] Color couleurNormale = Color.white;
    [SerializeField] Color couleurAttention = new Color(1f, 0.85f, 0.2f);
    [SerializeField] Color couleurDanger = new Color(1f, 0.25f, 0.2f);

    Transform poignet;
    MainVirtuelle main;
    ApneeJoueur apnee;
    int derniereSeconde = -1;

    void Start()
    {
        apnee = FindFirstObjectByType<ApneeJoueur>();
        foreach (var m in FindObjectsByType<MainVirtuelle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (m.cote == MainVirtuelle.Cote.Gauche) main = m;
        if (main != null) poignet = MainVirtuelle.TrouverOs(main.modele, main.cote, "Wrist");
        if (poignet == null) Debug.LogWarning("MontrePlongee : poignet gauche introuvable (mains virtuelles de Noah).", this);
    }

    void LateUpdate()
    {
        bool visible = BouteilleOxygene.Equipee && poignet != null && main.gameObject.activeInHierarchy && apnee != null;
        if (visuel != null && visuel.activeSelf != visible) visuel.SetActive(visible);
        if (!visible) return;

        // Sur le dos du poignet. Le cadran regarde hors de la main, « midi » côté auriculaire :
        // c'est ainsi qu'on lit une montre au poignet gauche, bras replié devant soi.
        transform.SetPositionAndRotation(
            poignet.position + poignet.forward * decalage.x + poignet.up * decalage.y,
            Quaternion.LookRotation(-poignet.up, -poignet.right));

        int secondes = Mathf.CeilToInt(apnee.SecondesRestantes);
        if (secondes == derniereSeconde) return;
        derniereSeconde = secondes;
        texte.text = $"{secondes / 60}:{secondes % 60:00}";
        texte.color = secondes <= 10 ? couleurDanger : secondes <= 30 ? couleurAttention : couleurNormale;
    }
}
