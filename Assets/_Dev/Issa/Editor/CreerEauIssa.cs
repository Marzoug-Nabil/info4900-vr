using System;
using System.Collections.Generic;
using System.Linq;
using NaughtyWaterBuoyancy;
using NaughtyWaterBuoyancy.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Outil unique du système d'eau (menu Outils → Issa → Créer l'eau) :
// 1. EauJour : maillage enregistré en asset + composants de nage, de brasse, de vaguelettes et d'apnée ;
// 2. style « mer de jeu vidéo » sur le matériau de EauJour ;
// 3. EauHorizonJour : maillage percé sous EauJour, mêmes réglages, synchronisation en Play ;
// 4. dans une scène de test : place les deux eaux et prépare la caméra.
internal static class CreerEauIssa
{
    private const string DossierEau = "Assets/_Projet/Prefabs/Eau/";
    private const string CheminEauJour = DossierEau + "EauJour.prefab";
    private const string CheminHorizon = DossierEau + "EauHorizonJour.prefab";
    private const string CheminMaillageJour = DossierEau + "MaillageEauJour.asset";
    private const string CheminMaillageHorizon = DossierEau + "MaillageEauHorizon.asset";

    private const float DemiTaille = 10000f; // horizon de 20 km de côté
    private const float DemiTrou = 100f;     // trou de 200 m sous EauJour
    private const float AnneauDense = 150f;  // largeur autour du trou où l'on garde le pas de EauJour (m)
    private const float Croissance = 1.3f;   // au-delà, chaque case est 30 % plus grande que la précédente
    // shortcut: centre du trou fixé en (0, 0) monde comme EauJour ; à recalculer si EauJour bouge
    private static readonly Vector2 CentreMonde = Vector2.zero;

    [MenuItem("Outils/Issa/Créer l'eau")]
    public static void Creer()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Quitter le mode Play avant de créer l'eau.");

        PreparerEauJour();
        AppliquerStyle();
        PreparerHorizon();

        Scene scene = SceneManager.GetActiveScene();
        // Seul Aaron modifie les vraies scènes (AGENTS.md) : elles profitent déjà des prefabs mis à jour.
        if (scene.path.StartsWith("Assets/_Projet/Scenes/"))
        {
            Debug.Log("Prefabs de l'eau mis à jour. Vraie scène : rien n'a été placé (voir Aaron).");
            return;
        }

