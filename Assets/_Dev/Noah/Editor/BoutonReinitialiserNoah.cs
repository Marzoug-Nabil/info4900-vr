using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Menu Outils → Noah → Bouton de réinitialisation des objets (01_Bateau). Relançable sans doublons.
/// Pose un bouton rouge sur un petit pied, à côté du râtelier (FishingToolRack), côté pont : un appui remet
/// la canne, l'arc, les flèches et le crochet à leur place de départ (BoutonReinitialiser).
/// Ligne de commande : -executeMethod BoutonReinitialiserNoah.LancerCLI (rapport et captures dans Logs/Bouton).
/// </summary>
public static class BoutonReinitialiserNoah
{
    const string Scene = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string Sortie = "Logs/Bouton";
    const string Nom = "BoutonReinitialiser";
    const string DossierMateriaux = "Assets/_Projet/Materials/Objets";
    const float Hauteur = 0.95f;       // dessus du bouton au-dessus du pont (m)
    const float Inclinaison = 35f;     // le dessus du bouton penche vers le joueur (degrés)
    const float DecalageLong = 0.85f;  // après le dernier objet du râtelier, le long du bastingage (m)

    static readonly StringBuilder rapport = new StringBuilder();

    [MenuItem("Outils/Noah/Bouton de réinitialisation des objets (01_Bateau)")]
    static void Menu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Appliquer();
        Debug.Log("[Bouton réinitialiser]\n" + rapport);
    }

    public static void LancerCLI()
    {
        Appliquer();
        EditorApplication.Exit(0);
    }

    static void Appliquer()
    {
        rapport.Clear();
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        Directory.CreateDirectory(Sortie);

        Transform ratelier = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(t => t.name == "FishingToolRack");
        if (ratelier == null) { rapport.AppendLine("[ÉCHEC] FishingToolRack introuvable"); return; }

        var ancien = ratelier.Find(Nom);
        if (ancien != null) Object.DestroyImmediate(ancien.gameObject);

        Transform bouton = Creer(ratelier);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Captures(bouton, ratelier);
        File.WriteAllText(Path.Combine(Sortie, "rapport.txt"), rapport.ToString());
    }

    static Transform Creer(Transform ratelier)
    {
        // Objets à remettre : ceux du râtelier, et les crochets posés tout près.
        var objets = ratelier.GetComponentsInChildren<XRGrabInteractable>(true).ToList();
        foreach (var c in Object.FindObjectsByType<CrochetMain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var g = c.GetComponent<XRGrabInteractable>();
            if (g != null && !objets.Contains(g) && Vector3.Distance(c.transform.position, ratelier.position) < 2f) objets.Add(g);
        }
        rapport.AppendLine("Objets remis à leur place : " + string.Join(", ", objets.Select(o => o.name)));

        // Côté pont : vers le centre du bateau (le râtelier est contre le bastingage).
        Transform bateau = ratelier.parent != null ? ratelier.parent : ratelier;
        Vector3 centre = Limites(bateau).center;
        Vector3 versPont = Vector3.ProjectOnPlane(centre - ratelier.position, Vector3.up);
        Vector3 cote = Vector3.Dot(versPont, ratelier.right) >= 0f ? ratelier.right : -ratelier.right;

        // Le long du râtelier : après l'objet le plus loin (l'arc), du côté où il y a de la place.
        Vector3 axe = Vector3.ProjectOnPlane(ratelier.forward, Vector3.up).normalized;
        float fin = objets.Max(o => Vector3.Dot(o.transform.position - ratelier.position, axe));
        Vector3 pied = ratelier.position + axe * (fin + DecalageLong) + cote * 0.1f;

        // Pont sous le bouton.
        float sol = ratelier.position.y;
        if (Physics.Raycast(pied + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore))
            sol = hit.point.y;
        pied.y = sol;
        rapport.AppendLine($"Bouton : pied {pied} (pont à y = {sol:F2}), côté pont {cote}");

        Material socle = Materiau("BoutonSocle", new Color(0.18f, 0.16f, 0.14f), 0.35f, 0.6f);
        Material rouge = Materiau("BoutonRouge", new Color(0.85f, 0.08f, 0.06f), 0f, 0.75f);
        Material jaune = Materiau("BoutonJaune", new Color(0.95f, 0.75f, 0.1f), 0f, 0.4f);

        var racine = new GameObject(Nom).transform;
        racine.SetParent(ratelier, false);
        racine.SetPositionAndRotation(pied, Quaternion.LookRotation(axe, Vector3.up));
        // Repère : X local = côté pont (vers le joueur), Y = haut.
        if (Vector3.Dot(racine.right, cote) < 0f) racine.rotation = Quaternion.LookRotation(-axe, Vector3.up);

        // Pied et socle.
        Forme(PrimitiveType.Cylinder, "Pied", racine, new Vector3(0f, (Hauteur - 0.04f) * 0.5f, 0f), Quaternion.identity,
              new Vector3(0.06f, (Hauteur - 0.04f) * 0.5f, 0.06f), socle);
        Forme(PrimitiveType.Cylinder, "Base", racine, new Vector3(0f, 0.015f, 0f), Quaternion.identity,
              new Vector3(0.22f, 0.015f, 0.22f), socle);

        // Tête inclinée vers le joueur (rotation autour de Z : le haut penche vers +X).
        var tete = new GameObject("Tete").transform;
        tete.SetParent(racine, false);
        tete.localPosition = new Vector3(0f, Hauteur - 0.03f, 0f);
        tete.localRotation = Quaternion.Euler(0f, 0f, -Inclinaison);
        Forme(PrimitiveType.Cube, "Boitier", tete, new Vector3(0f, 0f, 0f), Quaternion.identity, new Vector3(0.16f, 0.05f, 0.16f), socle);
        Forme(PrimitiveType.Cylinder, "Anneau", tete, new Vector3(0f, 0.027f, 0f), Quaternion.identity, new Vector3(0.13f, 0.004f, 0.13f), jaune);
        var capuchon = Forme(PrimitiveType.Cylinder, "Capuchon", tete, new Vector3(0f, 0.04f, 0f), Quaternion.identity,
                             new Vector3(0.1f, 0.014f, 0.1f), rouge);

        // Zone d'appui : un peu plus grande que le bouton (main, manette ou rayon).
        var zone = tete.gameObject.AddComponent<BoxCollider>();
        zone.center = new Vector3(0f, 0.035f, 0f);
        zone.size = new Vector3(0.17f, 0.08f, 0.17f);

        // Étiquette au-dessus, tournée vers le joueur.
        var etiquette = new GameObject("Etiquette").transform;
        etiquette.SetParent(racine, false);
        etiquette.localPosition = new Vector3(0f, Hauteur + 0.2f, 0f);
        etiquette.rotation = Quaternion.LookRotation(-cote, Vector3.up) * Quaternion.Euler(10f, 0f, 0f);
        Forme(PrimitiveType.Cube, "Plaque", etiquette, new Vector3(0f, 0f, 0.006f), Quaternion.identity, new Vector3(0.36f, 0.13f, 0.01f), socle);
        var texte = new GameObject("Texte").AddComponent<TextMeshPro>();
        texte.transform.SetParent(etiquette, false);
        texte.rectTransform.sizeDelta = new Vector2(0.34f, 0.12f);
        texte.text = "<b>RÉINITIALISER</b>\n<size=60%>remet les objets à leur place</size>";
        texte.fontSize = 0.55f;
        texte.color = new Color(1f, 0.92f, 0.7f);
        texte.alignment = TextAlignmentOptions.Center;
        texte.textWrappingMode = TextWrappingModes.NoWrap;
        texte.enableAutoSizing = true;
        texte.fontSizeMin = 0.2f;
        texte.fontSizeMax = 0.55f;

        // Interactions et logique.
        var interactable = racine.gameObject.AddComponent<XRSimpleInteractable>();
        interactable.colliders.Clear();
        interactable.colliders.Add(zone);
        var logique = racine.gameObject.AddComponent<BoutonReinitialiser>();
        logique.capuchon = capuchon;
        logique.objets = objets;
        return racine;
    }

    static Transform Forme(PrimitiveType type, string nom, Transform parent, Vector3 position, Quaternion rotation, Vector3 echelle, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = nom;
        Object.DestroyImmediate(go.GetComponent<Collider>()); // seule la zone d'appui compte
        go.transform.SetParent(parent, false);
        go.transform.SetLocalPositionAndRotation(position, rotation);
        go.transform.localScale = echelle;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    static Material Materiau(string nom, Color couleur, float metal, float lisse)
    {
        string chemin = $"{DossierMateriaux}/{nom}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null)
        {
            Directory.CreateDirectory(DossierMateriaux);
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, chemin);
        }
        m.SetColor("_BaseColor", couleur);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", lisse);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Bounds Limites(Transform t)
    {
        var rendus = t.GetComponentsInChildren<Renderer>();
        if (rendus.Length == 0) return new Bounds(t.position, Vector3.zero);
        Bounds b = rendus[0].bounds;
        foreach (var r in rendus) b.Encapsulate(r.bounds);
        return b;
    }

    // ---------- Captures ----------

    static void Captures(Transform bouton, Transform ratelier)
    {
        Vector3 cote = bouton.right, haut = bouton.position + Vector3.up * Hauteur;
        Capture("joueur.png", haut + cote * 1.6f + Vector3.up * 0.7f - bouton.forward * 0.6f, haut - bouton.forward * 0.4f);
        Capture("proche.png", haut + cote * 0.55f + Vector3.up * 0.35f, haut + Vector3.up * 0.05f);
        Capture("ratelier.png", ratelier.position + cote * 2.6f + Vector3.up * 1.7f, (ratelier.position + bouton.position) * 0.5f + Vector3.up * 0.9f);
    }

    static void Capture(string nom, Vector3 oeil, Vector3 cible)
    {
        var go = new GameObject("CamCapture");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 70f;
        cam.nearClipPlane = 0.02f;
        go.transform.SetPositionAndRotation(oeil, Quaternion.LookRotation(cible - oeil));
        var rt = new RenderTexture(1000, 700, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1000, 700, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1000, 700), 0, 0);
        File.WriteAllBytes(Path.Combine(Sortie, nom), tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
    }
}
