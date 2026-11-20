using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Menus Outils > Nabil :
//  1. Créer les poissons : à partir des modèles 3D sélectionnés, crée les prefabs et les espèces.
//  2. Créer le poisson doré : copie dorée et brillante de l'espèce sélectionnée.
//  3. Installer / mettre à jour les poissons dans la scène ouverte (zone, générateur, éclaboussures, test).
public static class CreerPoissonsNabil
{
    const string DossierPrefabs = "Assets/_Projet/Prefabs/Poissons";
    const string DossierEspeces = DossierPrefabs + "/Especes";
    const string DossierAnimations = DossierPrefabs + "/Animations";
    const string DossierEffets = DossierPrefabs + "/Effets";
    const string CheminEclaboussure = DossierEffets + "/Eclaboussure.prefab";

    // ---------- 1. Créer les prefabs de poissons ----------

    [MenuItem("Outils/Nabil/1. Créer les poissons (modèles sélectionnés)")]
    static void CreerPoissons()
    {
        GameObject[] modeles = Selection.objects
            .OfType<GameObject>()
            .Where(o => PrefabUtility.GetPrefabAssetType(o) == PrefabAssetType.Model)
            .ToArray();

        if (modeles.Length == 0)
        {
            EditorUtility.DisplayDialog("Poissons",
                "Sélectionne un ou plusieurs modèles 3D (.fbx) dans la fenêtre Project, puis relance le menu.", "OK");
            return;
        }

        CreerDossier(DossierPrefabs);
        CreerDossier(DossierEspeces);
        CreerDossier(DossierAnimations);

        int nombre = 0;
        foreach (GameObject modele in modeles)
            if (CreerUnPoisson(modele)) nombre++;

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("Poissons",
            $"{nombre} poisson(s) créé(s).\n\nPrefabs : {DossierPrefabs}\nEspèces : {DossierEspeces}\n\n" +
            "Vérifie que la tête de chaque poisson pointe vers la flèche bleue (Z).", "OK");
    }

    static bool CreerUnPoisson(GameObject modele)
    {
        string cheminModele = AssetDatabase.GetAssetPath(modele);
        string nom = NomPropre(modele.name);

        // Animation de nage (si le modèle en a une)
        RuntimeAnimatorController controleur = CreerAnimation(cheminModele, nom);
        modele = AssetDatabase.LoadAssetAtPath<GameObject>(cheminModele); // recharge après réimport

        // Espèce : créée une seule fois (on garde les réglages si elle existe déjà)
        string cheminEspece = $"{DossierEspeces}/Espece_{nom}.asset";
        EspecePoisson espece = AssetDatabase.LoadAssetAtPath<EspecePoisson>(cheminEspece);
        if (espece == null)
        {
            espece = ScriptableObject.CreateInstance<EspecePoisson>();
            espece.nomAffiche = nom;
            AssetDatabase.CreateAsset(espece, cheminEspece);
        }

        // Racine + modèle en enfant
        GameObject racine = new GameObject("Poisson_" + nom);
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modele);
        instance.name = "Modele";
        instance.transform.SetParent(racine.transform, false);

        Animator animateur = instance.GetComponentInChildren<Animator>();
        if (animateur == null && controleur != null) animateur = instance.AddComponent<Animator>();
        if (animateur != null)
        {
            if (controleur != null) animateur.runtimeAnimatorController = controleur;
            animateur.applyRootMotion = false;
        }

        // Composants
        Poisson poisson = racine.AddComponent<Poisson>();
        PoissonComportement comportement = racine.AddComponent<PoissonComportement>();
        racine.AddComponent<PoissonMordeur>();
        poisson.AjusterHitbox();

        SerializedObject soPoisson = new SerializedObject(poisson);
        soPoisson.FindProperty("espece").objectReferenceValue = espece;
        soPoisson.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject soComportement = new SerializedObject(comportement);
        soComportement.FindProperty("modele").objectReferenceValue = instance.transform;
        bool animee = animateur != null && animateur.runtimeAnimatorController != null;
        if (animee)
        {
            soComportement.FindProperty("animateur").objectReferenceValue = animateur;
            soComportement.FindProperty("angleOndulation").floatValue = 0f; // l'animation suffit
        }
        soComportement.ApplyModifiedPropertiesWithoutUndo();

        // Sauvegarde du prefab (écrase l'ancien s'il existe, en gardant son identifiant)
        string cheminPrefab = $"{DossierPrefabs}/Poisson_{nom}.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(racine, cheminPrefab);
        Object.DestroyImmediate(racine);
        if (prefab == null) return false;