        PlacerDansLaScene(scene);
    }

    // ---------- 1. EauJour ----------

    // Le maillage créé par l'inspecteur de WaterVolume reste en mémoire et n'est pas sauvé dans le prefab
    // (l'eau devenait vide en Play) : on l'enregistre comme asset.
    private static void PreparerEauJour()
    {
        GameObject racine = PrefabUtility.LoadPrefabContents(CheminEauJour);
        try
        {
            WaterVolume volume = racine.GetComponent<WaterVolume>();
            Mesh maillage = WaterMeshGenerator.GenerateMesh(volume.Rows, volume.Columns, volume.QuadSegmentSize);
            maillage.name = "MaillageEauJour";
            racine.GetComponent<MeshFilter>().sharedMesh = EnregistrerMaillage(maillage, CheminMaillageJour);

            NageJoueur nage = racine.GetComponent<NageJoueur>();
            if (nage == null)
                nage = racine.AddComponent<NageJoueur>();
            BrasseJoueur brasse = racine.GetComponent<BrasseJoueur>();
            if (brasse == null)
                brasse = racine.AddComponent<BrasseJoueur>();

            // Réglages mesurés en test (l'outil fait foi : ils remplacent ceux déjà enregistrés dans le prefab).
            var reglagesNage = new SerializedObject(nage);
            reglagesNage.FindProperty("hauteurMenton").floatValue = 0.08f;
            reglagesNage.ApplyModifiedPropertiesWithoutUndo();
            var reglagesBrasse = new SerializedObject(brasse);
            reglagesBrasse.FindProperty("hauteurRemous").floatValue = 0.35f;
            reglagesBrasse.FindProperty("puissanceRemous").floatValue = 0.3f;
            reglagesBrasse.ApplyModifiedPropertiesWithoutUndo();

            // Simulation des vaguelettes : le shader est référencé ici pour être inclus dans le build.
            RemousEau remous = racine.GetComponent<RemousEau>();
            if (remous == null)
                remous = racine.AddComponent<RemousEau>();
            var reglages = new SerializedObject(remous);
            reglages.FindProperty("simulation").objectReferenceValue = Shader.Find("Hidden/SimulationRemous");
            reglages.ApplyModifiedPropertiesWithoutUndo();

            // Apnée (40 s) : le shader du voile de vision est référencé ici pour être inclus dans le build.
            ApneeJoueur apnee = racine.GetComponent<ApneeJoueur>();
            if (apnee == null)
                apnee = racine.AddComponent<ApneeJoueur>();
            var reglagesApnee = new SerializedObject(apnee);
            reglagesApnee.FindProperty("vision").objectReferenceValue = Shader.Find("Hidden/VisionApnee");
            reglagesApnee.FindProperty("dureeApnee").floatValue = 40f;
            reglagesApnee.FindProperty("dureeBouteille").floatValue = 150f; // 2 min 30 avec la bouteille d'oxygène
            reglagesApnee.ApplyModifiedPropertiesWithoutUndo();

            AjouterLimites(racine);

            PrefabUtility.SaveAsPrefabAsset(racine, CheminEauJour);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(racine);
        }
    }

    // Murs invisibles autour de la zone de nage : le joueur s'y cogne au lieu de sortir de EauJour et de tomber.
    // Placés un peu à l'intérieur du bord, pour que la tête (qu'on peut pencher en VR) reste au-dessus de l'eau.
    // LimitesNage fait vibrer les manettes contre le bord.
    private const float MargeMurs = 0.6f;     // m à l'intérieur du bord de l'eau
    private const float EpaisseurMurs = 2f;
    private const float BasMurs = -45f;       // sous le fond marin (≈ -31 m)
    private const float HautMurs = 10f;       // au-dessus de l'eau

    private static void AjouterLimites(GameObject racine)
    {
        if (racine.GetComponent<LimitesNage>() == null)
            racine.AddComponent<LimitesNage>();

        Transform ancien = racine.transform.Find("LimitesNage");
        if (ancien != null)
            UnityEngine.Object.DestroyImmediate(ancien.gameObject);
        var murs = new GameObject("LimitesNage");
        murs.transform.SetParent(racine.transform, false);

        // Zone de nage = collider de WaterVolume (repère local de EauJour).
        BoxCollider zone = racine.GetComponent<BoxCollider>();
        Vector3 c = zone.center, t = zone.size;
        float minX = c.x - t.x / 2f + MargeMurs, maxX = c.x + t.x / 2f - MargeMurs;
        float minZ = c.z - t.z / 2f + MargeMurs, maxZ = c.z + t.z / 2f - MargeMurs;
        float hauteur = HautMurs - BasMurs, milieuY = (HautMurs + BasMurs) / 2f;
        float longueurX = maxX - minX + 2f * EpaisseurMurs, longueurZ = maxZ - minZ + 2f * EpaisseurMurs;

        Mur(murs, new Vector3(minX - EpaisseurMurs / 2f, milieuY, (minZ + maxZ) / 2f), new Vector3(EpaisseurMurs, hauteur, longueurZ));
        Mur(murs, new Vector3(maxX + EpaisseurMurs / 2f, milieuY, (minZ + maxZ) / 2f), new Vector3(EpaisseurMurs, hauteur, longueurZ));
        Mur(murs, new Vector3((minX + maxX) / 2f, milieuY, minZ - EpaisseurMurs / 2f), new Vector3(longueurX, hauteur, EpaisseurMurs));
        Mur(murs, new Vector3((minX + maxX) / 2f, milieuY, maxZ + EpaisseurMurs / 2f), new Vector3(longueurX, hauteur, EpaisseurMurs));
    }

    private static void Mur(GameObject murs, Vector3 centre, Vector3 taille)
    {
        var mur = murs.AddComponent<BoxCollider>(); // collider seul : invisible
        mur.center = centre;
        mur.size = taille;
    }

    // ---------- 2. Style ----------

    // Ondulations larges, longues et lentes, couleur plus vive. Modifier ici plutôt que dans l'Inspector :
    // chaque lancement du menu réapplique ces valeurs.
    private static void AppliquerStyle()
    {
        Material m = MateriauEauJour();
        Undo.RecordObject(m, "Style de l'eau");

        // Tiling = 1 / taille de répétition en mètres. X plus petit que Z : ondulations étirées en longueur.
        m.SetVector("_WaveTilingA", new Vector4(0.015f, 0.04f, 0, 0));
        m.SetVector("_WaveTilingB", new Vector4(0.025f, 0.06f, 0, 0));
        // Vitesse en UV/s ; les ondulations avancent surtout perpendiculairement à leur longueur.
        m.SetVector("_WaveSpeedA", new Vector4(0.0f, 0.012f, 0, 0));
        m.SetVector("_WaveSpeedB", new Vector4(0.004f, -0.009f, 0, 0));
        m.SetFloat("_BumpScale", 0.5f);
        m.SetFloat("_ContrasteClapotis", 2f);
        m.SetFloat("_NormalFadeStart", 40f);
        m.SetFloat("_NormalFadeEnd", 250f);

        // Remous des mains : un petit cercle d'écume autour de chaque main, pas une grande tache.
        m.SetFloat("_RemousSeuilEcume", 0.01f); // mesuré : les mains soulèvent l'eau de 1 à 4 cm
        m.SetFloat("_RemousEcume", 0.7f);

        m.SetColor("_DeepColor", new Color(0.03f, 0.22f, 0.42f, 0.95f));
        m.SetColor("_ShallowColor", new Color(0.10f, 0.65f, 0.75f, 0.45f));

        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssetIfDirty(m);
    }

    // ---------- 3. Horizon ----------

    private static void PreparerHorizon()
    {
        GameObject racine = PrefabUtility.LoadPrefabContents(CheminHorizon);
        try
        {
            Transform t = racine.transform;
            // La scène 01_Bateau garde la position (-1000, y, -1000) : le maillage est construit en mètres autour du trou monde.
            Vector2 centre = CentreMonde - new Vector2(t.localPosition.x, t.localPosition.z);
            float pas = AssetDatabase.LoadAssetAtPath<GameObject>(CheminEauJour).GetComponent<WaterVolume>().QuadSegmentSize;
            Mesh maillage = EnregistrerMaillage(ConstruireHorizon(centre, pas), CheminMaillageHorizon);

            // Mêmes réglages que EauJour dans l'éditeur ; HorizonSuitEau les recopie aussi en Play.
            Material reference = MateriauEauJour();
            Material lointaine = racine.GetComponent<Renderer>().sharedMaterial;
            if (lointaine != reference)
            {
                lointaine.CopyPropertiesFromMaterial(reference);
                EditorUtility.SetDirty(lointaine);
            }

            if (racine.GetComponent<HorizonSuitEau>() == null)
                racine.AddComponent<HorizonSuitEau>();

            t.localScale = Vector3.one;
            racine.GetComponent<MeshFilter>().sharedMesh = maillage;
            MeshCollider collider = racine.GetComponent<MeshCollider>();
            if (collider != null)
                collider.sharedMesh = maillage;

            PrefabUtility.SaveAsPrefabAsset(racine, CheminHorizon);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(racine);
        }
    }

    // Lignes de la grille (en mètres autour du centre) : même pas que EauJour sur le trou et l'anneau proche,
    // pour que les sommets du bord coïncident et que les vagues soient identiques des deux côtés ;
    // puis des cases de plus en plus grandes jusqu'au bout de l'horizon.
    private static List<float> Lignes(float pas)
    {
        var lignes = new List<float>();
        int demiNombre = Mathf.RoundToInt(DemiTrou / pas);
        for (int i = -demiNombre; i <= demiNombre; i++)
            lignes.Add(i * pas);

        float x = DemiTrou, etape = pas;
        while (x < DemiTaille)
        {
            if (x >= DemiTrou + AnneauDense)
                etape *= Croissance;
            x = Mathf.Min(x + etape, DemiTaille);
            lignes.Add(x);
            lignes.Insert(0, -x);
        }
        return lignes;
    }

    private static Mesh ConstruireHorizon(Vector2 centre, float pas)
    {
        List<float> lignes = Lignes(pas);
        int n = lignes.Count;

        var sommets = new Vector3[n * n];
        var uvs = new Vector2[n * n];
        var normales = new Vector3[n * n];
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int k = j * n + i;
                sommets[k] = new Vector3(centre.x + lignes[i], 0f, centre.y + lignes[j]);
                uvs[k] = new Vector2((lignes[i] + DemiTaille) / (2 * DemiTaille), (lignes[j] + DemiTaille) / (2 * DemiTaille));
                normales[k] = Vector3.up;
            }

        var triangles = new List<int>();
        for (int j = 0; j < n - 1; j++)
            for (int i = 0; i < n - 1; i++)
            {
                float cx = (lignes[i] + lignes[i + 1]) * 0.5f, cz = (lignes[j] + lignes[j + 1]) * 0.5f;
                if (Mathf.Abs(cx) < DemiTrou && Mathf.Abs(cz) < DemiTrou) continue; // le trou
                int a = j * n + i, b = a + n, c = b + 1, d = a + 1;
                triangles.AddRange(new[] { a, b, c, a, c, d }); // sens horaire vu du dessus
            }

        var maillage = new Mesh { name = "MaillageEauHorizon" };
        if (sommets.Length > 65535)
            maillage.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        maillage.vertices = sommets;
        maillage.uv = uvs;
        maillage.normals = normales;
        maillage.SetTriangles(triangles, 0);
        maillage.RecalculateBounds();
        return maillage;
    }

    // ---------- 4. Scène de test ----------

    private static void PlacerDansLaScene(Scene scene)
    {
        Undo.IncrementCurrentGroup();
        int groupe = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Créer l'eau");

        Placer(scene, CheminEauJour);
        Placer(scene, CheminHorizon);

        // Le shader lit la profondeur et la couleur de la scène (transparence, dégradé de profondeur).
        Camera camera = Camera.main;
        if (camera != null)
        {
            var donnees = camera.GetUniversalAdditionalCameraData();
            Undo.RecordObject(donnees, "Préparer la caméra pour l'eau");
            donnees.requiresColorOption = CameraOverrideOption.On;
            donnees.requiresDepthOption = CameraOverrideOption.On;
            PrefabUtility.RecordPrefabInstancePropertyModifications(donnees);
        }
        else
            Debug.LogWarning("Aucune caméra MainCamera : activer Opaque Texture et Depth Texture à la main.");

        Undo.CollapseUndoOperations(groupe);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Eau créée dans {scene.name}. Sauvegarder la scène (Ctrl+S).");
    }

    private static void Placer(Scene scene, string chemin)
    {
        bool present = scene.GetRootGameObjects().Any(objet =>
            PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(objet) == chemin);
        if (present)
            return;

        var objet = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(chemin), scene);
        Undo.RegisterCreatedObjectUndo(objet, "Placer l'eau");
    }

    // ---------- Utilitaires ----------

    private static Material MateriauEauJour() =>
        AssetDatabase.LoadAssetAtPath<GameObject>(CheminEauJour).GetComponent<Renderer>().sharedMaterial;

    // Remplace le contenu de l'asset existant pour garder son identifiant (les prefabs y font référence).
    private static Mesh EnregistrerMaillage(Mesh maillage, string chemin)
    {
        Mesh ancien = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
        if (ancien == null)
        {
            AssetDatabase.CreateAsset(maillage, chemin);
            return maillage;
        }
        EditorUtility.CopySerialized(maillage, ancien);
        return ancien;
    }
}
