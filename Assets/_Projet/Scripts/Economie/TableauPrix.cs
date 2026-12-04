using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>
/// Panneau des prix : les poissons de la scène, regroupés par taille (petits, moyens, gros),
/// avec une image, le nom et le prix de chacun. Les espèces viennent du générateur de poissons ;
/// le prix vient de chaque espèce. L'image est cherchée dans Resources/IconesPoissons/&lt;nom de l'espèce&gt;
/// (créée par le menu Outils → Ayoube → Créer les panneaux).
/// Le contenu est construit au lancement : ajouter une espèce au générateur suffit.
/// </summary>
public class TableauPrix : MonoBehaviour
{
    [Header("Textes")]
    [SerializeField] string titre = "PRIX DES POISSONS";
    [SerializeField] string sousTitre = "Dépose ton poisson dans le seau pour le vendre";
    [SerializeField] string pied = "Versions rares : Géant ×1,5   ·   Albinos ×5   ·   Doré ×10";

    [Header("Mise en page (mètres, repère du panneau)")]
    [Tooltip("Centre de la zone de contenu, devant la planche (le joueur est du côté -Z)")]
    [SerializeField] Vector3 centre = new Vector3(0f, 1.65f, -0.03f);
    [SerializeField] Vector2 tailleZone = new Vector2(2.0f, 1.4f);
    [Tooltip("Taille maximum (kg) d'un petit poisson")]
    [SerializeField] float maxPetit = 1f;
    [Tooltip("Taille maximum (kg) d'un poisson moyen ; au-dessus : gros")]
    [SerializeField] float maxMoyen = 10f;

    const string NomContenu = "Contenu";
    const float HauteurLigne = 0.115f, LargeurColonne = 0.76f; // place d'un poisson (image, nom, prix) à l'échelle 1
    static readonly Color Or = new Color(1f, 0.84f, 0.2f);
    static readonly Color Gris = new Color(0.75f, 0.78f, 0.82f);

    // Groupes de taille : titre, détail, couleur d'en-tête.
    static readonly string[] NomsGroupes = { "PETITS POISSONS", "POISSONS MOYENS", "GROS POISSONS" };
    static readonly string[] Details = { "moins de {0} kg", "de {0} à {1} kg", "plus de {1} kg" };
    static readonly Color[] CouleursGroupes =
    {
        new Color(0.45f, 0.9f, 0.55f), new Color(0.4f, 0.75f, 1f), new Color(1f, 0.55f, 0.45f)
    };

    Transform contenu;

    void Start() => Construire();

    /// <summary>0 = petit, 1 = moyen, 2 = gros (selon le poids maximum de l'espèce).</summary>
    public int Groupe(EspecePoisson e) => e.poidsMax <= maxPetit ? 0 : e.poidsMax <= maxMoyen ? 1 : 2;

