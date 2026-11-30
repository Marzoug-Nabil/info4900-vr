using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menu Outils → Noah → Affiches et téléportation du dépôt (01_Bateau). Relançable sans doublons.
/// - Tableau des prix et panneau du tutoriel deux fois plus grands, écartés pour tenir entre les escaliers.
/// - Affiche de la bouteille d'oxygène (même style que le tableau des prix), à droite de la bouteille :
///   ce qu'elle apporte, avec les vraies valeurs lues dans la scène (ApneeJoueur, PropulseurPoignet, BouteilleOxygene).
/// - Point de téléportation du dépôt (DestinationDepot) 20 % plus près de la caisse à poissons.
/// Ligne de commande : -executeMethod AmenagerBateauNoah.LancerCLI (rapport et captures dans Logs/AmenagerBateau).
/// </summary>
public static class AmenagerBateauNoah
{
    const string Scene = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string Sortie = "Logs/AmenagerBateau";
    const float EchelleTableau = 1.4f;   // était 0,7
    const float EchelleTutoriel = 1.6f;  // était 0,8
    const float DistanceDepotAvant = 1.07f; // distance d'origine du point de téléportation à la caisse (m)

    static readonly StringBuilder rapport = new StringBuilder();

    [MenuItem("Outils/Noah/Affiches et téléportation du dépôt (01_Bateau)")]
    static void Menu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Appliquer();
        Debug.Log("[Aménager bateau]\n" + rapport);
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

