using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Menu pause : bouton Menu (☰) de la manette gauche (Échap ou M au clavier) pour ouvrir ou fermer.
/// Le jeu s'arrête (Time.timeScale = 0) et un panneau apparaît devant le joueur.
/// En haut : l'argent du joueur (portefeuille Argent).
/// Lignes du menu : tous les IOptionMenu de la scène (déplacement, vagues, ciel…), le bouton de test
/// qui donne de l'argent (argentTest), puis Reprendre et Recommencer.
/// On choisit avec le rayon de la main + gâchette, ou en touchant le bouton du doigt.
/// Au clavier : 1, 2, 3… change l'option de la ligne, R recommence.
/// Quand ce menu est dans la scène, ReinitialiserScene ne réagit plus au bouton Menu.
/// </summary>
public class MenuPause : MonoBehaviour
{
    public static MenuPause Instance { get; private set; }
    public static bool EstOuvert => Instance != null && Instance.ouvert;

    [Tooltip("Distance du panneau devant les yeux (m).")]
    public float distance = 0.75f;
    [Tooltip("TEST : argent donné à chaque appui sur le bouton du menu. 0 = bouton caché (version finale).")]
    public int argentTest = 250;

    static readonly Color Fond = new Color(0.07f, 0.11f, 0.17f, 0.94f);
    static readonly Color Choisi = new Color(0.16f, 0.58f, 0.86f, 1f);
    static readonly Color PasChoisi = new Color(0.24f, 0.29f, 0.37f, 1f);