    public void Construire()
    {
        Vider();
        contenu = new GameObject(NomContenu).transform;
        contenu.SetParent(transform, false);
        contenu.localPosition = centre;

        float haut = tailleZone.y * 0.5f;
        Texte("Titre", titre, new Vector3(0f, haut - 0.1f, 0f), new Vector2(tailleZone.x, 0.2f), 1.5f, FontStyles.Bold, Color.white,
              TextAlignmentOptions.Center);
        Texte("SousTitre", sousTitre, new Vector3(0f, haut - 0.235f, 0f), new Vector2(tailleZone.x, 0.09f), 0.6f, FontStyles.Normal, Gris,
              TextAlignmentOptions.Center);

        // Toutes les espèces qu'on peut attraper, de tous les générateurs (la zone de surface du point de pêche n'en a qu'une partie).
        var especes = FindObjectsByType<GenerateurPoissons>(FindObjectsSortMode.None)
            .Where(g => g.Especes != null).SelectMany(g => g.Especes)
            .Where(e => e != null && e.attrapable && e.prixParPoisson > 0f).Distinct().ToList();

        if (especes.Count == 0)
        {
            Texte("Vide", "Aucun poisson à afficher", Vector3.zero, new Vector2(tailleZone.x, 0.2f), 0.8f, FontStyles.Italic, Gris,
                  TextAlignmentOptions.Center);
            return;
        }

        // Une ou plusieurs colonnes par groupe de taille (les groupes vides n'apparaissent pas).
        // On choisit le nombre de lignes qui donne le texte le plus grand sans que rien ne se chevauche.
        var groupes = Enumerable.Range(0, 3)
            .Select(g => especes.Where(e => Groupe(e) == g).OrderByDescending(e => e.prixParPoisson).ToList()).ToList();
        float yEnTete = haut - 0.36f;
        float dispo = yEnTete + haut - 0.13f; // jusqu'au texte du bas
        float f = 0f;
        int lignesParColonne = 1;
        for (int n = 1; n <= especes.Count; n++)
        {
            int nombre = groupes.Sum(g => (g.Count + n - 1) / n);
            float taille = Mathf.Min(1.6f, dispo / (0.2f + HauteurLigne * n), tailleZone.x / (nombre * LargeurColonne));
            if (taille > f) { f = taille; lignesParColonne = n; }
        }

        var colonnes = new List<(int groupe, List<EspecePoisson> lignes, int suite)>(); // suite : colonnes du groupe (0 = pas la première)
        for (int g = 0; g < 3; g++)
        {
            int nombre = (groupes[g].Count + lignesParColonne - 1) / lignesParColonne;
            int parColonne = nombre > 0 ? Mathf.CeilToInt(groupes[g].Count / (float)nombre) : 0; // colonnes équilibrées
            for (int i = 0; i < nombre; i++)
                colonnes.Add((g, groupes[g].Skip(i * parColonne).Take(parColonne).ToList(), i == 0 ? nombre : 0));
        }

        float largeurColonne = Mathf.Min(0.95f * f, tailleZone.x / colonnes.Count);
        float x0 = -largeurColonne * colonnes.Count * 0.5f + largeurColonne * 0.5f;
        // Les lignes s'écartent s'il reste de la place en hauteur.
        float hauteurLigne = Mathf.Min((dispo - 0.2f * f) / colonnes.Max(c => c.lignes.Count), HauteurLigne * f * 1.3f);

        for (int c = 0; c < colonnes.Count; c++)
        {
            float cx = x0 + c * largeurColonne;
            var (groupe, lignes, suite) = colonnes[c];
            float large = largeurColonne - 0.04f;

            if (suite > 0) // le titre est centré sur toutes les colonnes du groupe
            {
                float milieu = cx + (suite - 1) * largeurColonne * 0.5f, largeGroupe = suite * largeurColonne - 0.04f;
                Texte("EnTete" + c, NomsGroupes[groupe], new Vector3(milieu, yEnTete, 0f), new Vector2(largeGroupe, 0.09f * f), 0.75f * f,
                      FontStyles.Bold, CouleursGroupes[groupe], TextAlignmentOptions.Center, true);
                Texte("Detail" + c, string.Format(Details[groupe], maxPetit, maxMoyen), new Vector3(milieu, yEnTete - 0.07f * f, 0f),
                      new Vector2(largeGroupe, 0.06f * f), 0.45f * f, FontStyles.Normal, Gris, TextAlignmentOptions.Center);
            }
            Ligne("Filet" + c, new Vector3(cx, yEnTete - 0.115f * f, 0f), new Vector2(large, 0.008f), CouleursGroupes[groupe]);

            for (int i = 0; i < lignes.Count; i++)
            {
                EspecePoisson e = lignes[i];
                float y = yEnTete - 0.2f * f - i * hauteurLigne;
                float gauche = cx - large * 0.5f;

                Sprite icone = Resources.Load<Sprite>("IconesPoissons/" + e.name);
                if (icone != null)
                {
                    var img = new GameObject("Icone" + i).AddComponent<SpriteRenderer>();
                    img.sprite = icone;
                    img.transform.SetParent(contenu, false);
                    img.transform.localPosition = new Vector3(gauche + 0.055f * f, y, 0f);
                    img.transform.localScale = Vector3.one * (0.105f * f / icone.bounds.size.y);
                }
                Texte("Nom" + i, e.nomAffiche, new Vector3(gauche + 0.12f * f + (large - 0.12f * f - 0.2f * f) * 0.5f, y, 0f),
                      new Vector2(large - 0.12f * f - 0.2f * f, hauteurLigne * 0.95f), 0.55f * f, FontStyles.Normal, Color.white, TextAlignmentOptions.Left, true, true);
                Texte("Prix" + i, $"{e.prixParPoisson:0} $", new Vector3(gauche + large - 0.1f * f, y, 0f), new Vector2(0.2f * f, 0.1f * f), 0.6f * f,
                      FontStyles.Bold, Or, TextAlignmentOptions.Right);
            }
        }

        Texte("Pied", pied, new Vector3(0f, -haut + 0.07f, 0f), new Vector2(tailleZone.x, 0.09f), 0.55f, FontStyles.Normal, Gris,
              TextAlignmentOptions.Center);
    }

    public void Vider()
    {
        Transform ancien = transform.Find(NomContenu);
        if (ancien == null) return;
        if (Application.isPlaying) Destroy(ancien.gameObject);
        else DestroyImmediate(ancien.gameObject);
    }

    void Texte(string nom, string texte, Vector3 position, Vector2 taille, float police, FontStyles style, Color couleur,
               TextAlignmentOptions alignement, bool reduire = false, bool deuxLignes = false)
    {
        var t = new GameObject(nom).AddComponent<TextMeshPro>();
        t.transform.SetParent(contenu, false);
        t.transform.localPosition = position;
        t.rectTransform.sizeDelta = taille;
        t.text = texte;
        t.fontSize = police;
        t.fontStyle = style;
        t.color = couleur;
        t.alignment = alignement;
        t.textWrappingMode = deuxLignes ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        if (reduire)
        {
            t.enableAutoSizing = true;   // un long texte rétrécit pour tenir
            t.fontSizeMax = police;
            t.fontSizeMin = police * 0.5f;
        }
    }

    // Petit rectangle de couleur (filet sous l'en-tête).
    void Ligne(string nom, Vector3 position, Vector2 taille, Color couleur)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Quad);
        cube.name = nom;
        Collider col = cube.GetComponent<Collider>();
        if (Application.isPlaying) Destroy(col); else DestroyImmediate(col);
        cube.transform.SetParent(contenu, false);
        cube.transform.localPosition = position;
        cube.transform.localScale = new Vector3(taille.x, taille.y, 1f);
        cube.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // face visible côté -Z
        var rend = cube.GetComponent<Renderer>();
        rend.sharedMaterial = MateriauFiletUnique();
        var bloc = new MaterialPropertyBlock();
        bloc.SetColor("_BaseColor", couleur);
        rend.SetPropertyBlock(bloc);
    }

    static Material materielFilet;
    static Material MateriauFiletUnique()
    {
        if (materielFilet == null)
        {
            materielFilet = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            materielFilet.name = "FiletTableau";
        }
        return materielFilet;
    }
}