        Transform tableau = Trouver("TableauPrix"), tutoriel = Trouver("PanneauTutoriel");
        if (tableau != null && tutoriel != null) AgrandirAffiches(tableau, tutoriel);
        CreerAfficheBouteille(tableau);
        RapprocherDepot();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Captures();
        File.WriteAllText(Path.Combine(Sortie, "rapport.txt"), rapport.ToString());
    }

    static Transform Trouver(string nom)
    {
        var t = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(o => o.name == nom);
        if (t == null) rapport.AppendLine($"[ÉCHEC] {nom} introuvable");
        return t;
    }

    // ---------- 1. Affiches deux fois plus grandes ----------

    static void AgrandirAffiches(Transform tableau, Transform tutoriel)
    {
        tableau.localScale = Vector3.one * EchelleTableau;
        tutoriel.localScale = Vector3.one * EchelleTutoriel;
        Physics.SyncTransforms();

        // Largeur réelle de chaque affiche (sans ce qui est construit au lancement).
        float demiTab = LargeurMonde(tableau) * 0.5f, demiTuto = LargeurMonde(tutoriel) * 0.5f;

        // Place disponible entre les escaliers, mesurée à hauteur de poitrine au milieu des deux affiches.
        Vector3 milieu = (tableau.position + tutoriel.position) * 0.5f;
        float sol = milieu.y;
        Vector3 axe = (tableau.position - tutoriel.position); axe.y = 0f; axe.Normalize(); // du tutoriel vers le tableau
        float cote1 = Libre(milieu, axe, sol, tableau, tutoriel), cote2 = Libre(milieu, -axe, sol, tableau, tutoriel);
        float place = cote1 + cote2;
        float marge = Mathf.Max(0.05f, (place - 2f * (demiTab + demiTuto)) / 3f);
        rapport.AppendLine($"Affiches : tableau {2f * demiTab:F2} m, tutoriel {2f * demiTuto:F2} m de large ; place entre les escaliers {place:F2} m, marge {marge:F2} m");

        // De gauche à droite le long de l'axe : bord, marge, tutoriel, marge, tableau, marge, bord.
        Vector3 bord = milieu - axe * cote2;
        Vector3 centreTuto = bord + axe * (marge + demiTuto);
        Vector3 centreTab = centreTuto + axe * (demiTuto + marge + demiTab);
        tutoriel.position = new Vector3(centreTuto.x, tutoriel.position.y, centreTuto.z);
        tableau.position = new Vector3(centreTab.x, tableau.position.y, centreTab.z);
        rapport.AppendLine($"  tableau à {tableau.position}, tutoriel à {tutoriel.position}");
        if (place < 2f * (demiTab + demiTuto)) rapport.AppendLine("  [ATTENTION] Les affiches touchent les escaliers : place trop petite");
    }

    // Distance libre depuis « depart » dans la direction donnée, à 1,0 et 1,5 m au-dessus du pont (8 m au plus).
    static float Libre(Vector3 depart, Vector3 direction, float sol, params Transform[] ignorer)
    {
        float libre = 8f;
        foreach (float h in new[] { 0.5f, 1.0f, 1.5f })
        {
            var o = new Vector3(depart.x, sol + h, depart.z);
            foreach (var hit in Physics.RaycastAll(o, direction, 8f, ~0, QueryTriggerInteraction.Ignore))
                if (!ignorer.Any(t => hit.transform.IsChildOf(t)) && hit.distance < libre) libre = hit.distance;
        }
        return libre;
    }

    static float LargeurMonde(Transform t)
    {
        var rendus = t.GetComponentsInChildren<Renderer>(true).Where(r => !(r is TMP_SubMesh) && r.GetComponent<TMP_Text>() == null).ToArray();
        if (rendus.Length == 0) return 0.5f;
        Bounds b = rendus[0].bounds;
        foreach (var r in rendus) b.Encapsulate(r.bounds);
        return b.size.x;
    }

    // ---------- 2. Affiche de la bouteille d'oxygène ----------

    static void CreerAfficheBouteille(Transform tableau)
    {
        var bouteille = Object.FindAnyObjectByType<BouteilleOxygene>(FindObjectsInactive.Include);
        if (bouteille == null) { rapport.AppendLine("[ÉCHEC] BouteilleOxygene introuvable"); return; }
        Transform caisse = bouteille.transform.parent != null ? bouteille.transform.parent : bouteille.transform;

        // Vraies valeurs, lues dans la scène.
        var apnee = Object.FindAnyObjectByType<ApneeJoueur>(FindObjectsInactive.Include);
        var propulseur = Object.FindAnyObjectByType<PropulseurPoignet>(FindObjectsInactive.Include);
        float sans = apnee != null ? new SerializedObject(apnee).FindProperty("dureeApnee").floatValue : 40f;
        float avec = apnee != null ? new SerializedObject(apnee).FindProperty("dureeBouteille").floatValue : 150f;
        float vitesse = propulseur != null ? propulseur.vitesseMax : 2.7f;
        float bonus = propulseur != null ? propulseur.bonusBouteille : 1.5f;
        int prix = new SerializedObject(bouteille).FindProperty("prix").intValue;
        float lampeAuto = 5f; // LampePoche.profondeurAuto (valeur par défaut)
        rapport.AppendLine($"Bouteille : prix {prix} $, apnée {sans} s → {avec} s, propulseur {vitesse} → {vitesse * bonus} m/s (×{bonus})");

        // Remplace l'ancienne affiche (menu relancé).
        foreach (var vieux in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == "AfficheBouteille").ToArray())
            Object.DestroyImmediate(vieux.gameObject);

        // Mêmes matériaux que le tableau des prix.
        Material bois = null, fond = null;
        if (tableau != null)
        {
            bois = tableau.Find("Cadre")?.GetComponent<Renderer>()?.sharedMaterial;
            fond = tableau.Find("Panneau")?.GetComponent<Renderer>()?.sharedMaterial;
        }

        var racine = new GameObject("AfficheBouteille").transform;
        racine.SetParent(caisse.parent, false); // dans le bateau : elle bouge avec lui
        racine.localScale = Vector3.one * 0.75f;
        // Construction dans le repère du tableau des prix (le joueur est du côté -Z ; planche 2,16 x 1,5).
        const float hautPlanche = 2.6f;
        Cube("PoteauGauche", racine, new Vector3(-0.95f, hautPlanche * 0.5f, 0.05f), new Vector3(0.09f, hautPlanche, 0.07f), bois);
        Cube("PoteauDroit", racine, new Vector3(0.95f, hautPlanche * 0.5f, 0.05f), new Vector3(0.09f, hautPlanche, 0.07f), bois);
        Cube("Cadre", racine, new Vector3(0f, hautPlanche, 0.02f), new Vector3(2.26f, 1.6f, 0.04f), bois);
        Cube("Panneau", racine, new Vector3(0f, hautPlanche, 0f), new Vector3(2.16f, 1.5f, 0.04f), fond);

        var contenu = new GameObject("Contenu").transform;
        contenu.SetParent(racine, false);
        contenu.localPosition = new Vector3(0f, hautPlanche, -0.03f);

        Color or = new Color(1f, 0.84f, 0.2f), gris = new Color(0.75f, 0.78f, 0.82f);
        Texte(contenu, "Titre", "BOUTEILLE D'OXYGÈNE", new Vector3(0f, 0.6f, 0f), new Vector2(2f, 0.2f), 1.3f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
        Texte(contenu, "SousTitre", $"Prends-la sur sa caisse pour l'acheter : {prix} $", new Vector3(0f, 0.44f, 0f), new Vector2(2f, 0.09f), 0.55f, FontStyles.Normal, gris, TextAlignmentOptions.Center);

        string vitesseTxt(float v) => v.ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"));
        var lignes = new (string titre, string detail, Color couleur)[]
        {
            ($"+{Duree(avec - sans)} de plongée", $"Sous l'eau : {Duree(sans)} sans bouteille → {Duree(avec)} avec", new Color(0.45f, 0.9f, 0.55f)),
            ("Montre de plongée au poignet", "Elle affiche l'oxygène qu'il te reste", new Color(0.4f, 0.75f, 1f)),
            ($"+{Mathf.RoundToInt((bonus - 1f) * 100f)} % de vitesse au propulseur", $"Propulseur du bras : {vitesseTxt(vitesse)} → {vitesseTxt(vitesse * bonus)} m/s", new Color(1f, 0.55f, 0.45f)),
            ("Lampe de plongée au poignet", $"S'allume seule sous {lampeAuto:0} m ; bouton B (Y si gaucher)", new Color(1f, 0.85f, 0.3f)),
        };
        for (int i = 0; i < lignes.Length; i++)
        {
            float y = 0.25f - i * 0.27f;
            Bande(contenu, "Bande" + i, new Vector3(-0.92f, y - 0.05f, 0f), new Vector2(0.035f, 0.21f), lignes[i].couleur);
            Texte(contenu, "Avantage" + i, lignes[i].titre, new Vector3(0.06f, y, 0f), new Vector2(1.84f, 0.12f), 0.82f, FontStyles.Bold, or, TextAlignmentOptions.Left, true);
            Texte(contenu, "Detail" + i, lignes[i].detail, new Vector3(0.06f, y - 0.11f, 0f), new Vector2(1.84f, 0.09f), 0.64f, FontStyles.Normal, gris, TextAlignmentOptions.Left, true);
        }

        // À droite de la bouteille pour le joueur qui la regarde depuis son point de téléportation (il regarde vers +Z).
        Physics.SyncTransforms();
        float demi = 2.26f * 0.75f * caisse.parent.lossyScale.x * 0.5f;
        Vector3 droite = Vector3.right;
        float libre = Libre(bouteille.transform.position, droite, caisse.position.y, caisse, racine);
        float decalage = Mathf.Min(0.2f + demi, libre - demi - 0.05f);
        racine.position = new Vector3(caisse.position.x + decalage, caisse.position.y, caisse.position.z);
        racine.rotation = Quaternion.identity;
        rapport.AppendLine($"  affiche à {racine.position} ({decalage:F2} m à droite de la caisse, place libre {libre:F2} m, largeur {2f * demi:F2} m)");
        if (decalage < demi + 0.1f) rapport.AppendLine("  [ATTENTION] Peu de place : l'affiche touche presque la bouteille");
        Undo.RegisterCreatedObjectUndo(racine.gameObject, "Affiche de la bouteille");
    }

    static string Duree(float secondes)
    {
        int s = Mathf.RoundToInt(secondes);
        if (s < 60) return $"{s} s";
        return s % 60 == 0 ? $"{s / 60} min" : $"{s / 60} min {s % 60} s";
    }

    static void Cube(string nom, Transform parent, Vector3 position, Vector3 echelle, Material materiau)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nom;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = echelle;
        if (materiau != null) go.GetComponent<Renderer>().sharedMaterial = materiau;
    }

    static void Texte(Transform parent, string nom, string texte, Vector3 position, Vector2 taille, float police, FontStyles style,
                      Color couleur, TextAlignmentOptions alignement, bool reduire = false)
    {
        var t = new GameObject(nom).AddComponent<TextMeshPro>();
        t.transform.SetParent(parent, false);
        t.transform.localPosition = position;
        t.rectTransform.sizeDelta = taille;
        t.text = texte;
        t.fontSize = police;
        t.fontStyle = style;
        t.color = couleur;
        t.alignment = alignement;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        if (reduire)
        {
            t.enableAutoSizing = true;
            t.fontSizeMax = police;
            t.fontSizeMin = police * 0.5f;
        }
    }

    // Petit rectangle de couleur, comme les filets du tableau des prix.
    static void Bande(Transform parent, string nom, Vector3 position, Vector2 taille, Color couleur)
    {
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = nom;
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(parent, false);
        quad.transform.localPosition = position;
        quad.transform.localScale = new Vector3(taille.x, taille.y, 1f);
        // Un Quad Unity se voit déjà du côté -Z (celui du joueur) : pas de rotation.
        string chemin = $"Assets/_Projet/Materials/Decor/AfficheBande{nom.Substring(nom.Length - 1)}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(chemin));
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(m, chemin);
        }
        m.SetColor("_BaseColor", couleur);
        EditorUtility.SetDirty(m);
        quad.GetComponent<Renderer>().sharedMaterial = m;
    }

    // ---------- 3. Téléportation du dépôt ----------

    static void RapprocherDepot()
    {
        Transform depot = Trouver("DestinationDepot"), caisse = Trouver("BoatFishCrate");
        if (depot == null || caisse == null) return;
        Vector3 versDepot = depot.position - caisse.position; versDepot.y = 0f;
        float d = versDepot.magnitude;
        float cible = DistanceDepotAvant * 0.8f;
        if (d < cible + 0.01f) { rapport.AppendLine($"Dépôt : déjà à {d:F2} m de la caisse (rien à faire)"); return; }
        Vector3 avant = depot.position;
        depot.position = new Vector3(caisse.position.x, depot.position.y, caisse.position.z) + versDepot.normalized * cible;
        rapport.AppendLine($"Dépôt : {avant} → {depot.position} ({d:F2} m → {cible:F2} m de la caisse ; enfants : " +
                           $"{string.Join(", ", depot.Cast<Transform>().Select(t => t.name))})");
    }

    // ---------- Captures ----------

    static void Captures()
    {
        Transform tab = Trouver("TableauPrix"), tuto = Trouver("PanneauTutoriel"), affiche = Trouver("AfficheBouteille"), depot = Trouver("DestinationDepot");
        var dest = Trouver("DestinationBouteille");
        if (tab != null && tuto != null)
        {
            Vector3 milieu = (tab.position + tuto.position) * 0.5f;
            Capture("affiches.png", milieu + new Vector3(0f, 1.6f, 2.8f), milieu + Vector3.up * 0.9f);
            Capture("affiches_dessus.png", milieu + new Vector3(0f, 6f, 1.5f), milieu);
        }
        if (affiche != null && dest != null)
        {
            Capture("bouteille.png", dest.position + Vector3.up * 1.6f, affiche.position + Vector3.up * 0.6f + Vector3.left * 0.35f);
            Capture("bouteille_affiche.png", affiche.position + new Vector3(0f, 1f, -1.2f), affiche.position + Vector3.up * 0.95f);
        }
        if (depot != null) Capture("depot.png", depot.position + new Vector3(0.5f, 3f, -2.5f), depot.position);
    }

    static void Capture(string nom, Vector3 oeil, Vector3 cible)
    {
        var go = new GameObject("CamCapture");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 70f;
        cam.nearClipPlane = 0.05f;
        go.transform.SetPositionAndRotation(oeil, Quaternion.LookRotation(cible - oeil));
        var rt = new RenderTexture(1100, 750, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1100, 750, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1100, 750), 0, 0);
        File.WriteAllBytes(Path.Combine(Sortie, nom), tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
    }
}
