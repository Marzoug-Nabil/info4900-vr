using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Écran de victoire : tout devient blanc (une sphère blanche autour de la tête cache le monde), avec
/// « Félicitations, vous avez trouvé le trésor ! » et un bouton Recommencer en dessous (rayon de la main + gâchette,
/// ou toucher du doigt ; Entrée ou R au clavier). Le jeu s'arrête (Time.timeScale = 0).
/// Créé en code par Tresor quand la clé ouvre le coffre : pas de prefab.
/// </summary>
public class EcranVictoire : MonoBehaviour
{
    public static bool Affiche => instance != null;
    static EcranVictoire instance;

    const float Duree = 0.8f;   // fondu au blanc (s)
    CanvasGroup groupe;
    Renderer sphere;
    float debut;
    InputAction recommencer;

    public static void Afficher(Material blanc)
    {
        if (instance != null) return;
        var cam = Camera.main;
        if (cam == null) return;
        if (MenuPause.EstOuvert) MenuPause.Instance.Fermer();
        var go = new GameObject("EcranVictoire");
        instance = go.AddComponent<EcranVictoire>();
        instance.Construire(cam, blanc);
    }

    void Construire(Camera cam, Material blanc)
    {
        transform.SetParent(cam.transform, false); // suit la tête

        // Sphère blanche vue de l'intérieur (le monde disparaît), montrée à la fin du fondu.
        if (blanc != null)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = "SphereBlanche";
            Destroy(s.GetComponent<Collider>());
            s.transform.SetParent(transform, false);
            s.transform.localScale = Vector3.one * 3f;
            sphere = s.GetComponent<Renderer>();
            sphere.sharedMaterial = blanc;
            sphere.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sphere.enabled = false;
        }

        // Panneau devant les yeux : grand fond blanc, message, bouton.
        var panneau = new GameObject("Panneau", typeof(RectTransform));
        panneau.layer = LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 0;
        panneau.transform.SetParent(transform, false);
        panneau.transform.localPosition = new Vector3(0f, 0f, 1f);
        var canvas = panneau.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = cam;
        canvas.sortingOrder = 200;
        panneau.AddComponent<TrackedDeviceGraphicRaycaster>();
        groupe = panneau.AddComponent<CanvasGroup>();
        groupe.alpha = 0f;
        var rt = (RectTransform)panneau.transform;
        rt.sizeDelta = new Vector2(1400f, 900f);
        rt.localScale = Vector3.one * 0.001f; // 1 pixel = 1 mm

        var fond = Element(panneau.transform, "Fond", Vector2.zero, new Vector2(6000f, 6000f)).gameObject.AddComponent<Image>();
        fond.color = Color.white;
        fond.raycastTarget = false;

        var titre = Element(panneau.transform, "Message", new Vector2(0f, 120f), new Vector2(1300f, 300f)).gameObject.AddComponent<TextMeshProUGUI>();
        titre.text = "Félicitations, vous avez trouvé le trésor !";
        titre.fontSize = 72f;
        titre.fontStyle = FontStyles.Bold;
        titre.color = new Color(0.12f, 0.1f, 0.06f);
        titre.alignment = TextAlignmentOptions.Center;
        titre.textWrappingMode = TextWrappingModes.Normal;
        titre.raycastTarget = false;

        var bouton = Element(panneau.transform, "BoutonRecommencer", new Vector2(0f, -170f), new Vector2(520f, 130f));
        var image = bouton.gameObject.AddComponent<Image>();
        image.color = new Color(0.85f, 0.62f, 0.12f);
        var b = bouton.gameObject.AddComponent<Button>();
        var couleurs = b.colors;
        couleurs.highlightedColor = new Color(1f, 0.92f, 0.75f);
        couleurs.pressedColor = new Color(0.75f, 0.75f, 0.75f);
        b.colors = couleurs;
        b.onClick.AddListener(Recommencer);
        var texte = Element(bouton, "Texte", Vector2.zero, new Vector2(520f, 130f)).gameObject.AddComponent<TextMeshProUGUI>();
        texte.text = "Recommencer";
        texte.fontSize = 54f;
        texte.fontStyle = FontStyles.Bold;
        texte.color = Color.white;
        texte.alignment = TextAlignmentOptions.Center;
        texte.raycastTarget = false;

        debut = Time.unscaledTime;
        Sons.Jouer2D("Victoire");
        recommencer = new InputAction("Recommencer", InputActionType.Button);
        recommencer.AddBinding("<Keyboard>/enter");
        recommencer.AddBinding("<Keyboard>/r");
        recommencer.Enable();
    }

    static RectTransform Element(Transform parent, string nom, Vector2 position, Vector2 taille)
    {
        var go = new GameObject(nom, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchoredPosition = position;
        rt.sizeDelta = taille;
        return rt;
    }

    void Update()
    {
        float k = Mathf.Clamp01((Time.unscaledTime - debut) / Duree);
        if (groupe != null) groupe.alpha = k;
        if (k >= 1f)
        {
            if (sphere != null && !sphere.enabled) sphere.enabled = true;
            if (Time.timeScale != 0f) Time.timeScale = 0f; // le jeu s'arrête (oxygène, poissons)
        }
        if (recommencer != null && recommencer.WasPressedThisFrame()) Recommencer();
    }

    void Recommencer()
    {
        enabled = false; // sinon Update remet la pause avant le chargement, et la nouvelle partie démarre figée
        Time.timeScale = 1f;
        ReinitialiserScene.Recharger();
    }

    void OnDestroy()
    {
        recommencer?.Dispose();
        if (instance == this) instance = null;
    }
}
