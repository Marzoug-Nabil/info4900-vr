using TMPro;
using UnityEngine;

/// <summary>
/// Sur la montre de plongée (à côté de MontrePlongee). Une fois la clé du trésor achetée (CleTresor) :
/// le temps restant devient plus petit et monte en haut de l'écran, une flèche dorée pointe vers le trésor
/// (direction projetée sur le cadran : on tourne le poignet ou le corps pour la suivre) et la distance s'affiche dessous.
/// Repère de la montre : X = avant-bras, Y = « midi », -Z = hors de la main (voir MontrePlongee).
/// </summary>
public class BoussoleTresor : MonoBehaviour
{
    [SerializeField] TextMeshPro temps;
    [SerializeField] Transform fleche;
    [SerializeField] TextMeshPro distance;

    [Header("Temps : sans clé / avec clé")]
    [SerializeField] Vector3 positionTemps = new Vector3(0f, 0f, -0.0102f);
    [SerializeField] float tailleTemps = 0.11f;
    [SerializeField] Vector3 positionTempsCle = new Vector3(0f, 0.0085f, -0.0102f);
    [SerializeField] float tailleTempsCle = 0.06f;

    bool cle;
    int derniereDistance = -1;

    void Start() => Appliquer(true);

    void Appliquer(bool force)
    {
        bool avecCle = CleTresor.Achetee && Tresor.Instance != null;
        if (!force && avecCle == cle) return;
        cle = avecCle;
        if (temps != null)
        {
            temps.transform.localPosition = cle ? positionTempsCle : positionTemps;
            temps.fontSize = cle ? tailleTempsCle : tailleTemps;
        }
        if (fleche != null) fleche.gameObject.SetActive(cle);
        if (distance != null) distance.gameObject.SetActive(cle);
    }

    void LateUpdate()
    {
        Appliquer(false);
        if (!cle) return;

        // Direction du trésor dans le plan du cadran.
        Vector3 versTresor = Tresor.Instance.transform.position - transform.position;
        Vector3 local = transform.InverseTransformDirection(versTresor);
        if (fleche != null && new Vector2(local.x, local.y).sqrMagnitude > 1e-6f)
            fleche.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-local.x, local.y) * Mathf.Rad2Deg);

        int m = Mathf.RoundToInt(versTresor.magnitude);
        if (distance != null && m != derniereDistance)
        {
            derniereDistance = m;
            distance.text = $"{m} m";
        }
    }
}
