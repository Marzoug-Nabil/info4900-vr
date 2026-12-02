using System;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menus Outils → Ayoube :
///  - « Créer les panneaux » : images des poissons (pour le tableau des prix), images du tutoriel,
///    tableau des prix agrandi, panneau de tutoriel élargi avec une image par étape.
///  - « Placer les panneaux devant la porte (01_Bateau) » : retire le tableau de l'escalier et place
///    le tutoriel et le tableau des prix devant la porte, de chaque côté de l'entrée.
/// Ligne de commande : -executeMethod CreerPanneauxAyoube.LancerCLI (rapport et captures dans Logs/).
/// Pour changer l'allure des images ou des panneaux : modifier ce script puis relancer le menu.
/// </summary>
public static class CreerPanneauxAyoube
{
    const string DossierIcones = "Assets/_Projet/Prefabs/Decor/Vente/Resources/IconesPoissons";
    const string DossierImages = "Assets/_Projet/Prefabs/Interface/Images";
    const string CheminTutoriel = "Assets/_Projet/Prefabs/Interface/PanneauTutoriel.prefab";
    const string CheminTableau = "Assets/_Projet/Prefabs/Decor/Vente/TableauPrix.prefab";
    const string SceneBateau = "Assets/_Projet/Scenes/01_Bateau.unity";

    // ================= Menus =================

