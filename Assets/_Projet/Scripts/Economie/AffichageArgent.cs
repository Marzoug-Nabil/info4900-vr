using TMPro;
using UnityEngine;

/// <summary>
/// Montant d'argent affiché en 3D (au-dessus du seau). Tourne vers le joueur,
/// grossit un instant et passe en jaune à chaque gain.
/// </summary>
public class AffichageArgent : MonoBehaviour
{
    [SerializeField] TextMeshPro texte;
    [SerializeField] string format = "{0} $";
    [SerializeField] Color couleurNormale = Color.white;
    [SerializeField] Color couleurGain = new Color(1f, 0.85f, 0.2f);
    [Tooltip("Tourne vers le joueur (autour de l'axe vertical seulement).")]
    [SerializeField] bool faceAuJoueur = true;

    float finGain = -10f;
    float tailleDepart;

    void Awake()
    {
        if (texte == null) texte = GetComponentInChildren<TextMeshPro>();
        tailleDepart = transform.localScale.x;
    }

    void OnEnable()
    {
        Argent.Change += QuandChange;
        Afficher(Argent.Solde);
    }

    void OnDisable() => Argent.Change -= QuandChange;

    void QuandChange(int solde, int variation)
    {
        Afficher(solde);
        if (variation > 0) finGain = Time.time + 0.6f;
    }

    void Afficher(int solde)
    {
        if (texte != null) texte.text = string.Format(format, solde);
    }

    void Update()
    {
        float gain = Mathf.Clamp01((finGain - Time.time) / 0.6f); // 1 au gain, puis revient à 0
        if (texte != null) texte.color = Color.Lerp(couleurNormale, couleurGain, gain);
        transform.localScale = Vector3.one * (tailleDepart * (1f + 0.25f * gain));

        if (!faceAuJoueur) return;
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 versJoueur = cam.transform.position - transform.position;
        versJoueur.y = 0f;
        if (versJoueur.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(-versJoueur);
    }
}