        espece.prefab = prefab.GetComponent<Poisson>();
        EditorUtility.SetDirty(espece);
        return true;
    }

    // Met l'animation en boucle et crée un Animator Controller avec elle.
    static RuntimeAnimatorController CreerAnimation(string cheminModele, string nom)
    {
        string cheminControleur = $"{DossierAnimations}/Anim_{nom}.controller";
        AnimatorController existant = AssetDatabase.LoadAssetAtPath<AnimatorController>(cheminControleur);
        if (existant != null) return existant;

        ModelImporter importeur = AssetImporter.GetAtPath(cheminModele) as ModelImporter;
        if (importeur == null || !importeur.importAnimation) return null;

        ModelImporterClipAnimation[] clips = importeur.clipAnimations;
        if (clips == null || clips.Length == 0) clips = importeur.defaultClipAnimations;
        if (clips.Length == 0) return null;

        foreach (ModelImporterClipAnimation c in clips) c.loopTime = true;
        importeur.clipAnimations = clips;
        importeur.SaveAndReimport();

        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(cheminModele)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (clip == null) return null;

        return AnimatorController.CreateAnimatorControllerAtPathWithClip(cheminControleur, clip);
    }

    // ---------- 2. Poisson doré ----------

    [MenuItem("Outils/Nabil/2. Créer le poisson doré (espèce sélectionnée)")]
    static void CreerPoissonDore()
    {
        EspecePoisson source = Selection.activeObject as EspecePoisson;
        if (source == null || source.prefab == null)
        {
            EditorUtility.DisplayDialog("Poisson doré",
                "Sélectionne une espèce (fichier Espece_...) qui a un prefab, dans " + DossierEspeces + ".", "OK");
            return;
        }

        string nom = NomPropre(source.nomAffiche) + "Dore";
        Material dore = MateriauDore();

        // Espèce dorée : rare, rapide, saute souvent, rapporte beaucoup
        string cheminEspece = $"{DossierEspeces}/Espece_{nom}.asset";
        EspecePoisson espece = AssetDatabase.LoadAssetAtPath<EspecePoisson>(cheminEspece);
        if (espece == null)
        {
            espece = Object.Instantiate(source);
            espece.nomAffiche = "Poisson doré";
            espece.points = source.points * 10;
            espece.frequence = Mathf.Max(0.05f, source.frequence * 0.1f);
            espece.vitesseMin = source.vitesseMin * 1.4f;
            espece.vitesseMax = source.vitesseMax * 1.4f;
            espece.peutSauter = true;
            espece.sautsParMinute = 3f;
            espece.enBanc = false; // il nage seul
            espece.appetit = 0.3f; // plus méfiant
            espece.enduranceCombat = source.enduranceCombat * 3f; // se bat 3 fois plus longtemps
            espece.forceCombat = Mathf.Max(0.85f, source.forceCombat);
            AssetDatabase.CreateAsset(espece, cheminEspece);
        }

        // Copie du prefab avec le matériau doré sur tous les modèles
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source.prefab.gameObject);
        instance.name = "Poisson_" + nom;
        foreach (Renderer r in instance.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = Enumerable.Repeat(dore, r.sharedMaterials.Length).ToArray();

        // Le prefab doré pointe vers sa propre espèce
        SerializedObject so = new SerializedObject(instance.GetComponent<Poisson>());
        so.FindProperty("espece").objectReferenceValue = espece;
        so.ApplyModifiedPropertiesWithoutUndo();

        string cheminPrefab = $"{DossierPrefabs}/Poisson_{nom}.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, cheminPrefab);
        Object.DestroyImmediate(instance);

        espece.prefab = prefab.GetComponent<Poisson>();
        EditorUtility.SetDirty(espece);
        AssetDatabase.SaveAssets();
        EditorGUIUtility.PingObject(espece);
        EditorUtility.DisplayDialog("Poisson doré",
            $"Créé : {cheminPrefab}\nEspèce : {cheminEspece}\n\nLance ensuite le menu 3 pour l'ajouter au générateur.", "OK");
    }

    static Material MateriauDore()
    {
        CreerDossier(DossierEffets);
        string chemin = DossierEffets + "/Mat_PoissonDore.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m != null) return m;

        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        Color or = new Color(1f, 0.75f, 0.15f);
        m.SetColor("_BaseColor", or);
        m.SetFloat("_Metallic", 0.7f);
        m.SetFloat("_Smoothness", 0.8f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", or * 1.5f);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        AssetDatabase.CreateAsset(m, chemin);
        return m;
    }

    // ---------- 3. Installer / mettre à jour dans la scène ----------

    [MenuItem("Outils/Nabil/3. Installer ou mettre à jour les poissons dans la scène")]
    static void InstallerDansScene()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path.StartsWith("Assets/_Projet/Scenes") &&
            !EditorUtility.DisplayDialog("Poissons",
                "C'est une vraie scène du jeu (réservée à Aaron). Continuer quand même ?", "Oui", "Annuler"))
            return;

        EspecePoisson[] especes = AssetDatabase.FindAssets("t:EspecePoisson", new[] { DossierEspeces })
            .Select(g => AssetDatabase.LoadAssetAtPath<EspecePoisson>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(e => e != null && e.prefab != null)
            .ToArray();

        if (especes.Length == 0)
        {
            EditorUtility.DisplayDialog("Poissons", "Aucune espèce trouvée. Lance d'abord le menu 1.", "OK");
            return;
        }

        // Zone : on garde celle qui existe déjà (et ses réglages)
        ZoneNage zone = Object.FindFirstObjectByType<ZoneNage>();
        if (zone == null)
        {
            GameObject zoneGo = new GameObject("ZoneNagePoissons");
            zoneGo.transform.position = new Vector3(0f, -1f, 0f);
            zone = zoneGo.AddComponent<ZoneNage>();
            zone.taille = new Vector3(20f, 2f, 20f);
            Undo.RegisterCreatedObjectUndo(zoneGo, "Zone de nage");
        }

        // Générateur : on garde celui qui existe et on met à jour ses espèces et ses effets
        GenerateurPoissons generateur = Object.FindFirstObjectByType<GenerateurPoissons>();
        bool nouveau = generateur == null;
        if (nouveau)
        {
            GameObject generateurGo = new GameObject("GenerateurPoissons");
            generateur = generateurGo.AddComponent<GenerateurPoissons>();
            Undo.RegisterCreatedObjectUndo(generateurGo, "Générateur de poissons");
        }

        SerializedObject so = new SerializedObject(generateur);
        so.FindProperty("zone").objectReferenceValue = zone;
        so.FindProperty("effetEclaboussure").objectReferenceValue = EffetEclaboussure();
        if (nouveau || EditorUtility.DisplayDialog("Poissons",
                $"Remplacer la liste des espèces du générateur par les {especes.Length} espèces du dossier ?\n" +
                "(Non = garder ta liste actuelle)", "Remplacer", "Garder"))
        {
            SerializedProperty liste = so.FindProperty("especes");
            liste.arraySize = especes.Length;
            for (int i = 0; i < especes.Length; i++)
                liste.GetArrayElementAtIndex(i).objectReferenceValue = especes[i];
        }
        so.ApplyModifiedProperties();

        if (Object.FindFirstObjectByType<CarnetPeche>() == null)
        {
            GameObject carnetGo = new GameObject("CarnetPeche");
            carnetGo.AddComponent<CarnetPeche>();
            Undo.RegisterCreatedObjectUndo(carnetGo, "Carnet de pêche");
        }

        if (Object.FindFirstObjectByType<TestPoissonsSouris>() == null)
        {
            GameObject testGo = new GameObject("TestPoissonsSouris");
            testGo.AddComponent<TestPoissonsSouris>();
            Undo.RegisterCreatedObjectUndo(testGo, "Test souris");
        }

        Selection.activeGameObject = generateur.gameObject;
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[Poissons] Scène à jour : zone, générateur, éclaboussures et test souris.");
    }

    // ---------- 4. Ajouter la pêche à la canne aux prefabs existants ----------

    [MenuItem("Outils/Nabil/4. Ajouter la pêche à la canne aux poissons")]
    static void AjouterMordeurAuxPrefabs()
    {
        string[] chemins = AssetDatabase.FindAssets("t:Prefab", new[] { DossierPrefabs })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(c => AssetDatabase.LoadAssetAtPath<Poisson>(c) != null)
            // Les prefabs de base d'abord, les variantes (poisson doré) ensuite : elles héritent du composant.
            .OrderBy(c => PrefabUtility.GetPrefabAssetType(AssetDatabase.LoadAssetAtPath<GameObject>(c)) == PrefabAssetType.Variant)
            .ToArray();

        int ajoutes = 0;
        foreach (string chemin in chemins)
        {
            GameObject contenu = PrefabUtility.LoadPrefabContents(chemin);
            if (contenu.GetComponent<PoissonMordeur>() == null)
            {
                contenu.AddComponent<PoissonMordeur>();
                PrefabUtility.SaveAsPrefabAsset(contenu, chemin);
                ajoutes++;
            }
            PrefabUtility.UnloadPrefabContents(contenu);
        }

        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Pêche à la canne", $"Composant PoissonMordeur ajouté à {ajoutes} prefab(s).", "OK");
    }

    // ---------- 5. Appât de test ----------

    [MenuItem("Outils/Nabil/5. Créer un appât de test dans la scène")]
    static void CreerAppatTest()
    {
        ZoneNage zone = Object.FindFirstObjectByType<ZoneNage>();
        if (zone == null)
        {
            EditorUtility.DisplayDialog("Appât de test", "Lance d'abord le menu 3 (il faut une zone de nage).", "OK");
            return;
        }

        GameObject appat = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        appat.name = "AppatTest";
        Object.DestroyImmediate(appat.GetComponent<Collider>());
        appat.transform.localScale = Vector3.one * 0.08f;
        appat.transform.position = new Vector3(zone.transform.position.x, zone.SurfaceY - 0.3f, zone.transform.position.z);
        appat.AddComponent<Appat>();
        appat.AddComponent<TestAppatClavier>();
        Selection.activeGameObject = appat;

        // En Play, Unity interdit de marquer la scène comme modifiée : on le fait seulement hors Play.
        if (!EditorApplication.isPlaying)
        {
            Undo.RegisterCreatedObjectUndo(appat, "Appât de test");
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }
        Debug.Log("[Pêche] Appât de test créé. En Play : K = ferrer, L = mouliner, O = reset.");
    }

    // ---------- 6. Brancher la canne de Noah (test en Play) ----------

    [MenuItem("Outils/Nabil/6. Brancher la canne de Noah aux poissons (en Play)")]
    static void BrancherCanne()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Canne de Noah",
                "Lance d'abord le jeu (▶). Ce menu ajoute la liaison seulement pendant le test, sans modifier la scène.", "OK");
            return;
        }

        CanneAPeche[] cannes = Object.FindObjectsByType<CanneAPeche>(FindObjectsSortMode.None);
        if (cannes.Length == 0)
        {
            EditorUtility.DisplayDialog("Canne de Noah", "Aucune CanneAPeche dans la scène.", "OK");
            return;
        }

        foreach (CanneAPeche canne in cannes)
            if (canne.GetComponent<LiaisonCannePoissons>() == null)
                canne.gameObject.AddComponent<LiaisonCannePoissons>();

        Debug.Log($"[Pêche] Canne branchée aux poissons ({cannes.Length} canne(s)). Lance le flotteur dans la zone des poissons.");
    }

    // Crée (une seule fois) le prefab de particules des éclaboussures.
    static ParticleSystem EffetEclaboussure()
    {
        ParticleSystem existant = AssetDatabase.LoadAssetAtPath<ParticleSystem>(CheminEclaboussure);
        if (existant != null) return existant;

        CreerDossier(DossierEffets);

        // Matériau transparent pour les gouttes
        string cheminMat = DossierEffets + "/Mat_Goutte.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(cheminMat);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            mat = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
            Texture2D texture = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            if (texture != null) mat.SetTexture("_BaseMap", texture);
            mat.SetColor("_BaseColor", new Color(0.85f, 0.95f, 1f, 0.9f));
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            AssetDatabase.CreateAsset(mat, cheminMat);
        }

        GameObject go = new GameObject("Eclaboussure");
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var principal = ps.main;
        principal.loop = true;
        principal.playOnAwake = true;
        principal.duration = 1f;
        principal.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        principal.startSpeed = 0f;
        principal.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
        principal.startColor = new Color(0.85f, 0.95f, 1f, 0.9f);
        principal.gravityModifier = 1f;
        principal.simulationSpace = ParticleSystemSimulationSpace.World;
        principal.maxParticles = 300;

        var emission = ps.emission;
        emission.rateOverTime = 0f;

        var forme = ps.shape;
        forme.enabled = false;

        var couleur = ps.colorOverLifetime;
        couleur.enabled = true;
        Gradient degrade = new Gradient();
        degrade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        couleur.color = new ParticleSystem.MinMaxGradient(degrade);

        ParticleSystemRenderer rendu = go.GetComponent<ParticleSystemRenderer>();
        rendu.sharedMaterial = mat;
        rendu.renderMode = ParticleSystemRenderMode.Billboard;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, CheminEclaboussure);
        Object.DestroyImmediate(go);
        return prefab.GetComponent<ParticleSystem>();
    }

    // ---------- Outils ----------

    static void CreerDossier(string chemin)
    {
        if (AssetDatabase.IsValidFolder(chemin)) return;
        int i = chemin.LastIndexOf('/');
        string parent = chemin.Substring(0, i);
        CreerDossier(parent);
        AssetDatabase.CreateFolder(parent, chemin.Substring(i + 1));
    }

    static string NomPropre(string nom)
    {
        foreach (char c in new[] { ' ', '-', '.', '(', ')', 'é', 'è' }) nom = nom.Replace(c.ToString(), c == 'é' || c == 'è' ? "e" : "");
        return string.IsNullOrEmpty(nom) ? "Poisson" : nom;
    }
}
