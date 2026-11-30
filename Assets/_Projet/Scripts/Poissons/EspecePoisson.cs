using UnityEngine;

// Fiche d'une espèce de poisson : poids, taille, vitesse, profondeur.
// Création : clic droit dans Project > Create > Poissons > Espèce.
[CreateAssetMenu(fileName = "Espece_", menuName = "Poissons/Espèce")]
public class EspecePoisson : ScriptableObject
{
    // 5 niveaux de rareté. Le menu Outils > Nabil > 14 règle la rareté selon le prix réel du poisson.
    // (Les nombres sont fixés pour ne pas casser les espèces déjà créées.)
    public enum Rarete { Commun = 0, PeuCommun = 1, Rare = 2, TresRare = 4, Legendaire = 3 }

    // Ancien barème simple (5 $ à 25 $), gardé au cas où.
    public static float PrixPourRarete(Rarete r) => r switch
    {
        Rarete.Commun => 5f,
        Rarete.PeuCommun => 10f,
        Rarete.Rare => 15f,
        Rarete.TresRare => 20f,
        Rarete.Legendaire => 25f,
        _ => 5f
    };

    [Header("Identité")]
    public string nomAffiche = "Poisson";
    [Tooltip("Prefab avec les composants Poisson + PoissonComportement")]
    public Poisson prefab;
    [Tooltip("Points donnés quand le poisson est livré")]
    public int points = 1;

    [Header("Marché")]
    public Rarete rarete = Rarete.Commun;
    [Tooltip("Prix du poisson au kilo (valeur du jeu)")]
    public float prixParKg = 5f;
    [Tooltip("Prix de vente d'UN poisson de cette espèce ($ CA, prix réel estimé). Utilisé par la vente.")]
    public float prixParPoisson = 5f;
    [Tooltip("Peut apparaître en version Géant / Albinos / Doré (réglages dans le générateur)")]
    public bool peutEtreRare = true;

    [Header("Poids (kg) et taille")]
    public float poidsMin = 0.5f;
    public float poidsMax = 2f;
    [Tooltip("Échelle du poisson le plus léger / le plus lourd")]
    public float echelleMin = 0.8f;
    public float echelleMax = 1.3f;

    [Header("Nage")]
    public float vitesseMin = 0.6f;
    public float vitesseMax = 1.5f;
    [Tooltip("Degrés par seconde")]
    public float vitesseRotation = 90f;
    [Tooltip("Profondeur sous la surface en mètres (x = minimum, y = maximum)")]
    public Vector2 profondeur = new Vector2(0.3f, 3f);
    [Tooltip("Profondeur RELATIVE : fraction de la hauteur d'eau (0 = surface, 1 = fond). Si y > 0, remplace la profondeur en mètres : les poissons restent en haut / au milieu / en bas même si l'eau devient plus profonde.")]
    public Vector2 profondeurRelative = Vector2.zero;

    [Header("Fuite (utile sous l'eau, scène 2)")]
    public bool peutFuir = false;
    public float rayonFuite = 2f;
    public float multiplicateurFuite = 2.5f;

    [Header("Banc (les poissons de cette espèce nagent en groupe)")]
    public bool enBanc = false;
    [Tooltip("Distance à laquelle un poisson voit ses voisins")]
    public float rayonVoisins = 1.5f;
    [Tooltip("Distance minimale entre deux poissons du banc")]
    public float distanceSeparation = 0.4f;

    [Header("Sauts hors de l'eau")]
    public bool peutSauter = false;
    [Tooltip("Nombre moyen de sauts par minute (par poisson)")]
    public float sautsParMinute = 1f;
    [Tooltip("Hauteur du saut au-dessus de la surface en mètres (min, max)")]
    public Vector2 hauteurSaut = new Vector2(0.5f, 1.2f);
    [Tooltip("Vitesse horizontale pendant le saut (m/s)")]
    public float vitesseHorizontaleSaut = 2f;

    [Header("Pêche à la canne")]
    [Tooltip("Chance (0 à 1) de s'intéresser à un appât proche")]
    [Range(0f, 1f)] public float appetit = 0.5f;
    [Tooltip("Durée de base du combat en secondes (plus lourd = plus long)")]
    public float enduranceCombat = 6f;
    [Tooltip("Force de traction pendant le combat (0 à 1)")]
    [Range(0f, 1f)] public float forceCombat = 0.6f;

    [Header("Décor")]
    [Tooltip("Décoché = poisson de décor (ex. requin, baleine) : il nage mais ne peut pas être attrapé")]
    public bool attrapable = true;

    [Header("Apparition")]
    [Tooltip("Nombre de copies qui apparaissent ensemble (min, max). Ex. (4, 8) pour un banc de harengs.")]
    public Vector2Int groupe = new Vector2Int(1, 1);
    [Tooltip("Chance relative d'apparaître (plus grand = plus fréquent)")]
    public float frequence = 1f;

    // Poids au hasard entre poidsMin et poidsMax.
    public float PoidsAleatoire() => Random.Range(poidsMin, poidsMax);

    // Valeur d'un poisson de cette espèce : poids x prix au kilo (arrondi au centime).
    public float Prix(float poids) => Mathf.Round(poids * prixParKg * 100f) / 100f;

    // Plus le poisson est lourd, plus il est gros.
    public float EchellePourPoids(float poids)
    {
        float t = Mathf.InverseLerp(poidsMin, poidsMax, poids);
        return Mathf.Lerp(echelleMin, echelleMax, t);
    }
}
