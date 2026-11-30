using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menu Outils → Noah → Argent au-dessus de la caisse (01_Bateau). Relançable sans doublons.
/// Ajoute au-dessus de la caisse de dépôt (ZoneDepotPoissons) le montant du portefeuille (AffichageArgent) :
/// « ARGENT » puis « 1234 $ », tourné vers le joueur, qui grossit et passe en jaune à chaque vente.
/// Ligne de commande : -executeMethod ArgentCaisseNoah.LancerCLI (capture dans Logs/ArgentCaisse).
/// </summary>
public static class ArgentCaisseNoah
{
    const string Scene = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string Nom = "AffichageArgentCaisse";
    const string Sortie = "Logs/ArgentCaisse";
    const float Hauteur = 0.55f; // au-dessus du haut de la caisse (m)

    [MenuItem("Outils/Noah/Argent au-dessus de la caisse (01_Bateau)")]
    static void Menu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Appliquer();
    }

    public static void LancerCLI()
    {
        Appliquer();
        EditorApplication.Exit(0);
    }

    static void Appliquer()
    {
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var depot = Object.FindObjectsByType<ZoneDepotPoissons>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        if (depot == null) { Debug.LogError("01_Bateau : ZoneDepotPoissons introuvable."); return; }
        foreach (var vieux in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == Nom).ToArray())
            Object.DestroyImmediate(vieux.gameObject);

        Bounds b = depot.GetComponent<Collider>().bounds;
        var racine = new GameObject(Nom).transform;
        racine.SetParent(depot.transform, true);
        racine.position = new Vector3(b.center.x, b.max.y + Hauteur, b.center.z);
        racine.rotation = Quaternion.identity;
        Vector3 s = depot.transform.lossyScale;
        racine.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z); // taille en mètres, quelle que soit l'échelle de la caisse

        var titre = Texte(racine, "Titre", "ARGENT", new Vector3(0f, 0.2f, 0f), 1.2f, new Color(1f, 0.92f, 0.7f));
        titre.fontStyle = FontStyles.Bold;
        var montant = Texte(racine, "Montant", "0 $", Vector3.zero, 3.2f, Color.white);
        montant.fontStyle = FontStyles.Bold;

        var affichage = racine.gameObject.AddComponent<AffichageArgent>();
        var so = new SerializedObject(affichage);
        so.FindProperty("texte").objectReferenceValue = montant;
        so.FindProperty("format").stringValue = "{0} $";
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"01_Bateau : argent affiché au-dessus de {depot.name} ({racine.position}).");
        Capture(racine.position);
    }

    static TextMeshPro Texte(Transform parent, string nom, string texte, Vector3 position, float taille, Color couleur)
    {
        var t = new GameObject(nom).AddComponent<TextMeshPro>();
        t.transform.SetParent(parent, false);
        t.transform.localPosition = position;
        t.rectTransform.sizeDelta = new Vector2(2f, 0.4f);
        t.text = texte;
        t.fontSize = taille;
        t.color = couleur;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow; // gros montants : jamais coupés
        t.outlineWidth = 0.2f;
        t.outlineColor = new Color32(20, 14, 6, 255);
        return t;
    }

    static void Capture(Vector3 cible)
    {
        Directory.CreateDirectory(Sortie);
        var cam = new GameObject("Cam").AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.fieldOfView = 60f;
        // Le texte regarde vers -Z au repos (AffichageArgent le tourne vers le joueur en jeu).
        Vector3 oeil = cible + new Vector3(0f, 0.2f, -2.5f);
        cam.transform.SetPositionAndRotation(oeil, Quaternion.LookRotation(cible - oeil + Vector3.down * 0.5f));
        var rt = new RenderTexture(900, 650, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(900, 650, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 900, 650), 0, 0);
        File.WriteAllBytes(Path.Combine(Sortie, "caisse.png"), tex.EncodeToPNG());
        RenderTexture.active = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(cam.gameObject);
    }
}