    [MenuItem("Outils/Ayoube/Créer les panneaux (images, tableau des prix, tutoriel)")]
    public static void CreerTout()
    {
        Directory.CreateDirectory(DossierIcones);
        Directory.CreateDirectory(DossierImages);
        GenererIconesPoissons();
        EditorApplication.ExecuteMenuItem("Outils/Ayoube/Créer la vente (table des prix, seau, tableau)");
        GenererImagesTutoriel();
        MettreAJourPrefabTutoriel();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Panneaux créés : images des poissons, tableau des prix, tutoriel. " +
                  "Ensuite : Outils → Ayoube → Placer les panneaux devant la porte (01_Bateau).");
    }

    [MenuItem("Outils/Ayoube/Placer les panneaux devant la porte (01_Bateau)")]
    static void PlacerMenu()
    {
        if (!EditorUtility.DisplayDialog("Placer les panneaux",
                "Cela modifie la scène 01_Bateau (scène d'Aaron) : le tableau des prix quitte l'escalier, " +
                "le tutoriel et le tableau vont devant la porte. Continuer ?", "Oui", "Annuler"))
            return;
        PlacerDevantPorte(true, null);
    }

    // ================= Images des poissons =================

    static void GenererIconesPoissons()
    {
        int n = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:EspecePoisson"))
        {
            var espece = AssetDatabase.LoadAssetAtPath<EspecePoisson>(AssetDatabase.GUIDToAssetPath(guid));
            if (espece == null || espece.prefab == null) continue;
            Texture2D tex = Rendre(espece.prefab.gameObject, Vector3.zero, 256, true);
            if (tex == null) continue;
            EnregistrerSprite(tex, $"{DossierIcones}/{espece.name}.png");
            n++;
        }
        Debug.Log($"{n} images de poissons créées dans {DossierIcones}");
    }

    // ================= Images du tutoriel =================

    enum Mise { Avant, Cote, Grip, Gachette }

    static void GenererImagesTutoriel()
    {
        var canne = Charger("Assets/_Projet/Prefabs/Objets/CanneAPeche.prefab");
        var arc = Charger("Assets/_Projet/Prefabs/Objets/Arc.prefab");
        var crochet = Charger("Assets/_Projet/Prefabs/Objets/CrochetMain.prefab");
        var seau = Charger("Assets/_Projet/Prefabs/Decor/Vente/Seau.prefab");
        var dore = AssetDatabase.LoadAssetAtPath<EspecePoisson>(
            AssetDatabase.FindAssets("Espece_Fish2Dore t:EspecePoisson").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault());
        var poisson = dore != null && dore.prefab != null ? dore.prefab.gameObject : null;

        Texture2D rCanne = Rendre(canne, new Vector3(1f, 0.3f, -1f), 384, false);
        Texture2D rArc = Rendre(arc, new Vector3(1f, 0.3f, -1f), 384, false);
        Texture2D rCrochet = Rendre(crochet, new Vector3(1f, 0.3f, -1f), 384, false);
        Texture2D rSeau = Rendre(seau, new Vector3(1f, 0.6f, -1f), 384, false);
        Texture2D rPoisson = Rendre(poisson, Vector3.zero, 384, true);
        Texture2D rCle = Rendre(Charger("Assets/_Projet/Prefabs/Tresor/CleTresor.prefab"), new Vector3(1f, 0.3f, -1f), 384, false);
        Texture2D rCoffre = Rendre(Charger("Assets/_Projet/Prefabs/Tresor/CoffreTresor.prefab"), new Vector3(1f, 0.5f, -1f), 384, false);

        // 1. Bienvenue : le poisson doré et le seau
        var t = NouvelleToile();
        t.Coller(rPoisson, 70, 150, 300);
        t.Coller(rSeau, 250, 20, 250);
        Sauver(t, "Tuto_Bienvenue");

        // 2. Téléportation : joystick droit vers l'avant
        t = NouvelleToile();
        Manette(t, 256f, 250f, 1.05f, Mise.Avant);
        Sauver(t, "Tuto_Teleportation");

        // 3. Rotation : joystick droit à gauche / à droite
        t = NouvelleToile();
        Manette(t, 256f, 250f, 1.05f, Mise.Cote);
        Sauver(t, "Tuto_Rotation");

        // 4. Prendre un objet : la canne, et le grip à serrer
        t = NouvelleToile();
        t.Coller(rCanne, 120, 90, 400);
        Manette(t, 130f, 130f, 0.5f, Mise.Grip);
        Sauver(t, "Tuto_PrendreCanne");

        // 5. Pages : canne, arc, crochet, vente
        t = NouvelleToile();
        t.Coller(rCanne, 100, 100, 410);
        Manette(t, 120f, 125f, 0.5f, Mise.Gachette);
        Sauver(t, "Tuto_Canne");

        t = NouvelleToile();
        t.Coller(rArc, 100, 100, 410);
        Manette(t, 120f, 125f, 0.5f, Mise.Grip);
        Sauver(t, "Tuto_Arc");

        t = NouvelleToile();
        t.Coller(rCrochet, 100, 100, 410);
        Manette(t, 120f, 125f, 0.5f, Mise.Grip);
        Sauver(t, "Tuto_Crochet");

        t = NouvelleToile();
        t.Coller(rPoisson, 30, 220, 240);
        t.Coller(rSeau, 240, 100, 270);
        Sauver(t, "Tuto_Vente");

        // 6. La clé et le coffre au fond du gouffre
        t = NouvelleToile();
        t.Coller(rCoffre, 40, 190, 260);
        t.Coller(rCle, 230, 40, 250);
        Sauver(t, "Tuto_Cle");
    }

    static GameObject Charger(string chemin) => AssetDatabase.LoadAssetAtPath<GameObject>(chemin);

    static Toile NouvelleToile()
    {
        var t = new Toile(512);
        t.Forme(Toile.RectArrondi(256, 256, 250, 250, 40), new Color(0.35f, 0.55f, 0.75f));
        t.Forme(Toile.RectArrondi(256, 256, 246, 246, 36), new Color(0.09f, 0.13f, 0.2f));
        return t;
    }

    static void Sauver(Toile t, string nom)
    {
        Texture2D tex = t.Vers();
        EnregistrerSprite(tex, $"{DossierImages}/{nom}.png");
    }

    // Manette droite vue de face. La partie à utiliser est en orange.
    static void Manette(Toile t, float cx, float cy, float e, Mise mise)
    {
        var corps = new Color(0.3f, 0.33f, 0.4f);
        var clair = new Color(0.72f, 0.75f, 0.8f);
        var orange = new Color(1f, 0.6f, 0.12f);
        float X(float x) => cx + x * e;
        float Y(float y) => cy + y * e;

        t.Forme(Toile.Anneau(X(0), Y(120), 100 * e, 16 * e), corps);                       // anneau de suivi
        t.Forme(Toile.Capsule(X(0), Y(-175), X(0), Y(35), 64 * e), corps);                 // corps
        if (mise == Mise.Grip)
            t.Forme(Toile.ContourCapsule(X(0), Y(-175), X(0), Y(35), 76 * e, 7 * e), orange); // main qui serre
        if (mise == Mise.Gachette)
            t.Forme(Toile.RectArrondi(X(0), Y(78), 52 * e, 12 * e, 6 * e), orange);          // doigt sur la gâchette
        t.Forme(Toile.Cercle(X(-18), Y(0), 36 * e), mise == Mise.Avant || mise == Mise.Cote ? orange : clair);  // joystick
        t.Forme(Toile.Cercle(X(-18), Y(0), 22 * e), corps);
        t.Forme(Toile.Cercle(X(30), Y(-50), 13 * e), clair);                                // boutons A et B
        t.Forme(Toile.Cercle(X(40), Y(-14), 13 * e), clair);

        var blanc = Color.white;
        if (mise == Mise.Avant)
        {
            // Flèche vers le haut (« pousser vers l'avant »)
            t.Forme(Toile.Segment(X(-18), Y(40), X(-18), Y(185), 9 * e), blanc);
            t.Forme(Toile.Segment(X(-18), Y(200), X(-48), Y(165), 9 * e), blanc);
            t.Forme(Toile.Segment(X(-18), Y(200), X(12), Y(165), 9 * e), blanc);
        }
        else if (mise == Mise.Cote)
        {
            // Flèches gauche et droite (« tourner »)
            t.Forme(Toile.Segment(X(-62), Y(0), X(-170), Y(0), 9 * e), blanc);
            t.Forme(Toile.Segment(X(-175), Y(0), X(-145), Y(30), 9 * e), blanc);
            t.Forme(Toile.Segment(X(-175), Y(0), X(-145), Y(-30), 9 * e), blanc);
            t.Forme(Toile.Segment(X(26), Y(0), X(134), Y(0), 9 * e), blanc);
            t.Forme(Toile.Segment(X(139), Y(0), X(109), Y(30), 9 * e), blanc);
            t.Forme(Toile.Segment(X(139), Y(0), X(109), Y(-30), 9 * e), blanc);
        }
    }

    // ================= Prefab du tutoriel =================

    static void MettreAJourPrefabTutoriel()
    {
        GameObject racine = PrefabUtility.LoadPrefabContents(CheminTutoriel);
        try
        {
            // Planche plus large, canvas plus grand
            Transform planche = racine.transform.Find("Planche");
            if (planche != null)
            {
                planche.localScale = new Vector3(1.34f, 0.8f, 0.04f);
                planche.localPosition = new Vector3(0f, 1.45f, 0.03f);
            }
            Transform poteau = racine.transform.Find("Poteau");
            if (poteau != null) poteau.localScale = new Vector3(0.1f, 1.1f, 0.1f);
            if (poteau != null) poteau.localPosition = new Vector3(0f, 0.55f, 0.03f);

            Transform canvas = racine.transform.Find("Canvas");
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1280f, 760f);
            canvas.localPosition = new Vector3(0f, 1.45f, 0f);

            Region(canvas, "TitrePanneau", 0f, 0.89f, 0.7f, 0.98f, 40f);
            Region(canvas, "Compteur", 0.75f, 0.89f, 1f, 0.98f, 40f);
            Region(canvas, "TitreEtape", 0f, 0.77f, 1f, 0.89f, 40f);
            Region(canvas, "TexteEtape", 0f, 0.30f, 0.62f, 0.77f, 40f);
            Region(canvas, "Astuce", 0f, 0.22f, 1f, 0.30f, 40f);
            canvas.Find("TitreEtape").GetComponent<TMP_Text>().fontSize = 54f;
            canvas.Find("TitrePanneau").GetComponent<TMP_Text>().fontSize = 36f;
            var texte = canvas.Find("TexteEtape").GetComponent<TMP_Text>();
            texte.fontSize = 36f;
            texte.fontSizeMax = 36f;
            texte.fontSizeMin = 22f;
            texte.lineSpacing = 8f;

            // Zone d'image à droite du texte
            Transform ancienne = canvas.Find("ImageEtape");
            if (ancienne != null) UnityEngine.Object.DestroyImmediate(ancienne.gameObject);
            var go = new GameObject("ImageEtape", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvas, false);
            var image = go.GetComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{DossierImages}/Tuto_Bienvenue.png");
            Region(canvas, "ImageEtape", 0.64f, 0.27f, 0.97f, 0.77f, 0f);

            // Textes (liste par défaut du script) + image de chaque étape
            var panneau = racine.GetComponent<PanneauTutoriel>();
            var so = new SerializedObject(panneau);
            so.FindProperty("imageEtape").objectReferenceValue = image;

            var temp = new GameObject("temp").AddComponent<PanneauTutoriel>();
            var defauts = new SerializedObject(temp).FindProperty("etapes");
            SerializedProperty etapes = so.FindProperty("etapes");
            etapes.arraySize = defauts.arraySize;
            string[] images =
            {
                "Tuto_Bienvenue", "Tuto_Teleportation", "Tuto_Rotation", "Tuto_PrendreCanne",
                "Tuto_Canne", "Tuto_Arc", "Tuto_Crochet", "Tuto_Vente", "Tuto_Cle"
            };
            for (int i = 0; i < defauts.arraySize; i++)
            {
                SerializedProperty de = defauts.GetArrayElementAtIndex(i);
                SerializedProperty vers = etapes.GetArrayElementAtIndex(i);
                foreach (string champ in new[] { "chapitre", "titre", "texte" })
                    vers.FindPropertyRelative(champ).stringValue = de.FindPropertyRelative(champ).stringValue;
                vers.FindPropertyRelative("condition").intValue = de.FindPropertyRelative("condition").intValue;
                var sprite = i < images.Length ? AssetDatabase.LoadAssetAtPath<Sprite>($"{DossierImages}/{images[i]}.png") : null;
                vers.FindPropertyRelative("image").objectReferenceValue = sprite;
            }
            UnityEngine.Object.DestroyImmediate(temp.gameObject);
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(racine, CheminTutoriel);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(racine);
        }
    }

    static void Region(Transform parent, string nom, float xMin, float yMin, float xMax, float yMax, float margeX)
    {
        var r = parent.Find(nom).GetComponent<RectTransform>();
        r.anchorMin = new Vector2(xMin, yMin);
        r.anchorMax = new Vector2(xMax, yMax);
        r.offsetMin = new Vector2(margeX, 0f);
        r.offsetMax = new Vector2(-margeX, 0f);
    }

    // ================= Placement dans 01_Bateau =================

    // Le tableau des prix quitte l'escalier ; le tutoriel et le tableau vont devant la porte.
    // « rapport » reçoit des détails (ligne de commande).
    static void PlacerDevantPorte(bool sauver, StringBuilder rapport)
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != SceneBateau) scene = EditorSceneManager.OpenScene(SceneBateau, OpenSceneMode.Single);

        GameObject bateau = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "Bateau");
        if (bateau == null) throw new InvalidOperationException("Objet « Bateau » introuvable dans 01_Bateau.");

        Transform spawn = bateau.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "PlayerSpawnPoint");
        var portes = bateau.GetComponentsInChildren<Renderer>(true)
            .Where(r => r.name.IndexOf("Door", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        r.name.IndexOf("Porte", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        if (portes.Count == 0) throw new InvalidOperationException("Aucune porte (objet « Door ») trouvée dans le bateau.");

        Bounds porte = portes[0].bounds;
        foreach (var r in portes) porte.Encapsulate(r.bounds);
        rapport?.AppendLine($"Porte : centre {porte.center}, taille {porte.size} ({portes.Count} objets : " +
                            string.Join(", ", portes.Select(p => p.name)) + ")");

        // Normale de la porte = l'axe le plus mince, tourné vers l'endroit où le joueur apparaît.
        Vector3 versSpawn = spawn != null ? spawn.position - porte.center : Vector3.forward;
        Vector3 normale = porte.size.x < porte.size.z ? Vector3.right : Vector3.forward;
        if (Vector3.Dot(normale, versSpawn) < 0f) normale = -normale;
        Vector3 lateral = Vector3.Cross(Vector3.up, normale);                 // le long de la porte
        float demiLargeur = Mathf.Max(porte.extents.x, porte.extents.z) - 0f;
        if (normale.x != 0f) demiLargeur = porte.extents.z; else demiLargeur = porte.extents.x;
        rapport?.AppendLine($"Normale {normale}, demi-largeur {demiLargeur:0.00}, joueur à {versSpawn.magnitude:0.0} m");

        // On retire l'ancien tableau (escalier) et l'ancien tutoriel ; on remet des prefabs neufs.
        foreach (var vieux in UnityEngine.Object.FindObjectsByType<TableauPrix>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            UnityEngine.Object.DestroyImmediate(vieux.gameObject);
        foreach (var vieux in UnityEngine.Object.FindObjectsByType<PanneauTutoriel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            UnityEngine.Object.DestroyImmediate(vieux.gameObject);
        Physics.SyncTransforms();

        // Le pont devant la porte est étroit (≈ 2,8 m entre les rampes d'escalier) : les deux panneaux sont
        // réduits et se suivent côte à côte, à 1,25 m de la porte. Le niveau du sol est celui du point d'apparition.
        const float echelleTuto = 0.8f, echelleTableau = 0.7f, ecart = 0.1f;
        float largeurTuto = 1.34f * echelleTuto, largeurTableau = 2.26f * echelleTableau;
        float total = largeurTuto + ecart + largeurTableau;
        float sol = spawn != null ? spawn.position.y : porte.min.y;
        Vector3 devant = porte.center + normale * 1.25f;
        Poser(scene, bateau.transform, CheminTutoriel, devant + lateral * (-total * 0.5f + largeurTuto * 0.5f), normale, sol, echelleTuto);
        Poser(scene, bateau.transform, CheminTableau, devant + lateral * (total * 0.5f - largeurTableau * 0.5f), normale, sol, echelleTableau);

        EditorSceneManager.MarkSceneDirty(scene);
        if (sauver) EditorSceneManager.SaveScene(scene);
    }

    static void Poser(UnityEngine.SceneManagement.Scene scene, Transform parent, string chemin, Vector3 position, Vector3 normale, float sol, float echelle)
    {
        // Le panneau regarde le joueur (texte côté -Z du prefab).
        position.y = sol;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(chemin), scene);
        go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-normale));
        go.transform.localScale = Vector3.one * echelle;
        Undo.RegisterCreatedObjectUndo(go, "Panneau devant la porte");
    }

    // ================= Rendu 3D → image =================

    // Photographie un prefab sur fond transparent. Pour un poisson (profil = true) : vue de côté.
    static Texture2D Rendre(GameObject prefab, Vector3 direction, int taille, bool profil)
    {
        if (prefab == null) return null;
        var pru = new PreviewRenderUtility();
        GameObject inst = UnityEngine.Object.Instantiate(prefab);
        try
        {
            pru.AddSingleGO(inst);
            var rends = inst.GetComponentsInChildren<Renderer>()
                .Where(r => r.enabled && !(r is ParticleSystemRenderer) && !(r is TrailRenderer) && !(r is LineRenderer)).ToArray();
            if (rends.Length == 0) return null;
            Bounds b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);

            if (profil) // caméra sur le côté du poisson, un peu au-dessus
                direction = b.size.x >= b.size.z ? new Vector3(0f, 0.25f, -1f) : new Vector3(1f, 0.25f, 0f);

            Camera cam = pru.camera;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.fieldOfView = 25f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 200f;
            float dist = b.extents.magnitude / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.95f;
            cam.transform.position = b.center + direction.normalized * dist;
            cam.transform.LookAt(b.center);
            pru.lights[0].intensity = 1.3f;
            pru.lights[0].transform.rotation = Quaternion.Euler(35f, 40f, 0f);
            pru.lights[1].intensity = 0.7f;
            pru.ambientColor = new Color(0.55f, 0.55f, 0.6f);

            Texture2D surNoir = Photo(pru, taille, Color.black);
            Texture2D surBlanc = Photo(pru, taille, Color.white);
            // Fond noir et fond blanc : l'écart donne la transparence (alpha = 1 - (blanc - noir)).
            var noir = surNoir.GetPixels();
            var blanc = surBlanc.GetPixels();
            for (int i = 0; i < noir.Length; i++)
            {
                float alpha = Mathf.Clamp01(1f - (blanc[i].r - noir[i].r + blanc[i].g - noir[i].g + blanc[i].b - noir[i].b) / 3f);
                noir[i] = alpha > 0.003f ? new Color(noir[i].r / alpha, noir[i].g / alpha, noir[i].b / alpha, alpha) : Color.clear;
                noir[i].r = Mathf.Clamp01(noir[i].r); noir[i].g = Mathf.Clamp01(noir[i].g); noir[i].b = Mathf.Clamp01(noir[i].b);
            }
            var tex = Recadrer(noir, taille);
            UnityEngine.Object.DestroyImmediate(surNoir);
            UnityEngine.Object.DestroyImmediate(surBlanc);
            return tex;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(inst);
            pru.Cleanup();
        }
    }

    // Recadre sur l'objet (carré, petite marge) pour qu'il remplisse l'image.
    static Texture2D Recadrer(Color[] px, int n)
    {
        int minX = n, minY = n, maxX = -1, maxY = -1;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                if (px[y * n + x].a > 0.05f)
                {
                    minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                }
        var source = new Texture2D(n, n, TextureFormat.RGBA32, false);
        source.SetPixels(px);
        source.Apply();
        if (maxX < 0) return source;
        float cote = Mathf.Max(maxX - minX, maxY - minY) * 1.08f + 2f;
        float cx = (minX + maxX) * 0.5f + 0.5f, cy = (minY + maxY) * 0.5f + 0.5f;
        var res = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var sortie = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (cx + ((x + 0.5f) / n - 0.5f) * cote) / n;
                float v = (cy + ((y + 0.5f) / n - 0.5f) * cote) / n;
                sortie[y * n + x] = u < 0f || v < 0f || u > 1f || v > 1f ? Color.clear : source.GetPixelBilinear(u, v);
            }
        res.SetPixels(sortie);
        res.Apply();
        UnityEngine.Object.DestroyImmediate(source);
        return res;
    }

    static Texture2D Photo(PreviewRenderUtility pru, int taille, Color fond)
    {
        pru.camera.backgroundColor = fond;
        pru.BeginStaticPreview(new Rect(0, 0, taille, taille));
        pru.Render(true, false);
        Texture result = pru.EndStaticPreview();
        var tex = new Texture2D(taille, taille, TextureFormat.RGBA32, false);
        var rt = RenderTexture.GetTemporary(taille, taille, 0);
        Graphics.Blit(result, rt);
        var actif = RenderTexture.active;
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, taille, taille), 0, 0);
        tex.Apply();
        RenderTexture.active = actif;
        RenderTexture.ReleaseTemporary(rt);
        return tex;
    }

    static void EnregistrerSprite(Texture2D tex, string chemin)
    {
        File.WriteAllBytes(chemin, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(chemin, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(chemin);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.spritePixelsPerUnit = tex.width;   // 1 mètre de large : le script règle la taille
        imp.maxTextureSize = 512;
        imp.SaveAndReimport();
    }

    // ================= Ligne de commande =================

    // Seulement les images et les prefabs (sans toucher à la scène 01_Bateau).
    public static void CreerToutCLI()
    {
        int code = 0;
        try { CreerTout(); }
        catch (Exception e) { Debug.LogError("CreerPanneauxAyoube : " + e); code = 1; }
        EditorApplication.Exit(code);
    }

    public static void LancerCLI()
    {
        var rapport = new StringBuilder();
        int code = 0;
        try
        {
            CreerTout();
            PlacerDevantPorte(true, rapport);
            Captures(rapport);
        }
        catch (Exception e)
        {
            rapport.AppendLine("ERREUR : " + e);
            code = 1;
        }
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/VerificationPanneaux.txt", rapport.ToString());
        Debug.Log("CreerPanneauxAyoube :\n" + rapport);
        EditorApplication.Exit(code);
    }

    // Diagnostic : vues de la porte et des panneaux (Logs/Diag_*.png).
    public static void DiagCLI()
    {
        var rapport = new StringBuilder();
        try
        {
            var scene = EditorSceneManager.OpenScene(SceneBateau, OpenSceneMode.Single);
            var bateau = scene.GetRootGameObjects().First(o => o.name == "Bateau");
            var spawn = bateau.GetComponentsInChildren<Transform>(true).First(t => t.name == "PlayerSpawnPoint");
            var porte = bateau.GetComponentsInChildren<Renderer>(true).Where(r => r.name.Contains("Door")).ToList();
            Bounds b = porte[0].bounds;
            foreach (var r in porte) b.Encapsulate(r.bounds);
            var tab = UnityEngine.Object.FindAnyObjectByType<TableauPrix>();
            var tuto = UnityEngine.Object.FindAnyObjectByType<PanneauTutoriel>();
            rapport.AppendLine($"spawn {spawn.position}  porte {b.center}  tableau {tab.transform.position}  tuto {tuto.transform.position}");
            tab.Construire();
            Vector3 oeil = spawn.position + Vector3.up * 1.6f;
            Prendre("Logs/Diag_Spawn.png", oeil, Quaternion.LookRotation(b.center - oeil), 70f, 1280, 800);
            Vector3 c = (b.center + spawn.position) * 0.5f;
            PrendreOrtho("Logs/Diag_Dessus.png", new Vector3(c.x, spawn.position.y + 2.6f, c.z), 5f, 1000, 1000);
            tab.Vider();
        }
        catch (Exception e) { rapport.AppendLine("ERREUR : " + e); }
        File.WriteAllText("Logs/Diag.txt", rapport.ToString());
        EditorApplication.Exit(0);
    }

    static void PrendreOrtho(string fichier, Vector3 position, float taille, int l, int h)
    {
        var go = new GameObject("CameraCapture");
        var cam = go.AddComponent<Camera>();
        cam.transform.SetPositionAndRotation(position, Quaternion.Euler(90f, 0f, 0f));
        cam.orthographic = true;
        cam.orthographicSize = taille;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 4f;
        var rt = new RenderTexture(l, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(l, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, l, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(fichier, tex.EncodeToPNG());
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(go);
    }

    static void Captures(StringBuilder rapport)
    {
        var tableau = UnityEngine.Object.FindAnyObjectByType<TableauPrix>();
        var tuto = UnityEngine.Object.FindAnyObjectByType<PanneauTutoriel>();
        var spawn = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).First(t => t.name == "PlayerSpawnPoint");
        tableau.Construire();       // seulement pour la photo (retiré avant de sauvegarder)

        Vector3 oeil = spawn.position + Vector3.up * 1.6f;
        Vector3 milieu = (tableau.transform.position + tuto.transform.position) * 0.5f + Vector3.up * 1.5f;
        Prendre("Logs/Panneaux_Depart.png", oeil, Quaternion.LookRotation(milieu - oeil), 80f, 1280, 800);
        Prendre("Logs/Panneaux_Dessus.png", new Vector3(milieu.x, spawn.position.y + 2.6f, milieu.z + 1.5f), Quaternion.Euler(90f, 0f, 0f), 60f, 1000, 1000);
        Vector3 d1 = tableau.transform.position + tableau.transform.forward * -1.5f + Vector3.up * 1.4f;
        Prendre("Logs/Panneaux_Tableau.png", d1, Quaternion.LookRotation(tableau.transform.position + Vector3.up * 1.0f - d1), 60f, 1280, 800);
        Vector3 d2 = tuto.transform.position + tuto.transform.forward * -1.3f + Vector3.up * 1.4f;
        Prendre("Logs/Panneaux_Tutoriel.png", d2, Quaternion.LookRotation(tuto.transform.position + Vector3.up * 1.1f - d2), 60f, 1280, 800);
        tableau.Vider();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        rapport.AppendLine("Captures : Logs/Panneaux_*.png");
    }

    static void Prendre(string fichier, Vector3 position, Quaternion rotation, float fov, int l, int h)
    {
        var go = new GameObject("CameraCapture");
        var cam = go.AddComponent<Camera>();
        cam.transform.SetPositionAndRotation(position, rotation);
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 500f;
        cam.clearFlags = CameraClearFlags.Skybox;
        var rt = new RenderTexture(l, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        var actif = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(l, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, l, h), 0, 0);
        tex.Apply();
        RenderTexture.active = actif;
        Directory.CreateDirectory("Logs");
        File.WriteAllBytes(fichier, tex.EncodeToPNG());
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(go);
        UnityEngine.Object.DestroyImmediate(tex);
    }

    // ================= Petit moteur de dessin (formes lissées) =================

    sealed class Toile
    {
        readonly int n;
        readonly Color[] px;

        public Toile(int taille)
        {
            n = taille;
            px = new Color[n * n];
        }

        public delegate float Distance(float x, float y);

        // Dessine une forme (distance signée < 0 à l'intérieur), bords adoucis.
        public void Forme(Distance d, Color c)
        {
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float a = Mathf.Clamp01(0.5f - d(x + 0.5f, y + 0.5f));
                    if (a > 0f) Melanger(x, y, c, a);
                }
        }

        void Melanger(int x, int y, Color c, float a)
        {
            Color d = px[y * n + x];
            float sa = c.a * a;
            float oa = sa + d.a * (1f - sa);
            if (oa <= 0f) return;
            px[y * n + x] = new Color(
                (c.r * sa + d.r * d.a * (1f - sa)) / oa,
                (c.g * sa + d.g * d.a * (1f - sa)) / oa,
                (c.b * sa + d.b * d.a * (1f - sa)) / oa, oa);
        }

        // Colle une image (carrée) dont le coin bas-gauche est en (x0, y0).
        public void Coller(Texture2D src, int x0, int y0, int taille)
        {
            if (src == null) return;
            for (int y = 0; y < taille; y++)
                for (int x = 0; x < taille; x++)
                {
                    int dx = x0 + x, dy = y0 + y;
                    if (dx < 0 || dy < 0 || dx >= n || dy >= n) continue;
                    Color c = src.GetPixelBilinear((x + 0.5f) / taille, (y + 0.5f) / taille);
                    if (c.a > 0f) Melanger(dx, dy, new Color(c.r, c.g, c.b, 1f), c.a);
                }
        }

        public Texture2D Vers()
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        public static Distance Cercle(float cx, float cy, float r) =>
            (x, y) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

        public static Distance Anneau(float cx, float cy, float r, float epaisseur) =>
            (x, y) => Mathf.Abs(Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r) - epaisseur * 0.5f;

        public static Distance RectArrondi(float cx, float cy, float demiL, float demiH, float r) => (x, y) =>
        {
            float qx = Mathf.Abs(x - cx) - (demiL - r), qy = Mathf.Abs(y - cy) - (demiH - r);
            return Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                   + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        };

        public static Distance Segment(float ax, float ay, float bx, float by, float r) =>
            (x, y) => DistSegment(x, y, ax, ay, bx, by) - r;

        public static Distance Capsule(float ax, float ay, float bx, float by, float r) => Segment(ax, ay, bx, by, r);

        public static Distance ContourCapsule(float ax, float ay, float bx, float by, float r, float epaisseur) =>
            (x, y) => Mathf.Abs(DistSegment(x, y, ax, ay, bx, by) - r) - epaisseur * 0.5f;

        static float DistSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float abx = bx - ax, aby = by - ay;
            float t = Mathf.Clamp01(((px - ax) * abx + (py - ay) * aby) / (abx * abx + aby * aby + 1e-6f));
            float dx = px - (ax + abx * t), dy = py - (ay + aby * t);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }
    }
}