    InputAction action, actionRecharger;
    bool ouvert;
    float ancienTimeScale = 1f;
    Canvas canvas;
    TextMeshProUGUI texteArgent;
    static readonly Color Or = new Color(1f, 0.85f, 0.2f);
    readonly List<(IOptionMenu option, Image[] fonds)> lignes = new List<(IOptionMenu, Image[])>();

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (ouvert) Time.timeScale = ancienTimeScale;
    }

    void OnEnable()
    {
        action = new InputAction("MenuPause", InputActionType.Button);
        action.AddBinding("<XRController>{LeftHand}/{MenuButton}");
        action.AddBinding("<XRController>{LeftHand}/menu");
        action.AddBinding("<Keyboard>/escape");
        action.AddBinding("<Keyboard>/m");
        action.Enable();
        actionRecharger = new InputAction("Recommencer", InputActionType.Button, "<Keyboard>/r");
        actionRecharger.Enable();
    }

    void OnDisable()
    {
        action?.Dispose();
        actionRecharger?.Dispose();
        action = actionRecharger = null;
    }

    void Update()
    {
        if (action != null && action.WasPressedThisFrame()) Basculer();
        if (actionRecharger != null && actionRecharger.WasPressedThisFrame()) Recommencer();

        // Clavier (tests sur PC) : 1, 2, 3… passe au choix suivant de la ligne.
        if (ouvert && Keyboard.current != null)
            for (int i = 0; i < lignes.Count && i < 9; i++)
                if (Keyboard.current[Key.Digit1 + i].wasPressedThisFrame)
                {
                    var o = lignes[i].option;
                    Choisir(o, (o.ChoixActuel + 1) % o.Choix.Length);
                }
    }

    public void Basculer()
    {
        if (ouvert) Fermer(); else Ouvrir();
    }

    public void Ouvrir()
    {
        if (ouvert) return;
        Construire();
        Placer();
        canvas.gameObject.SetActive(true);
        ancienTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        ouvert = true;
        Rafraichir();
        Sons.Jouer2D("UIConfirmer");
    }

    public void Fermer()
    {
        if (!ouvert) return;
        ouvert = false;
        Time.timeScale = ancienTimeScale;
        if (canvas != null) canvas.gameObject.SetActive(false);
        Sons.Jouer2D("UIRetour");
    }

    public void Recommencer()
    {
        ouvert = false;
        Time.timeScale = 1f;
        ReinitialiserScene.Recharger();
    }

    void DonnerArgentTest()
    {
        Argent.Ajouter(argentTest);
        Rafraichir();
        Sons.Jouer2D("UIClic");
    }

    void Choisir(IOptionMenu option, int index)
    {
        option.Choisir(index);
        Rafraichir();
        Sons.Jouer2D("UIClic");
    }

    void Rafraichir()
    {
        if (texteArgent != null) texteArgent.text = $"Argent : {Argent.Solde} $";
        foreach (var (option, fonds) in lignes)
            for (int i = 0; i < fonds.Length; i++)
                fonds[i].color = i == option.ChoixActuel ? Choisi : PasChoisi;
    }

    // Devant les yeux, à plat (le panneau ne penche pas avec la tête).
    void Placer()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 avant = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
        if (avant.sqrMagnitude < 1e-4f) avant = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
        avant.Normalize();
        canvas.transform.SetPositionAndRotation(cam.transform.position + avant * distance + Vector3.down * 0.1f,
            Quaternion.LookRotation(avant, Vector3.up));
        canvas.worldCamera = cam;
    }

    // ---------- Construction du panneau (une fois, en code : pas de prefab à maintenir) ----------

    const float Largeur = 620f, HauteurLigne = 78f, Marge = 24f;

    void Construire()
    {
        if (canvas != null) return;

        var options = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
            .OfType<IOptionMenu>().OrderBy(o => o.Ordre).ToList();
        float hauteur = Marge + 70f + 56f + options.Count * HauteurLigne + 20f + HauteurLigne + Marge;
        if (argentTest > 0) hauteur += HauteurLigne;

        var go = new GameObject("PanneauMenuPause", typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 0;
        // Suit le XR Origin (et donc le bateau) s'il bouge.
        var cam = Camera.main;
        var rig = cam != null ? cam.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() : null;
        go.transform.SetParent(rig != null ? rig.transform : transform, false);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 100;
        go.AddComponent<TrackedDeviceGraphicRaycaster>();
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(Largeur, hauteur);
        rt.localScale = Vector3.one * 0.001f; // 1 pixel = 1 mm

        Rect(go.transform, "Fond", 0f, 0f, Largeur, hauteur).gameObject.AddComponent<Image>().color = Fond;
        float y = Marge;
        Texte(go.transform, "Pause", Marge, y, Largeur - 2 * Marge, 60f, 46f, TextAlignmentOptions.Center);
        y += 70f;
        texteArgent = Texte(go.transform, "", Marge, y, Largeur - 2 * Marge, 46f, 34f, TextAlignmentOptions.Center);
        texteArgent.color = Or;
        texteArgent.textWrappingMode = TextWrappingModes.NoWrap;
        texteArgent.overflowMode = TextOverflowModes.Overflow;
        y += 56f;

        lignes.Clear();
        foreach (var option in options)
        {
            Texte(go.transform, option.Titre, Marge, y, 190f, HauteurLigne - 12f, 30f, TextAlignmentOptions.MidlineLeft);
            int n = option.Choix.Length;
            float x0 = Marge + 200f, l = (Largeur - x0 - Marge - 8f * (n - 1)) / n;
            var fonds = new Image[n];
            for (int i = 0; i < n; i++)
            {
                int index = i;
                var o = option;
                fonds[i] = Bouton(go.transform, option.Choix[i], x0 + i * (l + 8f), y, l, HauteurLigne - 12f, () => Choisir(o, index));
            }
            lignes.Add((option, fonds));
            y += HauteurLigne;
        }

        if (argentTest > 0)
        {
            Texte(go.transform, "Test", Marge, y, 190f, HauteurLigne - 12f, 30f, TextAlignmentOptions.MidlineLeft);
            Bouton(go.transform, $"+{argentTest} $", Marge + 200f, y, Largeur - 2 * Marge - 200f, HauteurLigne - 12f, DonnerArgentTest);
            y += HauteurLigne;
        }

        y += 20f;
        float lb = (Largeur - 2 * Marge - 12f) / 2f;
        Bouton(go.transform, "Reprendre", Marge, y, lb, HauteurLigne - 12f, Fermer).color = Choisi;
        Bouton(go.transform, "Recommencer", Marge + lb + 12f, y, lb, HauteurLigne - 12f, Recommencer).color = new Color(0.62f, 0.25f, 0.22f);

        go.SetActive(false);
    }

    // Rectangle placé depuis le coin haut-gauche du panneau (en pixels).
    static RectTransform Rect(Transform parent, string nom, float x, float y, float l, float h)
    {
        var go = new GameObject(nom, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(l, h);
        return rt;
    }

    static TextMeshProUGUI Texte(Transform parent, string texte, float x, float y, float l, float h, float taille, TextAlignmentOptions alignement)
    {
        var t = Rect(parent, "Texte", x, y, l, h).gameObject.AddComponent<TextMeshProUGUI>();
        t.text = texte;
        t.fontSize = taille;
        t.alignment = alignement;
        t.color = Color.white;
        t.raycastTarget = false;
        return t;
    }

    static Image Bouton(Transform parent, string texte, float x, float y, float l, float h, UnityEngine.Events.UnityAction clic)
    {
        var rt = Rect(parent, "Bouton " + texte, x, y, l, h);
        var image = rt.gameObject.AddComponent<Image>();
        image.color = PasChoisi;
        var bouton = rt.gameObject.AddComponent<Button>();
        var couleurs = bouton.colors;
        couleurs.highlightedColor = new Color(0.85f, 0.92f, 1f); // teinte quand le rayon vise le bouton
        couleurs.pressedColor = new Color(0.7f, 0.7f, 0.7f);
        couleurs.selectedColor = Color.white;
        bouton.colors = couleurs;
        bouton.onClick.AddListener(clic);
        Texte(rt, texte, 0f, 0f, l, h, 26f, TextAlignmentOptions.Center);
        return image;
    }
}
