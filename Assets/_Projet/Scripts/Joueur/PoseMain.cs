using UnityEngine;

/// <summary>
/// Pose des doigts quand on tient cet objet. À mettre sur le même GameObject que l'interactable
/// (XRGrabInteractable, XRSimpleInteractable…).
/// L'objet vient se placer dans la paume : son point de prise (attachTransform) est aligné sur le repère
/// « PriseMain » de la main → axe Z = axe de la poignée (de l'auriculaire vers l'index), axe Y = dos de la main.
/// Menu Outils → Noah → Afficher les mains sur l'objet sélectionné : aperçu dans l'éditeur.
/// </summary>
public class PoseMain : MonoBehaviour
{
    [Tooltip("Pour la main gauche, tourne l'objet de 180° autour de la poignée. " +
             "À cocher pour les objets qui doivent pointer vers l'avant (arc, flèche).")]
    public bool inverserMainGauche;

    [Header("Main collée à un repère (optionnel, ex. manivelle)")]
    [Tooltip("Si donné, la main (visuelle) se place pour que sa prise soit sur ce repère, au lieu de rester sur la manette.")]
    public Transform repereGauche;
    public Transform repereDroite;

    [Header("Pliage des doigts (0 = ouvert, 1 = fermé)")]
    [Range(0f, 1f)] public float pouce = 0.6f;
    [Range(0f, 1f)] public float index = 0.8f;
    [Range(0f, 1f)] public float majeur = 0.8f;
    [Range(0f, 1f)] public float annulaire = 0.8f;
    [Range(0f, 1f)] public float auriculaire = 0.8f;

    [Header("Index sur la gâchette")]
    [Tooltip("L'index bouge encore avec la gâchette, entre « index » et « indexGachetteEnfoncee ».")]
    public bool indexSuitGachette;
    [Range(0f, 1f)] public float indexGachetteEnfoncee = 1f;

    public Transform Repere(MainVirtuelle.Cote cote) =>
        cote == MainVirtuelle.Cote.Gauche ? repereGauche : repereDroite;

    /// Pliages dans l'ordre : pouce, index, majeur, annulaire, auriculaire.
    public void Pliages(float gachette, float[] resultat)
    {
        resultat[0] = pouce;
        resultat[1] = indexSuitGachette ? Mathf.Lerp(index, indexGachetteEnfoncee, gachette) : index;
        resultat[2] = majeur;
        resultat[3] = annulaire;
        resultat[4] = auriculaire;
    }
}
