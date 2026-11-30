using System.Collections.Generic;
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
//  4-6. Pêche à la canne (mordeur, appât de test, canne de Noah).
//  7. Espèces du marché : hareng, maquereau, bar, morue, saumon, flétan, thon rouge, requin (prix au kilo).
//  8. Crustacés : crabe, crabe des neiges, homard (marchent au fond, se prennent au casier).
//  9. Casier de test (clavier).
// 10. Créatures du pack Pixit3D : seiche, poisson-globe (canne) ; crevette, crabe rouge, pieuvre (casier).
// 11. Panneau de tutoriel (prefab Prefabs/Interface/PanneauTutoriel).
// 12. Placer le panneau devant le joueur (sur le pont).
// 13. Les 25 poissons animés du pack KOFT (espadon, thon, mérou, poisson-clown…).
// 14. Prix par poisson (5 $ à 300 $, ordre réaliste), rareté et fréquence selon le prix.
// 15. Tester toutes les espèces dans la scène ouverte (en Play, rien n'est enregistré).
// 16. Crochet à main (gaffe) : prefab Prefabs/Objets/CrochetMain + crochet de test (G / H).
// 17. Profondeurs (4 niveaux), gros poissons de décor (non attrapables), groupes de copies, réparation des animations.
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

    // ---------- 7. Espèces du marché (variantes de couleur et de taille) ----------

    // Une espèce = un modèle de base (Fish1/2/3) + une couleur + une taille + des réglages.
    class Def
    {
        public string nom, nomAffiche, modele;
        public Color couleur;
        public EspecePoisson.Rarete rarete;
        public float prixKg, poidsMin, poidsMax, tailleMin, tailleMax, frequence, vitesse = 1f;
        public bool banc, saute, peutEtreRare = true;
        public bool teinter = true;          // false = garde les couleurs du modèle
        public Vector2 longueurCible;        // (min, max) en mètres ; 0 = taille relative au poisson de base
        public float sautsMin, appetit, endurance, force;
        public Vector2 profondeur;
        public int points;
    }

    static readonly Def[] EspecesMarche =
    {
        new Def { nom = "Hareng", nomAffiche = "Hareng", modele = "Fish1", couleur = new Color(0.62f, 0.72f, 0.85f),
            rarete = EspecePoisson.Rarete.Commun, prixKg = 3f, poidsMin = 0.2f, poidsMax = 0.5f, tailleMin = 0.8f, tailleMax = 1f,
            frequence = 3f, banc = true, appetit = 0.8f, endurance = 3f, force = 0.3f, profondeur = new Vector2(0.3f, 1f), points = 1 },
        new Def { nom = "Maquereau", nomAffiche = "Maquereau", modele = "Fish1", couleur = new Color(0.2f, 0.6f, 0.5f),
            rarete = EspecePoisson.Rarete.Commun, prixKg = 5f, poidsMin = 0.3f, poidsMax = 1f, tailleMin = 0.9f, tailleMax = 1.15f,
            frequence = 2.5f, vitesse = 1.2f, banc = true, saute = true, sautsMin = 0.5f, appetit = 0.7f, endurance = 4f, force = 0.45f,
            profondeur = new Vector2(0.3f, 1f), points = 1 },
        new Def { nom = "Bar", nomAffiche = "Bar", modele = "Fish2", couleur = new Color(0.6f, 0.62f, 0.66f),
            rarete = EspecePoisson.Rarete.PeuCommun, prixKg = 12f, poidsMin = 1f, poidsMax = 4f, tailleMin = 1f, tailleMax = 1.3f,
            frequence = 1.5f, appetit = 0.5f, endurance = 7f, force = 0.6f, profondeur = new Vector2(0.4f, 1.2f), points = 3 },
        new Def { nom = "Morue", nomAffiche = "Morue", modele = "Fish3", couleur = new Color(0.55f, 0.52f, 0.3f),
            rarete = EspecePoisson.Rarete.PeuCommun, prixKg = 15f, poidsMin = 2f, poidsMax = 8f, tailleMin = 1.1f, tailleMax = 1.5f,
            frequence = 1.2f, vitesse = 0.8f, appetit = 0.5f, endurance = 9f, force = 0.65f, profondeur = new Vector2(0.8f, 1.6f), points = 3 },
        new Def { nom = "Saumon", nomAffiche = "Saumon", modele = "Fish2", couleur = new Color(0.95f, 0.6f, 0.58f),
            rarete = EspecePoisson.Rarete.Rare, prixKg = 25f, poidsMin = 3f, poidsMax = 10f, tailleMin = 1.2f, tailleMax = 1.6f,
            frequence = 0.6f, vitesse = 1.3f, saute = true, sautsMin = 2f, appetit = 0.4f, endurance = 12f, force = 0.75f,
            profondeur = new Vector2(0.3f, 1.2f), points = 6 },
        new Def { nom = "Fletan", nomAffiche = "Flétan", modele = "Fish3", couleur = new Color(0.32f, 0.3f, 0.26f),
            rarete = EspecePoisson.Rarete.Rare, prixKg = 35f, poidsMin = 5f, poidsMax = 20f, tailleMin = 1.4f, tailleMax = 2f,
            frequence = 0.4f, vitesse = 0.7f, appetit = 0.35f, endurance = 16f, force = 0.8f, profondeur = new Vector2(1f, 2f), points = 6 },
        new Def { nom = "ThonRouge", nomAffiche = "Thon rouge", modele = "Fish3", couleur = new Color(0.12f, 0.22f, 0.55f),
            rarete = EspecePoisson.Rarete.Legendaire, prixKg = 60f, poidsMin = 20f, poidsMax = 60f, tailleMin = 2f, tailleMax = 2.8f,
            frequence = 0.15f, vitesse = 1.6f, saute = true, sautsMin = 1f, appetit = 0.25f, endurance = 25f, force = 0.95f,
            profondeur = new Vector2(0.6f, 1.8f), points = 15 },
        new Def { nom = "Requin", nomAffiche = "Requin", modele = "Shark", teinter = false, peutEtreRare = false,
            rarete = EspecePoisson.Rarete.Legendaire, prixKg = 40f, poidsMin = 50f, poidsMax = 150f,
            longueurCible = new Vector2(1.6f, 2.4f), frequence = 0.08f, appetit = 0.15f, endurance = 40f, force = 1f,
            profondeur = new Vector2(1f, 2f), points = 20 },
    };

    [MenuItem("Outils/Nabil/7. Créer les espèces du marché (hareng, saumon, thon, requin…)")]
    static void CreerEspecesMarche()
    {
        CreerDossier(DossierPrefabs + "/Materiaux");
        var creees = new System.Collections.Generic.List<string>();
        var dejaLa = new System.Collections.Generic.List<string>();
        var manquants = new System.Collections.Generic.List<string>();

        foreach (Def d in EspecesMarche)
        {
            string cheminEspece = $"{DossierEspeces}/Espece_{d.nom}.asset";
            if (AssetDatabase.LoadAssetAtPath<EspecePoisson>(cheminEspece) != null) { dejaLa.Add(d.nomAffiche); continue; }

            EspecePoisson baseEspece = AssetDatabase.LoadAssetAtPath<EspecePoisson>($"{DossierEspeces}/Espece_{d.modele}.asset");
            if (baseEspece == null || baseEspece.prefab == null) { manquants.Add(d.modele); continue; }

            // Espèce : copie de l'espèce de base (garde l'échelle et les réglages que tu as faits), puis nos valeurs.
            EspecePoisson e = Object.Instantiate(baseEspece);
            e.nomAffiche = d.nomAffiche;
            e.rarete = d.rarete;
            e.prixParKg = d.prixKg;
            e.points = d.points;
            e.poidsMin = d.poidsMin;
            e.poidsMax = d.poidsMax;
            if (d.longueurCible.y > 0f)
            {
                // Taille réelle voulue (ex. requin de 1,6 à 2,4 m), mesurée sur le modèle.
                float longueur = LongueurModele(baseEspece.prefab.gameObject);
                e.echelleMin = d.longueurCible.x / longueur;
                e.echelleMax = d.longueurCible.y / longueur;
            }
            else
            {
                float echelle = (baseEspece.echelleMin + baseEspece.echelleMax) * 0.5f;
                e.echelleMin = echelle * d.tailleMin;
                e.echelleMax = echelle * d.tailleMax;
            }
            e.peutEtreRare = d.peutEtreRare;
            e.vitesseMin = baseEspece.vitesseMin * d.vitesse;
            e.vitesseMax = baseEspece.vitesseMax * d.vitesse;
            e.profondeur = d.profondeur;
            e.enBanc = d.banc;
            e.peutSauter = d.saute;
            e.sautsParMinute = d.sautsMin;
            e.appetit = d.appetit;
            e.enduranceCombat = d.endurance;
            e.forceCombat = d.force;
            e.frequence = d.frequence;
            AssetDatabase.CreateAsset(e, cheminEspece);

            // Prefab : variante du poisson de base, avec des matériaux teintés.
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(baseEspece.prefab.gameObject);
            instance.name = "Poisson_" + d.nom;
            if (d.teinter) Teinter(instance, d.nom, d.couleur);
            if (instance.GetComponent<PoissonMordeur>() == null) instance.AddComponent<PoissonMordeur>(); // pour mordre à la canne

            SerializedObject so = new SerializedObject(instance.GetComponent<Poisson>());
            so.FindProperty("espece").objectReferenceValue = e;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, $"{DossierPrefabs}/Poisson_{d.nom}.prefab");
            Object.DestroyImmediate(instance);

            e.prefab = prefab.GetComponent<Poisson>();
            EditorUtility.SetDirty(e);
            creees.Add(d.nomAffiche);
        }

        // Le poisson doré devient légendaire, avec un gros prix.
        foreach (string g in AssetDatabase.FindAssets("t:EspecePoisson Dore", new[] { DossierEspeces }))
        {
            EspecePoisson dore = AssetDatabase.LoadAssetAtPath<EspecePoisson>(AssetDatabase.GUIDToAssetPath(g));
            if (dore == null) continue;
            dore.rarete = EspecePoisson.Rarete.Legendaire;
            if (dore.prixParKg < 100f) dore.prixParKg = 100f;
            dore.peutEtreRare = false; // déjà doré
            EditorUtility.SetDirty(dore);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        string message = "";
        if (creees.Count > 0) message += $"Créées : {string.Join(", ", creees)}\n";
        if (dejaLa.Count > 0) message += $"Déjà là (pas modifiées) : {string.Join(", ", dejaLa)}\n";
        if (manquants.Count > 0) message += $"Espèce de base introuvable : {string.Join(", ", manquants.Distinct())}\n";
        message += $"\nDossier : {DossierEspeces}";

        // Mettre ces espèces dans le générateur, seulement dans une scène de test (pas les scènes d'Aaron).
        var scene = EditorSceneManager.GetActiveScene();
        GenerateurPoissons generateur = Object.FindFirstObjectByType<GenerateurPoissons>();
        bool sceneDeTest = !scene.path.StartsWith("Assets/_Projet/Scenes");
        if (generateur != null && sceneDeTest && !EditorApplication.isPlaying &&
            EditorUtility.DisplayDialog("Espèces du marché", message +
                "\n\nMettre ces espèces (et le poisson doré) dans le générateur de cette scène ?", "Oui", "Non"))
        {
            var liste = EspecesMarche
                .Select(d => AssetDatabase.LoadAssetAtPath<EspecePoisson>($"{DossierEspeces}/Espece_{d.nom}.asset"))
                .Concat(AssetDatabase.FindAssets("t:EspecePoisson Dore", new[] { DossierEspeces })
                    .Select(g => AssetDatabase.LoadAssetAtPath<EspecePoisson>(AssetDatabase.GUIDToAssetPath(g))))
                .Where(x => x != null && x.prefab != null)
                .ToArray();

            SerializedObject sg = new SerializedObject(generateur);
            SerializedProperty prop = sg.FindProperty("especes");
            prop.arraySize = liste.Length;
            for (int i = 0; i < liste.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = liste[i];
            sg.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[Poissons] Générateur mis à jour : {liste.Length} espèces.");
        }
        else
        {
            EditorUtility.DisplayDialog("Espèces du marché", message, "OK");
        }
    }

    // Longueur du modèle (plus grande dimension), à l'échelle du prefab.
    static float LongueurModele(GameObject prefab)
    {
        GameObject tmp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Bounds b = new Bounds(tmp.transform.position, Vector3.zero);
        bool trouve = false;
        foreach (Renderer r in tmp.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!trouve) { b = r.bounds; trouve = true; } else b.Encapsulate(r.bounds);
        }
        Object.DestroyImmediate(tmp);
        float l = Mathf.Max(b.size.x, b.size.y, b.size.z);
        return l > 0.01f ? l : 1f;
    }

    // Copie chaque matériau du poisson avec une nouvelle couleur (les parties très sombres, comme les yeux, restent).
    static void Teinter(GameObject poisson, string nom, Color couleur)
    {
        var copies = new System.Collections.Generic.Dictionary<Material, Material>();
        foreach (Renderer r in poisson.GetComponentsInChildren<Renderer>())
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null) continue;
                if (!copies.TryGetValue(m, out Material copie))
                {
                    copie = new Material(m);
                    string prop = copie.HasProperty("_BaseColor") ? "_BaseColor" : copie.HasProperty("_Color") ? "_Color" : null;
                    if (prop != null)
                    {
                        Color c = copie.GetColor(prop);
                        if (c.grayscale > 0.12f)
                        {
                            Color teinte = Color.Lerp(c, couleur, 0.7f);
                            teinte.a = c.a;
                            copie.SetColor(prop, teinte);
                        }
                    }
                    AssetDatabase.CreateAsset(copie, $"{DossierPrefabs}/Materiaux/Mat_{nom}_{copies.Count}.mat");
                    copies[m] = copie;
                }
                mats[i] = copie;
            }
            r.sharedMaterials = mats;
        }
    }

    // ---------- 8. Crustacés (crabe, crabe des neiges, homard) ----------

    const string CheminModeleCrabe = "Assets/ThirdParty/Crabe/Crabe.fbx";

    class DefCrustace
    {
        public string nom, nomAffiche;
        public Color couleur;          // Color.clear = couleurs du modèle
        public bool deCote;
        public EspecePoisson.Rarete rarete;
        public float prixKg, poidsMin, poidsMax, frequence, appetit, vitesseMin, vitesseMax;
        public Vector2 longueur;       // largeur réelle voulue (m)
        public int points;
    }

    static readonly DefCrustace[] Crustaces =
    {
        new DefCrustace { nom = "Crabe", nomAffiche = "Crabe", couleur = Color.clear, deCote = true,
            rarete = EspecePoisson.Rarete.Commun, prixKg = 8f, poidsMin = 0.3f, poidsMax = 1f, longueur = new Vector2(0.15f, 0.25f),
            frequence = 1.5f, appetit = 0.7f, vitesseMin = 0.12f, vitesseMax = 0.25f, points = 2 },
        new DefCrustace { nom = "CrabeDesNeiges", nomAffiche = "Crabe des neiges", couleur = new Color(0.95f, 0.6f, 0.38f), deCote = true,
            rarete = EspecePoisson.Rarete.Rare, prixKg = 20f, poidsMin = 0.5f, poidsMax = 1.5f, longueur = new Vector2(0.3f, 0.45f),
            frequence = 0.5f, appetit = 0.5f, vitesseMin = 0.1f, vitesseMax = 0.2f, points = 6 },
        new DefCrustace { nom = "Homard", nomAffiche = "Homard", couleur = new Color(0.45f, 0.15f, 0.12f), deCote = false,
            rarete = EspecePoisson.Rarete.Legendaire, prixKg = 30f, poidsMin = 0.5f, poidsMax = 3f, longueur = new Vector2(0.3f, 0.5f),
            frequence = 0.25f, appetit = 0.4f, vitesseMin = 0.08f, vitesseMax = 0.18f, points = 15 },
    };

    [MenuItem("Outils/Nabil/8. Créer les crustacés (crabe, crabe des neiges, homard)")]
    static void CreerCrustaces()
    {
        GameObject modele = AssetDatabase.LoadAssetAtPath<GameObject>(CheminModeleCrabe);
        if (modele == null)
        {
            EditorUtility.DisplayDialog("Crustacés", $"Modèle introuvable : {CheminModeleCrabe}\n(avec crab.png dans le même dossier).", "OK");
            return;
        }
        CreerDossier(DossierPrefabs);
        CreerDossier(DossierEspeces);
        CreerDossier(DossierAnimations);
        CreerDossier(DossierPrefabs + "/Materiaux");

        // 1. Animations : « Marche » (walk) et « Repos » (idle), en boucle.
        ModelImporter importeur = (ModelImporter)AssetImporter.GetAtPath(CheminModeleCrabe);
        importeur.animationType = ModelImporterAnimationType.Generic;
        importeur.importAnimation = true;
        ModelImporterClipAnimation[] clips = importeur.defaultClipAnimations;
        foreach (ModelImporterClipAnimation c in clips)
        {
            c.loopTime = true;
            if (c.name.ToLower().Contains("walk")) c.name = "Marche";
            else if (c.name.ToLower().Contains("idle")) c.name = "Repos";
        }
        importeur.clipAnimations = clips;
        importeur.SaveAndReimport();
        modele = AssetDatabase.LoadAssetAtPath<GameObject>(CheminModeleCrabe);

        AnimationClip[] anims = AssetDatabase.LoadAllAssetsAtPath(CheminModeleCrabe).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToArray();
        string cheminControleur = $"{DossierAnimations}/Anim_Crabe.controller";
        AnimatorController controleur = AssetDatabase.LoadAssetAtPath<AnimatorController>(cheminControleur);
        if (controleur == null)
        {
            controleur = AnimatorController.CreateAnimatorControllerAtPath(cheminControleur);
            var machine = controleur.layers[0].stateMachine;
            AnimationClip marche = anims.FirstOrDefault(c => c.name == "Marche") ?? anims.FirstOrDefault();
            AnimationClip repos = anims.FirstOrDefault(c => c.name == "Repos");
            var etatMarche = machine.AddState("Marche");
            etatMarche.motion = marche;
            var etatRepos = machine.AddState("Repos");
            etatRepos.motion = repos != null ? repos : marche;
            machine.defaultState = etatRepos;
        }

        // 2. Prefab de base : Poisson_Crabe.
        string cheminBase = $"{DossierPrefabs}/Poisson_Crabe.prefab";
        GameObject prefabBase = AssetDatabase.LoadAssetAtPath<GameObject>(cheminBase);
        if (prefabBase == null)
        {
            GameObject racine = new GameObject("Poisson_Crabe");
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modele);
            instance.name = "Modele";
            instance.transform.SetParent(racine.transform, false);
            Animator animateur = instance.GetComponentInChildren<Animator>();
            if (animateur == null) animateur = instance.AddComponent<Animator>();
            animateur.runtimeAnimatorController = controleur;
            animateur.applyRootMotion = false;

            Poisson poisson = racine.AddComponent<Poisson>();
            CrustaceComportement comportement = racine.AddComponent<CrustaceComportement>();
            poisson.AjusterHitbox();
            SerializedObject sc = new SerializedObject(comportement);
            sc.FindProperty("animateur").objectReferenceValue = animateur;
            sc.ApplyModifiedPropertiesWithoutUndo();

            prefabBase = PrefabUtility.SaveAsPrefabAsset(racine, cheminBase);
            Object.DestroyImmediate(racine);
        }
        float largeurModele = LongueurModele(prefabBase);

        // 3. Les espèces : le crabe utilise le prefab de base, les autres sont des variantes teintées.
        var creees = new System.Collections.Generic.List<EspecePoisson>();
        foreach (DefCrustace d in Crustaces)
        {
            string cheminEspece = $"{DossierEspeces}/Espece_{d.nom}.asset";
            EspecePoisson e = AssetDatabase.LoadAssetAtPath<EspecePoisson>(cheminEspece);
            if (e != null) { creees.Add(e); continue; } // déjà là : on garde tes réglages

            e = ScriptableObject.CreateInstance<EspecePoisson>();
            e.nomAffiche = d.nomAffiche;
            e.rarete = d.rarete;
            e.prixParKg = d.prixKg;
            e.points = d.points;
            e.poidsMin = d.poidsMin;
            e.poidsMax = d.poidsMax;
            e.echelleMin = d.longueur.x / largeurModele;
            e.echelleMax = d.longueur.y / largeurModele;
            e.vitesseMin = d.vitesseMin;
            e.vitesseMax = d.vitesseMax;
            e.profondeur = new Vector2(1f, 2f); // ils sont replacés au fond de toute façon
            e.appetit = d.appetit;
            e.frequence = d.frequence;
            e.enBanc = false;
            e.peutSauter = false;
            e.peutFuir = false;
            AssetDatabase.CreateAsset(e, cheminEspece);

            GameObject prefab;
            if (d.nom == "Crabe")
            {
                prefab = prefabBase;
            }
            else
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabBase);
                instance.name = "Poisson_" + d.nom;
                if (d.couleur.a > 0f) Teinter(instance, d.nom, d.couleur);
                prefab = PrefabUtility.SaveAsPrefabAsset(instance, $"{DossierPrefabs}/Poisson_{d.nom}.prefab");
                Object.DestroyImmediate(instance);
            }

            // Réglages propres à l'espèce sur son prefab : espèce et marche de côté.
            using (var edition = new PrefabUtility.EditPrefabContentsScope(AssetDatabase.GetAssetPath(prefab)))
            {
                GameObject r = edition.prefabContentsRoot;
                SerializedObject sp = new SerializedObject(r.GetComponent<Poisson>());
                sp.FindProperty("espece").objectReferenceValue = e;
                sp.ApplyModifiedPropertiesWithoutUndo();
                SerializedObject sc = new SerializedObject(r.GetComponent<CrustaceComportement>());
                sc.FindProperty("marcheDeCote").boolValue = d.deCote;
                sc.ApplyModifiedPropertiesWithoutUndo();
            }

            e.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(prefab)).GetComponent<Poisson>();
            EditorUtility.SetDirty(e);
            creees.Add(e);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        string message = $"Crustacés prêts : {string.Join(", ", creees.Select(x => x.nomAffiche))}\n\n" +
                         "Ils marchent au fond de la zone de nage et entrent dans les casiers (menu 9 pour tester).";

        // Ajout au générateur (sans enlever les poissons), seulement dans une scène de test.
        var scene = EditorSceneManager.GetActiveScene();
        GenerateurPoissons generateur = Object.FindFirstObjectByType<GenerateurPoissons>();
        if (generateur != null && !scene.path.StartsWith("Assets/_Projet/Scenes") && !EditorApplication.isPlaying &&
            EditorUtility.DisplayDialog("Crustacés", message + "\n\nLes ajouter au générateur de cette scène ?", "Oui", "Non"))
        {
            SerializedObject sg = new SerializedObject(generateur);
            SerializedProperty liste = sg.FindProperty("especes");
            foreach (EspecePoisson e in creees)
            {
                bool present = false;
                for (int i = 0; i < liste.arraySize; i++)
                    if (liste.GetArrayElementAtIndex(i).objectReferenceValue == e) present = true;
                if (present) continue;
                liste.arraySize++;
                liste.GetArrayElementAtIndex(liste.arraySize - 1).objectReferenceValue = e;
            }
            sg.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scene);
        }
        else
        {
            EditorUtility.DisplayDialog("Crustacés", message, "OK");
        }
    }

    // ---------- 9. Casier de test ----------

    [MenuItem("Outils/Nabil/9. Créer un casier de test dans la scène")]
    static void CreerCasierTest()
    {
        ZoneNage zone = Object.FindFirstObjectByType<ZoneNage>();
        if (zone == null)
        {
            EditorUtility.DisplayDialog("Casier de test", "Lance d'abord le menu 3 (il faut une zone de nage).", "OK");
            return;
        }

        GameObject casier = new GameObject("CasierTest");
        casier.transform.position = new Vector3(zone.transform.position.x, zone.SurfaceY + 0.6f, zone.transform.position.z);

        GameObject visuel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visuel.name = "Visuel";
        Object.DestroyImmediate(visuel.GetComponent<Collider>());
        visuel.transform.SetParent(casier.transform, false);
        visuel.transform.localScale = new Vector3(0.6f, 0.3f, 0.6f);

        casier.AddComponent<Casier>();
        casier.AddComponent<TestCasierClavier>();
        Selection.activeGameObject = casier;

        if (!EditorApplication.isPlaying)
        {
            Undo.RegisterCreatedObjectUndo(casier, "Casier de test");
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }
        Debug.Log("[Casier] Casier de test créé. En Play : C = descendre/remonter, V = vider.");
    }

    // ---------- 10. Créatures du pack Pixit3D (Asset Store) ----------

    class DefPixit
    {
        public string nom, nomAffiche, prefabPixit;   // prefabPixit = nom du prefab du pack
        public bool nage;                              // true = nage (canne), false = marche au fond (casier)
        public bool deCote;
        public EspecePoisson.Rarete rarete;
        public float prixKg, poidsMin, poidsMax, frequence, appetit, vitesseMin, vitesseMax;
        public float endurance = 6f, force = 0.5f;
        public Vector2 longueur, profondeur = new Vector2(0.5f, 1.5f);
        public int points;
        public bool banc, saute, peutEtreRare = true;
        public float sautsMin = 1f;
    }

    static readonly DefPixit[] CreaturesPixit =
    {
        // Nagent : se pêchent à la canne
        new DefPixit { nom = "Seiche", nomAffiche = "Seiche", prefabPixit = "Cuttlefish_Rigged_Unity", nage = true,
            rarete = EspecePoisson.Rarete.PeuCommun, prixKg = 14f, poidsMin = 0.5f, poidsMax = 2f, longueur = new Vector2(0.2f, 0.35f),
            frequence = 0.8f, appetit = 0.5f, vitesseMin = 0.4f, vitesseMax = 0.8f, endurance = 7f, force = 0.55f, points = 3 },
        new DefPixit { nom = "PoissonGlobe", nomAffiche = "Poisson-globe", prefabPixit = "BabyPutterfish_Rigged_Unity", nage = true,
            rarete = EspecePoisson.Rarete.Rare, prixKg = 30f, poidsMin = 0.3f, poidsMax = 1.2f, longueur = new Vector2(0.15f, 0.3f),
            frequence = 0.4f, appetit = 0.4f, vitesseMin = 0.3f, vitesseMax = 0.6f, endurance = 6f, force = 0.5f, points = 6 },
        // Marchent au fond : se prennent au casier
        new DefPixit { nom = "Crevette", nomAffiche = "Crevette", prefabPixit = "Shrimp_Rigged_Unity",
            rarete = EspecePoisson.Rarete.Commun, prixKg = 12f, poidsMin = 0.02f, poidsMax = 0.08f, longueur = new Vector2(0.08f, 0.14f),
            frequence = 2f, appetit = 0.8f, vitesseMin = 0.1f, vitesseMax = 0.2f, points = 1 },
        new DefPixit { nom = "CrabeRouge", nomAffiche = "Crabe rouge", prefabPixit = "Crab_Rigged_Unity", deCote = true,
            rarete = EspecePoisson.Rarete.PeuCommun, prixKg = 12f, poidsMin = 0.5f, poidsMax = 1.5f, longueur = new Vector2(0.2f, 0.3f),
            frequence = 1f, appetit = 0.6f, vitesseMin = 0.12f, vitesseMax = 0.22f, points = 3 },
        new DefPixit { nom = "Pieuvre", nomAffiche = "Pieuvre", prefabPixit = "Octopus_Rigged_Unity",
            rarete = EspecePoisson.Rarete.Rare, prixKg = 25f, poidsMin = 1f, poidsMax = 5f, longueur = new Vector2(0.4f, 0.7f),
            frequence = 0.3f, appetit = 0.4f, vitesseMin = 0.08f, vitesseMax = 0.15f, points = 6 },
    };

    [MenuItem("Outils/Nabil/10. Créer les créatures Pixit3D (seiche, poisson-globe, crevette, crabe rouge, pieuvre)")]
    static void CreerCreaturesPixit() => CreerDepuisPack(CreaturesPixit, "Créatures Pixit3D");

    // Crée espèce + prefab pour chaque créature d'un pack (le modèle du pack devient l'enfant « Modele »).
    // Si le modèle a un Animator (pack animé), la nage utilise son animation ; sinon elle ondule.
    static void CreerDepuisPack(DefPixit[] defs, string titre)
    {
        CreerDossier(DossierPrefabs);
        CreerDossier(DossierEspeces);

        var creees = new System.Collections.Generic.List<EspecePoisson>();
        var introuvables = new System.Collections.Generic.List<string>();

        foreach (DefPixit d in defs)
        {
            string cheminEspece = $"{DossierEspeces}/Espece_{d.nom}.asset";
            EspecePoisson e = AssetDatabase.LoadAssetAtPath<EspecePoisson>(cheminEspece);
            if (e != null) { creees.Add(e); continue; } // déjà là : on garde tes réglages

            // Le prefab du pack, où qu'il soit (dossier PixitGames ou ThirdParty).
            string chemin = AssetDatabase.FindAssets($"{d.prefabPixit} t:Prefab")
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(c => System.IO.Path.GetFileNameWithoutExtension(c) == d.prefabPixit);
            GameObject source = chemin != null ? AssetDatabase.LoadAssetAtPath<GameObject>(chemin) : null;
            if (source == null) { introuvables.Add(d.prefabPixit); continue; }

            // Racine + modèle du pack en enfant
            GameObject racine = new GameObject("Poisson_" + d.nom);
            GameObject modele = (GameObject)PrefabUtility.InstantiatePrefab(source);
            modele.name = "Modele";
            modele.transform.SetParent(racine.transform, false);
            foreach (Collider c in modele.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c, true);
            // Scripts et physique du pack (ex. banc de démo) : nos scripts s'en occupent.
            foreach (MonoBehaviour mb in modele.GetComponentsInChildren<MonoBehaviour>()) Object.DestroyImmediate(mb, true);
            foreach (Rigidbody rb in modele.GetComponentsInChildren<Rigidbody>()) Object.DestroyImmediate(rb, true);
            Animator animPack = modele.GetComponentInChildren<Animator>();
            if (animPack != null) animPack.applyRootMotion = false;

            Poisson poisson = racine.AddComponent<Poisson>();
            if (d.nage)
            {
                PoissonComportement comportement = racine.AddComponent<PoissonComportement>();
                racine.AddComponent<PoissonMordeur>();
                SerializedObject sc = new SerializedObject(comportement);
                sc.FindProperty("modele").objectReferenceValue = modele.transform;
                sc.FindProperty("angleOndulation").floatValue = animPack != null ? 0f : 8f; // animé : pas d'ondulation en plus
                if (animPack != null) sc.FindProperty("animateur").objectReferenceValue = animPack;
                sc.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                CrustaceComportement comportement = racine.AddComponent<CrustaceComportement>();
                SerializedObject sc = new SerializedObject(comportement);
                sc.FindProperty("modele").objectReferenceValue = modele.transform;
                sc.FindProperty("marcheDeCote").boolValue = d.deCote;
                sc.ApplyModifiedPropertiesWithoutUndo();
            }
            poisson.AjusterHitbox();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(racine, $"{DossierPrefabs}/Poisson_{d.nom}.prefab");
            Object.DestroyImmediate(racine);
            float longueurModele = LongueurModele(prefab);

            e = ScriptableObject.CreateInstance<EspecePoisson>();
            e.nomAffiche = d.nomAffiche;
            e.rarete = d.rarete;
            e.prixParKg = d.prixKg;
            e.points = d.points;
            e.poidsMin = d.poidsMin;
            e.poidsMax = d.poidsMax;
            e.echelleMin = d.longueur.x / longueurModele;
            e.echelleMax = d.longueur.y / longueurModele;
            e.vitesseMin = d.vitesseMin;
            e.vitesseMax = d.vitesseMax;
            e.profondeur = d.profondeur;
            e.appetit = d.appetit;
            e.enduranceCombat = d.endurance;
            e.forceCombat = d.force;
            e.frequence = d.frequence;
            e.enBanc = d.banc;
            e.peutSauter = d.saute;
            e.sautsParMinute = d.sautsMin;
            e.peutEtreRare = d.peutEtreRare;
            e.prefab = prefab.GetComponent<Poisson>();
            AssetDatabase.CreateAsset(e, cheminEspece);

            using (var edition = new PrefabUtility.EditPrefabContentsScope(AssetDatabase.GetAssetPath(prefab)))
            {
                SerializedObject sp = new SerializedObject(edition.prefabContentsRoot.GetComponent<Poisson>());
                sp.FindProperty("espece").objectReferenceValue = e;
                sp.ApplyModifiedPropertiesWithoutUndo();
            }
            creees.Add(e);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        string message = $"Prêtes : {string.Join(", ", creees.Select(x => x.nomAffiche))}\n";
        if (introuvables.Count > 0) message += $"Introuvables (pack importé ?) : {string.Join(", ", introuvables)}\n";
        message += "\nVérifie dans chaque prefab Poisson_… que la tête pointe vers la flèche bleue (Z).\n" +
                   "Sinon, tourne l'enfant « Modele » (Rotation Y = 90, 180 ou -90).";

        var scene = EditorSceneManager.GetActiveScene();
        GenerateurPoissons generateur = Object.FindFirstObjectByType<GenerateurPoissons>();
        if (generateur != null && creees.Count > 0 && !scene.path.StartsWith("Assets/_Projet/Scenes") && !EditorApplication.isPlaying &&
            EditorUtility.DisplayDialog(titre, message + "\n\nLes ajouter au générateur de cette scène ?", "Oui", "Non"))
        {
            SerializedObject sg = new SerializedObject(generateur);
            SerializedProperty liste = sg.FindProperty("especes");
            foreach (EspecePoisson e in creees)
            {
                bool present = false;
                for (int i = 0; i < liste.arraySize; i++)
                    if (liste.GetArrayElementAtIndex(i).objectReferenceValue == e) present = true;
                if (present) continue;
                liste.arraySize++;
                liste.GetArrayElementAtIndex(liste.arraySize - 1).objectReferenceValue = e;
            }
            sg.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scene);
        }
        else
        {
            EditorUtility.DisplayDialog(titre, message, "OK");
        }
    }

    // ---------- 13. Pack KOFT « Low Poly Fish Pack — 25 Animated Fish » ----------
    // Prix = valeur du jeu inspirée du marché : au kilo pour les poissons de consommation,
    // et environ le prix d'un poisson d'aquarium pour les petits poissons tropicaux.

    static readonly DefPixit[] PoissonsKoft =
    {
        new DefPixit { nom = "Espadon", nomAffiche = "Espadon", prefabPixit = "Fish_01", nage = true, rarete = EspecePoisson.Rarete.Legendaire,
            prixKg = 45f, poidsMin = 40f, poidsMax = 120f, longueur = new Vector2(1.8f, 2.6f), frequence = 0.08f,
            appetit = 0.2f, endurance = 30f, force = 1.0f, vitesseMin = 1.2f, vitesseMax = 2.0f,
            profondeur = new Vector2(0.6f, 1.8f), banc = false, saute = true, sautsMin = 1.5f, peutEtreRare = false, points = 20 },
        new DefPixit { nom = "ThonAlbacore", nomAffiche = "Thon albacore", prefabPixit = "Fish_02", nage = true, rarete = EspecePoisson.Rarete.Rare,
            prixKg = 35f, poidsMin = 10f, poidsMax = 40f, longueur = new Vector2(0.8f, 1.4f), frequence = 0.25f,
            appetit = 0.3f, endurance = 18f, force = 0.85f, vitesseMin = 1.0f, vitesseMax = 1.6f,
            profondeur = new Vector2(0.5f, 1.6f), banc = true, saute = false, sautsMin = 1f, peutEtreRare = true, points = 8 },
        new DefPixit { nom = "Bonite", nomAffiche = "Bonite", prefabPixit = "Fish_03", nage = true, rarete = EspecePoisson.Rarete.PeuCommun,
            prixKg = 15f, poidsMin = 2f, poidsMax = 8f, longueur = new Vector2(0.5f, 0.8f), frequence = 0.6f,
            appetit = 0.5f, endurance = 8f, force = 0.6f, vitesseMin = 0.9f, vitesseMax = 1.4f,
            profondeur = new Vector2(0.4f, 1.4f), banc = true, saute = false, sautsMin = 1f, peutEtreRare = true, points = 3 },
        new DefPixit { nom = "PoissonChat", nomAffiche = "Poisson-chat", prefabPixit = "Fish_04", nage = true, rarete = EspecePoisson.Rarete.Commun,
            prixKg = 8f, poidsMin = 1f, poidsMax = 5f, longueur = new Vector2(0.4f, 0.7f), frequence = 0.8f,
            appetit = 0.6f, endurance = 7f, force = 0.55f, vitesseMin = 0.3f, vitesseMax = 0.6f,
            profondeur = new Vector2(1.0f, 2.0f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = true, points = 1 },
        new DefPixit { nom = "PoissonClown", nomAffiche = "Poisson-clown", prefabPixit = "Fish_05", nage = true, rarete = EspecePoisson.Rarete.Commun,
            prixKg = 400f, poidsMin = 0.03f, poidsMax = 0.08f, longueur = new Vector2(0.08f, 0.12f), frequence = 1.5f,
            appetit = 0.8f, endurance = 2f, force = 0.2f, vitesseMin = 0.3f, vitesseMax = 0.6f,
            profondeur = new Vector2(0.3f, 1.2f), banc = true, saute = false, sautsMin = 1f, peutEtreRare = true, points = 1 },
        new DefPixit { nom = "VivaneauRouge", nomAffiche = "Vivaneau rouge", prefabPixit = "Fish_06", nage = true, rarete = EspecePoisson.Rarete.PeuCommun,
            prixKg = 22f, poidsMin = 1f, poidsMax = 6f, longueur = new Vector2(0.4f, 0.7f), frequence = 0.7f,
            appetit = 0.5f, endurance = 8f, force = 0.6f, vitesseMin = 0.5f, vitesseMax = 0.9f,
            profondeur = new Vector2(0.6f, 1.6f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = true, points = 3 },
        new DefPixit { nom = "ChirurgienBleu", nomAffiche = "Chirurgien bleu", prefabPixit = "Fish_07", nage = true, rarete = EspecePoisson.Rarete.PeuCommun,
            prixKg = 120f, poidsMin = 0.2f, poidsMax = 0.5f, longueur = new Vector2(0.2f, 0.3f), frequence = 0.7f,
            appetit = 0.6f, endurance = 4f, force = 0.35f, vitesseMin = 0.4f, vitesseMax = 0.8f,
            profondeur = new Vector2(0.3f, 1.2f), banc = true, saute = false, sautsMin = 1f, peutEtreRare = true, points = 3 },
        new DefPixit { nom = "PerroquetVert", nomAffiche = "Poisson-perroquet vert", prefabPixit = "Fish_08", nage = true, rarete = EspecePoisson.Rarete.Commun,
            prixKg = 12f, poidsMin = 1f, poidsMax = 4f, longueur = new Vector2(0.35f, 0.6f), frequence = 1.0f,
            appetit = 0.6f, endurance = 6f, force = 0.5f, vitesseMin = 0.4f, vitesseMax = 0.8f,
            profondeur = new Vector2(0.4f, 1.4f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = true, points = 1 },
        new DefPixit { nom = "Combattant", nomAffiche = "Combattant", prefabPixit = "Fish_09", nage = true, rarete = EspecePoisson.Rarete.PeuCommun,
            prixKg = 500f, poidsMin = 0.02f, poidsMax = 0.04f, longueur = new Vector2(0.07f, 0.1f), frequence = 0.6f,
            appetit = 0.7f, endurance = 2f, force = 0.2f, vitesseMin = 0.3f, vitesseMax = 0.5f,
            profondeur = new Vector2(0.3f, 1.0f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = true, points = 3 },
        new DefPixit { nom = "ClownArlequin", nomAffiche = "Poisson-clown arlequin", prefabPixit = "Fish_10", nage = true, rarete = EspecePoisson.Rarete.Rare,
            prixKg = 600f, poidsMin = 0.04f, poidsMax = 0.1f, longueur = new Vector2(0.09f, 0.14f), frequence = 0.35f,
            appetit = 0.6f, endurance = 3f, force = 0.25f, vitesseMin = 0.3f, vitesseMax = 0.6f,
            profondeur = new Vector2(0.3f, 1.2f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = true, points = 6 },
        new DefPixit { nom = "Baudroie", nomAffiche = "Baudroie", prefabPixit = "Fish_11", nage = true, rarete = EspecePoisson.Rarete.Rare,
            prixKg = 18f, poidsMin = 3f, poidsMax = 15f, longueur = new Vector2(0.5f, 0.9f), frequence = 0.3f,
            appetit = 0.5f, endurance = 10f, force = 0.7f, vitesseMin = 0.2f, vitesseMax = 0.4f,
            profondeur = new Vector2(1.2f, 2.0f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = true, points = 6 },
        new DefPixit { nom = "Merou", nomAffiche = "Mérou", prefabPixit = "Fish_12", nage = true, rarete = EspecePoisson.Rarete.Rare,
            prixKg = 25f, poidsMin = 5f, poidsMax = 25f, longueur = new Vector2(0.6f, 1.0f), frequence = 0.35f,
            appetit = 0.4f, endurance = 14f, force = 0.8f, vitesseMin = 0.3f, vitesseMax = 0.6f,
            profondeur = new Vector2(1.0f, 2.0f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = true, points = 6 },
        new DefPixit { nom = "LabreArcEnCiel", nomAffiche = "Labre arc-en-ciel", prefabPixit = "Fish_13", nage = true, rarete = EspecePoisson.Rarete.PeuCommun,
            prixKg = 40f, poidsMin = 0.3f, poidsMax = 1f, longueur = new Vector2(0.25f, 0.4f), frequence = 0.6f,
            appetit = 0.6f, endurance = 4f, force = 0.4f, vitesseMin = 0.5f, vitesseMax = 0.9f,
            profondeur = new Vector2(0.4f, 1.4f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = true, points = 3 },
        new DefPixit { nom = "PoissonGlobeEpineux", nomAffiche = "Poisson-globe épineux", prefabPixit = "Fish_14", nage = true, rarete = EspecePoisson.Rarete.Rare,
            prixKg = 30f, poidsMin = 0.3f, poidsMax = 1.2f, longueur = new Vector2(0.15f, 0.3f), frequence = 0.4f,
            appetit = 0.4f, endurance = 5f, force = 0.45f, vitesseMin = 0.2f, vitesseMax = 0.45f,
            profondeur = new Vector2(0.4f, 1.4f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = true, points = 6 },
        new DefPixit { nom = "PoissonAnge", nomAffiche = "Poisson-ange", prefabPixit = "Fish_15", nage = true, rarete = EspecePoisson.Rarete.PeuCommun,
            prixKg = 150f, poidsMin = 0.2f, poidsMax = 0.6f, longueur = new Vector2(0.15f, 0.25f), frequence = 0.6f,
            appetit = 0.6f, endurance = 3f, force = 0.35f, vitesseMin = 0.3f, vitesseMax = 0.6f,
            profondeur = new Vector2(0.4f, 1.4f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = true, points = 3 },
        new DefPixit { nom = "BalisteClown", nomAffiche = "Baliste-clown", prefabPixit = "Fish_16", nage = true, rarete = EspecePoisson.Rarete.Rare,
            prixKg = 120f, poidsMin = 0.4f, poidsMax = 1.2f, longueur = new Vector2(0.25f, 0.4f), frequence = 0.3f,
            appetit = 0.4f, endurance = 6f, force = 0.55f, vitesseMin = 0.4f, vitesseMax = 0.7f,
            profondeur = new Vector2(0.5f, 1.5f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = true, points = 6 },
        new DefPixit { nom = "Sergent", nomAffiche = "Sergent-major", prefabPixit = "Fish_17", nage = true, rarete = EspecePoisson.Rarete.Commun,
            prixKg = 60f, poidsMin = 0.1f, poidsMax = 0.3f, longueur = new Vector2(0.12f, 0.2f), frequence = 1.3f,
            appetit = 0.7f, endurance = 3f, force = 0.3f, vitesseMin = 0.4f, vitesseMax = 0.8f,
            profondeur = new Vector2(0.3f, 1.2f), banc = true, saute = false, sautsMin = 1f, peutEtreRare = true, points = 1 },
        new DefPixit { nom = "Discus", nomAffiche = "Discus", prefabPixit = "Fish_18", nage = true, rarete = EspecePoisson.Rarete.Rare,
            prixKg = 300f, poidsMin = 0.15f, poidsMax = 0.35f, longueur = new Vector2(0.15f, 0.22f), frequence = 0.35f,
            appetit = 0.5f, endurance = 3f, force = 0.3f, vitesseMin = 0.25f, vitesseMax = 0.5f,
            profondeur = new Vector2(0.4f, 1.4f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = true, points = 6 },
        new DefPixit { nom = "Demoiselle", nomAffiche = "Demoiselle verte", prefabPixit = "Fish_19", nage = true, rarete = EspecePoisson.Rarete.Commun,
            prixKg = 300f, poidsMin = 0.02f, poidsMax = 0.06f, longueur = new Vector2(0.07f, 0.1f), frequence = 1.6f,
            appetit = 0.8f, endurance = 2f, force = 0.2f, vitesseMin = 0.4f, vitesseMax = 0.8f,
            profondeur = new Vector2(0.3f, 1.2f), banc = true, saute = false, sautsMin = 1f, peutEtreRare = true, points = 1 },
        new DefPixit { nom = "RequinBleu", nomAffiche = "Requin bleu", prefabPixit = "Fish_20", nage = true, rarete = EspecePoisson.Rarete.Legendaire,
            prixKg = 12f, poidsMin = 50f, poidsMax = 150f, longueur = new Vector2(1.8f, 2.6f), frequence = 0.08f,
            appetit = 0.15f, endurance = 40f, force = 1.0f, vitesseMin = 1.0f, vitesseMax = 1.6f,
            profondeur = new Vector2(1.0f, 2.0f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = false, points = 20 },
        new DefPixit { nom = "PerroquetRouge", nomAffiche = "Poisson-perroquet rouge", prefabPixit = "Fish_21", nage = true, rarete = EspecePoisson.Rarete.PeuCommun,
            prixKg = 15f, poidsMin = 2f, poidsMax = 6f, longueur = new Vector2(0.45f, 0.7f), frequence = 0.6f,
            appetit = 0.5f, endurance = 7f, force = 0.55f, vitesseMin = 0.4f, vitesseMax = 0.8f,
            profondeur = new Vector2(0.4f, 1.4f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = true, points = 3 },
        new DefPixit { nom = "PoissonCoffre", nomAffiche = "Poisson-coffre", prefabPixit = "Fish_22", nage = true, rarete = EspecePoisson.Rarete.Rare,
            prixKg = 150f, poidsMin = 0.1f, poidsMax = 0.4f, longueur = new Vector2(0.12f, 0.25f), frequence = 0.35f,
            appetit = 0.5f, endurance = 3f, force = 0.3f, vitesseMin = 0.2f, vitesseMax = 0.4f,
            profondeur = new Vector2(0.4f, 1.4f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = true, points = 6 },
        new DefPixit { nom = "Guppy", nomAffiche = "Guppy", prefabPixit = "Fish_23", nage = true, rarete = EspecePoisson.Rarete.Commun,
            prixKg = 800f, poidsMin = 0.005f, poidsMax = 0.015f, longueur = new Vector2(0.06f, 0.08f), frequence = 1.5f,
            appetit = 0.9f, endurance = 1f, force = 0.1f, vitesseMin = 0.4f, vitesseMax = 0.7f,
            profondeur = new Vector2(0.3f, 1.0f), banc = true, saute = false, sautsMin = 1f, peutEtreRare = true, points = 1 },
        new DefPixit { nom = "Plie", nomAffiche = "Plie", prefabPixit = "Fish_24", nage = true, rarete = EspecePoisson.Rarete.PeuCommun,
            prixKg = 10f, poidsMin = 0.5f, poidsMax = 3f, longueur = new Vector2(0.3f, 0.5f), frequence = 0.7f,
            appetit = 0.5f, endurance = 6f, force = 0.5f, vitesseMin = 0.2f, vitesseMax = 0.4f,
            profondeur = new Vector2(1.4f, 2.0f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = true, points = 3 },
        new DefPixit { nom = "PoissonPapillon", nomAffiche = "Poisson-papillon", prefabPixit = "Fish_25", nage = true, rarete = EspecePoisson.Rarete.Rare,
            prixKg = 200f, poidsMin = 0.1f, poidsMax = 0.3f, longueur = new Vector2(0.12f, 0.2f), frequence = 0.35f,
            appetit = 0.5f, endurance = 3f, force = 0.3f, vitesseMin = 0.3f, vitesseMax = 0.6f,
            profondeur = new Vector2(0.4f, 1.4f), banc = false, saute = false, sautsMin = 1f, peutEtreRare = true, points = 6 },
    };

    [MenuItem("Outils/Nabil/13. Créer les 25 poissons animés (pack KOFT)")]
    static void CreerPoissonsKoft() => CreerDepuisPack(PoissonsKoft, "Poissons animés (KOFT)");

    // ---------- 14. Prix réels par poisson ----------
    // Prix d'UN poisson ($), inspirés du marché réel mais resserrés pour le jeu (de 5 $ à 300 $) :
    // l'ordre reste réaliste (thon > espadon > mérou > saumon > morue > hareng…), sans écarts énormes.
    // La rareté (et donc la fréquence d'apparition) découle du prix : plus c'est cher, plus c'est rare.

    static readonly System.Collections.Generic.Dictionary<string, float> PrixReels =
        new System.Collections.Generic.Dictionary<string, float>
    {
        { "Fish1", 8f },
        { "Fish2", 20f },
        { "Fish3", 50f },
        { "Fish2Dore", 200f },
        { "Crevette", 5f },
        { "Hareng", 8f },
        { "Guppy", 8f },
        { "Maquereau", 10f },
        { "Crabe", 10f },
        { "Demoiselle", 12f },
        { "CrabeRouge", 15f },
        { "Seiche", 20f },
        { "Combattant", 20f },
        { "Sergent", 20f },
        { "Plie", 20f },
        { "PoissonChat", 22f },
        { "PerroquetVert", 25f },
        { "PoissonClown", 30f },
        { "PerroquetRouge", 30f },
        { "Homard", 35f },
        { "CrabeDesNeiges", 35f },
        { "PoissonGlobe", 35f },
        { "Bar", 35f },
        { "Bonite", 40f },
        { "LabreArcEnCiel", 40f },
        { "PoissonGlobeEpineux", 40f },
        { "PoissonPapillon", 50f },
        { "Morue", 50f },
        { "Pieuvre", 55f },
        { "ChirurgienBleu", 55f },
        { "PoissonCoffre", 55f },
        { "PoissonAnge", 60f },
        { "VivaneauRouge", 65f },
        { "Discus", 70f },
        { "ClownArlequin", 70f },
        { "Baudroie", 75f },
        { "Saumon", 80f },
        { "BalisteClown", 85f },
        { "Merou", 120f },
        { "Requin", 130f },
        { "RequinBleu", 140f },
        { "Fletan", 150f },
        { "ThonAlbacore", 170f },
        { "Espadon", 250f },
        { "ThonRouge", 300f },
    };

    static EspecePoisson.Rarete RaretePourPrix(float prix) =>
        prix < 20f ? EspecePoisson.Rarete.Commun :
        prix < 45f ? EspecePoisson.Rarete.PeuCommun :
        prix < 100f ? EspecePoisson.Rarete.Rare :
        prix < 200f ? EspecePoisson.Rarete.TresRare :
        EspecePoisson.Rarete.Legendaire;

    // Plus c'est cher, moins il en apparaît.
    static float FrequencePourRarete(EspecePoisson.Rarete r) => r switch
    {
        EspecePoisson.Rarete.Commun => 2f,
        EspecePoisson.Rarete.PeuCommun => 1f,
        EspecePoisson.Rarete.Rare => 0.5f,
        EspecePoisson.Rarete.TresRare => 0.25f,
        EspecePoisson.Rarete.Legendaire => 0.1f,
        _ => 1f
    };

    [MenuItem("Outils/Nabil/14. Appliquer les prix par poisson (5 $ à 300 $)")]
    static void AppliquerPrixParPoisson()
    {
        var lignes = new System.Collections.Generic.List<string>();
        var inconnues = new System.Collections.Generic.List<string>();
        string[] decor = { "Dolphin", "Whale", "Mantaray" }; // décor seulement : pas de prix

        foreach (string guid in AssetDatabase.FindAssets("t:EspecePoisson", new[] { DossierEspeces }))
        {
            string chemin = AssetDatabase.GUIDToAssetPath(guid);
            EspecePoisson e = AssetDatabase.LoadAssetAtPath<EspecePoisson>(chemin);
            if (e == null) continue;
            string nom = System.IO.Path.GetFileNameWithoutExtension(chemin).Replace("Espece_", "");
            if (decor.Contains(nom)) continue;

            float prix;
            if (!PrixReels.TryGetValue(nom, out prix)) { prix = e.prixParPoisson; inconnues.Add(nom); }

            EspecePoisson.Rarete niveau = RaretePourPrix(prix);
            e.rarete = niveau;
            e.prixParPoisson = prix;
            e.frequence = FrequencePourRarete(niveau);
            EditorUtility.SetDirty(e);
            lignes.Add($"{e.nomAffiche} : {e.prixParPoisson:0} $");
        }
        AssetDatabase.SaveAssets();

        string message = $"{lignes.Count} espèces réglées (prix par poisson).";
        if (inconnues.Count > 0)
            message += $"\n\nPas dans la liste (prix gardé, à régler dans l'espèce) : {string.Join(", ", inconnues)}";
        message += "\n\nBonus des versions rares : géant ×1,5, albinos ×5, doré ×10.";
        Debug.Log("[Prix] " + string.Join(" · ", lignes));
        EditorUtility.DisplayDialog("Prix par poisson", message, "OK");
    }

    // ---------- 15. Tester toutes les espèces (en Play, sans modifier la scène) ----------

    [MenuItem("Outils/Nabil/15. Tester toutes les espèces dans cette scène (en Play)")]
    static void TesterToutesLesEspeces()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Tester les espèces",
                "Lance d'abord le jeu (▶). Ce menu change le générateur seulement pendant le test : rien n'est enregistré.", "OK");
            return;
        }
        GenerateurPoissons generateur = Object.FindFirstObjectByType<GenerateurPoissons>();
        if (generateur == null)
        {
            EditorUtility.DisplayDialog("Tester les espèces", "Aucun GenerateurPoissons dans la scène.", "OK");
            return;
        }

        EspecePoisson[] toutes = AssetDatabase.FindAssets("t:EspecePoisson", new[] { DossierEspeces })
            .Select(g => AssetDatabase.LoadAssetAtPath<EspecePoisson>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(e => e != null && e.prefab != null)
            .ToArray();

        // Zone assez profonde pour les 4 niveaux (surface, milieu, fond, abysses) — seulement pendant le test.
        ZoneNage zoneTest = Object.FindFirstObjectByType<ZoneNage>();
        if (zoneTest != null && zoneTest.taille.y < ProfondeurZoneConseillee)
        {
            float surface = zoneTest.SurfaceY;
            zoneTest.taille.y = ProfondeurZoneConseillee;
            // Le haut de la boîte reste à la surface ; elle descend plus bas.
            zoneTest.transform.position = new Vector3(zoneTest.transform.position.x, surface - ProfondeurZoneConseillee * 0.5f, zoneTest.transform.position.z);
        }

        SerializedObject sg = new SerializedObject(generateur);
        SerializedProperty liste = sg.FindProperty("especes");
        liste.arraySize = toutes.Length;
        for (int i = 0; i < toutes.Length; i++) liste.GetArrayElementAtIndex(i).objectReferenceValue = toutes[i];
        SerializedProperty max = sg.FindProperty("maxPoissons");
        if (max.intValue < 45) max.intValue = 45;
        sg.ApplyModifiedPropertiesWithoutUndo();

        generateur.Reinitialiser();
        Debug.Log($"[Poissons] Test : {toutes.Length} espèces dans le générateur, {max.intValue} poissons. (Annulé à l'arrêt du jeu.)");
    }

    // ---------- 16. Crochet à main (gaffe) ----------

    const string DossierObjets = "Assets/_Projet/Prefabs/Objets";

    [MenuItem("Outils/Nabil/16. Créer le crochet à main (+ un crochet de test devant le joueur)")]
    static void CreerCrochet()
    {
        CreerDossier(DossierObjets);
        string chemin = $"{DossierObjets}/CrochetMain.prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(chemin);
        if (prefab == null || (!EditorApplication.isPlaying && EditorUtility.DisplayDialog("Crochet à main",
                "Le prefab existe déjà. Le recréer ?", "Recréer", "Garder")))
            prefab = ConstruireCrochet(chemin);

        // Un crochet de test (clavier) devant le joueur, au-dessus de l'eau. En Play : rien n'est enregistré.
        Camera cam = Camera.main;
        GameObject test = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        test.name = "CrochetTest";
        if (cam != null)
        {
            Vector3 avant = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (avant.sqrMagnitude < 0.01f) avant = Vector3.forward;
            test.transform.SetPositionAndRotation(cam.transform.position + avant * 0.5f + Vector3.down * 0.3f,
                Quaternion.LookRotation(avant, Vector3.up));
        }
        Rigidbody rb = test.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true; // le test le tient en l'air
        test.AddComponent<TestCrochetClavier>();
        Selection.activeGameObject = test;

        if (!EditorApplication.isPlaying)
        {
            Undo.RegisterCreatedObjectUndo(test, "Crochet de test");
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }
        Debug.Log($"[Crochet] Prefab : {chemin}. Crochet de test ajouté : en Play, G = coup de crochet, H = vendre.");
    }

    static GameObject ConstruireCrochet(string chemin)
    {
        Material bois = MateriauSimple($"{DossierObjets}/Mat_CrochetBois.mat", new Color(0.45f, 0.3f, 0.17f), 0f, 0.3f);
        Material metal = MateriauSimple($"{DossierObjets}/Mat_CrochetMetal.mat", new Color(0.6f, 0.62f, 0.65f), 0.9f, 0.7f);

        // Le manche est le long de l'axe Z (vers l'avant de la main) : poignée à z = 0, crochet à z = 1,8 m.
        GameObject racine = new GameObject("CrochetMain");

        GameObject manche = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        manche.name = "Manche";
        manche.transform.SetParent(racine.transform, false);
        manche.transform.localPosition = new Vector3(0f, 0f, 0.9f);
        manche.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        manche.transform.localScale = new Vector3(0.035f, 0.9f, 0.035f);
        manche.GetComponent<Renderer>().sharedMaterial = bois;   // garde son collider (pour poser le crochet)

        // Crochet : une tige qui part vers le bas, puis la pointe qui remonte vers l'arrière.
        GameObject tige = PieceCrochet("Tige", racine.transform, new Vector3(0f, -0.07f, 1.82f), Quaternion.Euler(-20f, 0f, 0f), 0.16f, metal);
        GameObject retour = PieceCrochet("Retour", racine.transform, new Vector3(0f, -0.15f, 1.76f), Quaternion.Euler(60f, 0f, 0f), 0.12f, metal);

        GameObject pointe = new GameObject("Pointe");
        pointe.transform.SetParent(racine.transform, false);
        pointe.transform.localPosition = new Vector3(0f, -0.12f, 1.72f);

        GameObject prise = new GameObject("PointDePrise");
        prise.transform.SetParent(racine.transform, false);
        prise.transform.localPosition = new Vector3(0f, 0f, 0.15f);

        Rigidbody rb = racine.AddComponent<Rigidbody>();
        rb.mass = 1.2f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        var grab = racine.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        grab.attachTransform = prise.transform;

        // Comme la canne et l'arc : reste posé sur le support jusqu'à ce qu'on le prenne (script de Noah).
        racine.AddComponent<RestePose>();

        CrochetMain crochet = racine.AddComponent<CrochetMain>();
        SerializedObject so = new SerializedObject(crochet);
        so.FindProperty("pointe").objectReferenceValue = pointe.transform;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject resultat = PrefabUtility.SaveAsPrefabAsset(racine, chemin);
        Object.DestroyImmediate(racine);
        AssetDatabase.SaveAssets();
        return resultat;
    }

    static GameObject PieceCrochet(string nom, Transform parent, Vector3 position, Quaternion rotation, float longueur, Material mat)
    {
        GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        piece.name = nom;
        Object.DestroyImmediate(piece.GetComponent<Collider>());
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = position;
        piece.transform.localRotation = rotation;
        piece.transform.localScale = new Vector3(0.015f, longueur * 0.5f, 0.015f);
        piece.GetComponent<Renderer>().sharedMaterial = mat;
        return piece;
    }

    static Material MateriauSimple(string chemin, Color couleur, float metallique, float lisse)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m != null) return m;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        m = new Material(lit);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", couleur);
        if (m.HasProperty("_Color")) m.SetColor("_Color", couleur);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallique);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", lisse);
        AssetDatabase.CreateAsset(m, chemin);
        return m;
    }

    // ---------- 17. Profondeurs, décor, groupes et animations ----------
    // 4 niveaux de profondeur, en PART de la hauteur d'eau (s'adapte si l'eau devient plus profonde) :
    //   Surface   2 – 15 %   Milieu  12 – 35 %   Fond  35 – 70 %   Gros poissons (abysses)  40 – 80 %
    // Ex. eau de 30 m : surface 0,6–4,5 m · milieu 3,6–10 m · fond 10–21 m · gros poissons 12–24 m.
    // La zone (ZoneNage, « Profondeur auto ») mesure le fond marin au début du jeu.
    // Valeurs en mètres gardées en secours (si une zone n'utilise pas la profondeur relative) :
    //   Surface  0,3 – 1,5 m : petits poissons, bancs (tropicaux, harengs…)
    //   Milieu   1,2 – 3 m   : poissons moyens (bar, morue, saumon…)
    //   Fond     2,5 – 4,5 m : poissons de fond (mérou, baudroie, plie, flétan…) et crustacés
    //   Abysses  4,5 – 7,5 m : GROS poissons de DÉCOR, non attrapables (requins, thons, espadon, baleine, dauphins, raie manta)

    const float ProfondeurZoneConseillee = 8f;

    enum Niveau { Surface, Milieu, Fond, Abysses }

    static Vector2 ProfondeurDuNiveau(Niveau n) => n switch
    {
        Niveau.Surface => new Vector2(0.3f, 1.5f),
        Niveau.Milieu => new Vector2(1.2f, 3f),
        Niveau.Fond => new Vector2(2.5f, 4.5f),
        _ => new Vector2(4.5f, 7.5f)
    };

    static Vector2 PartDuNiveau(Niveau n) => n switch
    {
        Niveau.Surface => new Vector2(0.02f, 0.15f),
        Niveau.Milieu => new Vector2(0.12f, 0.35f),
        Niveau.Fond => new Vector2(0.35f, 0.70f),
        _ => new Vector2(0.40f, 0.80f) // gros poissons : assez bas pour ne pas gêner la pêche, assez haut pour les voir en plongeant
    };

    static readonly System.Collections.Generic.Dictionary<string, Niveau> NiveauxProfondeur =
        new System.Collections.Generic.Dictionary<string, Niveau>
    {
        // Surface
        { "Fish1", Niveau.Surface }, { "Hareng", Niveau.Surface }, { "Maquereau", Niveau.Surface },
        { "PoissonClown", Niveau.Surface }, { "ClownArlequin", Niveau.Surface }, { "Demoiselle", Niveau.Surface },
        { "Guppy", Niveau.Surface }, { "Sergent", Niveau.Surface }, { "ChirurgienBleu", Niveau.Surface },
        { "Combattant", Niveau.Surface }, { "PoissonAnge", Niveau.Surface }, { "PoissonPapillon", Niveau.Surface },
        { "LabreArcEnCiel", Niveau.Surface }, { "PoissonCoffre", Niveau.Surface },
        // Milieu
        { "Fish2", Niveau.Milieu }, { "Fish2Dore", Niveau.Milieu }, { "Bar", Niveau.Milieu }, { "Morue", Niveau.Milieu },
        { "Saumon", Niveau.Milieu }, { "VivaneauRouge", Niveau.Milieu }, { "PerroquetVert", Niveau.Milieu },
        { "PerroquetRouge", Niveau.Milieu }, { "Seiche", Niveau.Milieu }, { "Discus", Niveau.Milieu },
        { "BalisteClown", Niveau.Milieu }, { "PoissonGlobe", Niveau.Milieu }, { "PoissonGlobeEpineux", Niveau.Milieu },
        { "Bonite", Niveau.Milieu },
        // Fond
        { "Fish3", Niveau.Fond }, { "Merou", Niveau.Fond }, { "Baudroie", Niveau.Fond }, { "Plie", Niveau.Fond },
        { "Fletan", Niveau.Fond }, { "PoissonChat", Niveau.Fond }, { "Crabe", Niveau.Fond }, { "CrabeRouge", Niveau.Fond },
        { "CrabeDesNeiges", Niveau.Fond }, { "Homard", Niveau.Fond }, { "Crevette", Niveau.Fond }, { "Pieuvre", Niveau.Fond },
        // Abysses (décor)
        { "Requin", Niveau.Abysses }, { "RequinBleu", Niveau.Abysses }, { "Espadon", Niveau.Abysses },
        { "ThonRouge", Niveau.Abysses }, { "ThonAlbacore", Niveau.Abysses }, { "Shark", Niveau.Abysses },
        { "Whale", Niveau.Abysses }, { "Dolphin", Niveau.Abysses }, { "Mantaray", Niveau.Abysses },
    };

    // Groupes particuliers (sinon : commun 3–6, peu commun 2–3, plus rare 1).
    static readonly System.Collections.Generic.Dictionary<string, Vector2Int> GroupesSpeciaux =
        new System.Collections.Generic.Dictionary<string, Vector2Int>
    {
        { "Hareng", new Vector2Int(5, 8) }, { "Maquereau", new Vector2Int(4, 7) }, { "Demoiselle", new Vector2Int(5, 8) },
        { "Guppy", new Vector2Int(5, 8) }, { "Sergent", new Vector2Int(4, 6) }, { "Crevette", new Vector2Int(4, 7) },
        { "ThonRouge", new Vector2Int(3, 5) }, { "ThonAlbacore", new Vector2Int(3, 5) }, { "Dolphin", new Vector2Int(2, 4) },
        { "Whale", new Vector2Int(1, 1) }, { "Mantaray", new Vector2Int(1, 2) },
    };

    [MenuItem("Outils/Nabil/17. Profondeurs, gros poissons de décor, groupes et animations")]
    static void AppliquerProfondeursEtDecor()
    {
        var rapportAnim = new System.Collections.Generic.List<string>();
        var parNiveau = new System.Collections.Generic.Dictionary<Niveau, System.Collections.Generic.List<string>>();
        var inconnues = new System.Collections.Generic.List<string>();

        foreach (string guid in AssetDatabase.FindAssets("t:EspecePoisson", new[] { DossierEspeces }))
        {
            string chemin = AssetDatabase.GUIDToAssetPath(guid);
            EspecePoisson e = AssetDatabase.LoadAssetAtPath<EspecePoisson>(chemin);
            if (e == null) continue;
            string nom = System.IO.Path.GetFileNameWithoutExtension(chemin).Replace("Espece_", "");

            if (!NiveauxProfondeur.TryGetValue(nom, out Niveau niveau)) { niveau = Niveau.Milieu; inconnues.Add(nom); }
            e.profondeur = ProfondeurDuNiveau(niveau);
            e.profondeurRelative = PartDuNiveau(niveau);

            // Les gros poissons des abysses : décor seulement.
            bool decor = niveau == Niveau.Abysses;
            e.attrapable = !decor;
            if (decor) { e.appetit = 0f; e.peutEtreRare = false; e.peutSauter = false; e.frequence = 0.15f; }

            // Combien de copies apparaissent ensemble.
            Vector2Int groupe;
            if (!GroupesSpeciaux.TryGetValue(nom, out groupe))
                groupe = e.rarete == EspecePoisson.Rarete.Commun ? new Vector2Int(3, 6)
                       : e.rarete == EspecePoisson.Rarete.PeuCommun ? new Vector2Int(2, 3)
                       : new Vector2Int(1, 1);
            if (e.prefab != null && e.prefab.GetComponent<CrustaceComportement>() != null)
                groupe = new Vector2Int(Mathf.Min(groupe.x, 2), Mathf.Min(groupe.y, 3)); // crustacés : petits groupes
            e.groupe = groupe;
            if (groupe.y >= 3 && e.prefab != null && e.prefab.GetComponent<PoissonComportement>() != null) e.enBanc = true;

            EditorUtility.SetDirty(e);
            if (!parNiveau.ContainsKey(niveau)) parNiveau[niveau] = new System.Collections.Generic.List<string>();
            parNiveau[niveau].Add(e.nomAffiche + (decor ? " (décor)" : ""));

            // Animation : vraie animation ? sinon nage par le code (squelette) ou ondulation.
            if (e.prefab != null) rapportAnim.Add(ReparerAnimation(e.prefab.gameObject, e.nomAffiche));
        }
        AssetDatabase.SaveAssets();

        // Dans une scène de test : zone assez profonde et plus de poissons.
        var scene = EditorSceneManager.GetActiveScene();
        bool sceneDeTest = !scene.path.StartsWith("Assets/_Projet/Scenes");
        string zoneInfo = "";
        if (sceneDeTest && !EditorApplication.isPlaying)
        {
            ZoneNage zone = Object.FindFirstObjectByType<ZoneNage>();
            GenerateurPoissons gen = Object.FindFirstObjectByType<GenerateurPoissons>();
            if (zone != null && zone.taille.y < ProfondeurZoneConseillee)
            {
                Undo.RecordObject(zone, "Zone plus profonde");
                Undo.RecordObject(zone.transform, "Zone plus profonde");
                float surface = zone.SurfaceY;
                zone.taille.y = ProfondeurZoneConseillee;
                zone.transform.position = new Vector3(zone.transform.position.x, surface - ProfondeurZoneConseillee * 0.5f, zone.transform.position.z);
                zoneInfo += $"Zone : {ProfondeurZoneConseillee} m de profondeur. ";
            }
            if (gen != null)
            {
                SerializedObject sg = new SerializedObject(gen);
                SerializedProperty max = sg.FindProperty("maxPoissons");
                if (max.intValue < 45) { max.intValue = 45; zoneInfo += "Max poissons : 45. "; }

                // Ajoute les gros poissons de décor au générateur (s'ils n'y sont pas).
                SerializedProperty liste = sg.FindProperty("especes");
                int ajoutes = 0;
                foreach (var kv in NiveauxProfondeur.Where(kv => kv.Value == Niveau.Abysses))
                {
                    EspecePoisson d = AssetDatabase.LoadAssetAtPath<EspecePoisson>($"{DossierEspeces}/Espece_{kv.Key}.asset");
                    if (d == null || d.prefab == null) continue;
                    bool present = false;
                    for (int i = 0; i < liste.arraySize; i++)
                        if (liste.GetArrayElementAtIndex(i).objectReferenceValue == d) present = true;
                    if (present) continue;
                    liste.arraySize++;
                    liste.GetArrayElementAtIndex(liste.arraySize - 1).objectReferenceValue = d;
                    ajoutes++;
                }
                if (ajoutes > 0) zoneInfo += $"{ajoutes} gros poissons de décor ajoutés au générateur. ";
                sg.ApplyModifiedProperties();
            }
            if (zoneInfo.Length > 0) EditorSceneManager.MarkSceneDirty(scene);
        }

        string resume = string.Join("\n", parNiveau.OrderBy(kv => kv.Key)
            .Select(kv => $"{kv.Key} ({PartDuNiveau(kv.Key).x * 100:0}–{PartDuNiveau(kv.Key).y * 100:0} % de la hauteur d'eau) : {kv.Value.Count} espèces"));
        Debug.Log("[Profondeurs]\n" + string.Join("\n", parNiveau.OrderBy(kv => kv.Key)
            .Select(kv => $"{kv.Key} : {string.Join(", ", kv.Value)}")));
        Debug.Log("[Animations]\n" + string.Join("\n", rapportAnim));

        string message = resume + "\n\nLes gros poissons (abysses) sont du décor : ils nagent mais ne s'attrapent pas.\n" + zoneInfo +
                         "\nPour 01_Bateau (Aaron) : rien à changer pour la profondeur (la zone mesure le fond marin toute seule au début du jeu). Max Poissons ≈ 45." +
                         "\n\nDétail des animations : voir la Console.";
        if (inconnues.Count > 0) message += $"\n\nPas dans la liste (mis au milieu) : {string.Join(", ", inconnues)}";
        EditorUtility.DisplayDialog("Profondeurs et décor", message, "OK");
    }

    // Fait boucler les animations (réglage d'import du modèle). Retourne le nombre de fichiers changés.
    static int FaireBoucler(IEnumerable<AnimationClip> clips)
    {
        int changes = 0;
        var modeles = new HashSet<string>();
        foreach (AnimationClip clip in clips.Distinct())
        {
            if (clip == null) continue;
            string p = AssetDatabase.GetAssetPath(clip);
            if (AssetImporter.GetAtPath(p) is ModelImporter mi)
            {
                if (!modeles.Add(p)) continue;
                ModelImporterClipAnimation[] liste = mi.clipAnimations;
                bool vide = liste == null || liste.Length == 0;
                if (vide) liste = mi.defaultClipAnimations;
                bool change = vide;
                foreach (ModelImporterClipAnimation ca in liste)
                    if (!ca.loopTime) { ca.loopTime = true; change = true; }
                if (!change || liste.Length == 0) continue;
                mi.clipAnimations = liste;
                mi.SaveAndReimport();
                changes++;
            }
            else
            {
                AnimationClipSettings reglages = AnimationUtility.GetAnimationClipSettings(clip);
                if (reglages.loopTime) continue;
                reglages.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, reglages);
                EditorUtility.SetDirty(clip);
                changes++;
            }
        }
        if (changes > 0) AssetDatabase.SaveAssets();
        return changes;
    }

    // Vérifie l'animation d'un prefab et la répare si besoin. Retourne une ligne pour le rapport.
    static string ReparerAnimation(GameObject prefab, string nom)
    {
        string chemin = AssetDatabase.GetAssetPath(prefab);
        Animator a = prefab.GetComponentInChildren<Animator>(true);
        AnimationClip[] clips = a != null && a.runtimeAnimatorController != null ? a.runtimeAnimatorController.animationClips : new AnimationClip[0];
        bool crustace = prefab.GetComponent<CrustaceComportement>() != null;

        if (clips.Length > 0)
        {
            // Beaucoup de modèles (pack KOFT) importaient la nage SANS boucle : elle jouait une seule fois
            // (1 seconde), puis le poisson glissait figé. On la fait boucler.
            int boucles = FaireBoucler(clips);
            using (var edition = new PrefabUtility.EditPrefabContentsScope(chemin))
            {
                PoissonComportement pc = edition.prefabContentsRoot.GetComponent<PoissonComportement>();
                if (pc != null)
                {
                    SerializedObject sc = new SerializedObject(pc);
                    // Le corps nage déjà avec l'animation : on garde seulement un petit balancement.
                    if (sc.FindProperty("angleOndulation").floatValue > 3f) sc.FindProperty("angleOndulation").floatValue = 3f;
                    if (sc.FindProperty("animateur").objectReferenceValue == null)
                        sc.FindProperty("animateur").objectReferenceValue = edition.prefabContentsRoot.GetComponentInChildren<Animator>(true);
                    sc.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            string noms = string.Join(", ", clips.Select(c => c.name).Distinct());
            return boucles > 0 ? $"RÉPARÉ  {nom} : l'animation « {noms} » ne jouait qu'une fois → elle boucle maintenant"
                               : $"OK  {nom} : animation « {noms} » (en boucle)";
        }
        if (crustace)
            return $"OK  {nom} : marche au fond (petits pas par le code)";

        int os = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(r => r.bones).Where(b => b != null).Distinct().Count();
        using (var edition = new PrefabUtility.EditPrefabContentsScope(chemin))
        {
            GameObject r = edition.prefabContentsRoot;
            PoissonComportement pc = r.GetComponent<PoissonComportement>();
            if (os >= 2)
            {
                NageProcedurale np = r.GetComponent<NageProcedurale>() ?? r.AddComponent<NageProcedurale>();
                // Pieuvre et seiche : les tentacules s'ouvrent et se ferment au lieu d'onduler comme un poisson.
                bool tentacules = nom.IndexOf("ieuvre", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  nom.IndexOf("eiche", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  nom.IndexOf("ctopus", System.StringComparison.OrdinalIgnoreCase) >= 0;
                SerializedObject sn = new SerializedObject(np);
                sn.FindProperty("style").enumValueIndex = tentacules ? 1 : 0;
                sn.ApplyModifiedPropertiesWithoutUndo();
                if (pc != null)
                {
                    SerializedObject sc = new SerializedObject(pc);
                    sc.FindProperty("angleOndulation").floatValue = 4f; // un peu de balancement en plus du corps qui ondule
                    sc.ApplyModifiedPropertiesWithoutUndo();
                }
                return $"RÉPARÉ  {nom} : pas d'animation → {(tentacules ? "tentacules" : "nage")} par le code ({os} os)";
            }
            if (pc != null)
            {
                SerializedObject sc = new SerializedObject(pc);
                if (sc.FindProperty("angleOndulation").floatValue < 12f) sc.FindProperty("angleOndulation").floatValue = 14f;
                sc.FindProperty("frequenceOndulation").floatValue = 3f;
                sc.ApplyModifiedPropertiesWithoutUndo();
            }
            return $"ATTENTION  {nom} : ni animation ni squelette → simple ondulation (modèle à changer si possible)";
        }
    }

    // ---------- 11. Panneau de tutoriel ----------

    const string DossierInterface = "Assets/_Projet/Prefabs/Interface";

    [MenuItem("Outils/Nabil/11. Créer le panneau de tutoriel")]
    static void CreerPanneauTutoriel()
    {
        CreerDossier(DossierInterface);
        string cheminPrefab = $"{DossierInterface}/PanneauTutoriel.prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(cheminPrefab);

        if (prefab == null || EditorUtility.DisplayDialog("Panneau de tutoriel",
                "Le prefab existe déjà. Le recréer (tes changements dessus seront perdus) ?", "Recréer", "Garder"))
            prefab = ConstruirePanneau(cheminPrefab);

        // Placement dans une scène de test (jamais dans les scènes d'Aaron).
        var scene = EditorSceneManager.GetActiveScene();
        bool sceneDeTest = !scene.path.StartsWith("Assets/_Projet/Scenes");
        if (sceneDeTest && EditorUtility.DisplayDialog("Panneau de tutoriel",
                $"Prefab prêt : {cheminPrefab}\n\nLe placer devant la caméra dans cette scène ?", "Oui", "Non"))
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 avant = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                if (avant.sqrMagnitude < 0.01f) avant = Vector3.forward;
                Vector3 pied = cam.transform.position + avant * 1.8f;
                pied.y = cam.transform.position.y - 1.6f; // à peu près le sol sous la caméra
                instance.transform.position = pied;
                instance.transform.rotation = Quaternion.LookRotation(avant, Vector3.up); // face lisible vers le joueur
            }
            Selection.activeGameObject = instance;
            if (!EditorApplication.isPlaying)
            {
                Undo.RegisterCreatedObjectUndo(instance, "Panneau de tutoriel");
                EditorSceneManager.MarkSceneDirty(scene);
            }
        }
        else
        {
            EditorUtility.DisplayDialog("Panneau de tutoriel",
                $"Prefab prêt : {cheminPrefab}\nGlisse-le dans la scène (Aaron pour 01_Bateau), la flèche bleue tournée à l'opposé du joueur.", "OK");
        }
    }

    // ---------- 12. Placer le panneau devant le joueur ----------

    [MenuItem("Outils/Nabil/12. Placer le panneau de tutoriel devant le joueur")]
    static void PlacerPanneauDevantJoueur()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            EditorUtility.DisplayDialog("Panneau de tutoriel", "Aucune caméra principale (Main Camera) dans la scène.", "OK");
            return;
        }

        // Le panneau déjà dans la scène, sinon on le crée depuis le prefab.
        PanneauTutoriel existant = Object.FindFirstObjectByType<PanneauTutoriel>();
        GameObject panneau = existant != null ? existant.gameObject : null;
        bool cree = false;
        if (panneau == null)
        {
            cree = true;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{DossierInterface}/PanneauTutoriel.prefab");
            if (prefab == null)
            {
                EditorUtility.DisplayDialog("Panneau de tutoriel", "Lance d'abord le menu 11 (création du prefab).", "OK");
                return;
            }
            panneau = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        }

        // 1,6 m devant le joueur, posé sur le sol (le pont) sous ce point.
        Vector3 avant = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
        if (avant.sqrMagnitude < 0.01f) avant = Vector3.forward;
        Vector3 point = cam.transform.position + avant * 1.6f;
        float sol = cam.transform.position.y - 1.6f;
        foreach (RaycastHit hit in Physics.RaycastAll(point + Vector3.up * 0.5f, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore)
                     .OrderBy(h => h.distance))
        {
            if (hit.collider.transform.IsChildOf(panneau.transform)) continue;
            sol = hit.point.y;
            break;
        }
        point.y = sol;

        Undo.RecordObject(panneau.transform, "Placer le panneau");
        panneau.transform.SetPositionAndRotation(point, Quaternion.LookRotation(avant, Vector3.up)); // texte tourné vers le joueur
        Selection.activeGameObject = panneau;

        if (!EditorApplication.isPlaying)
        {
            if (cree) Undo.RegisterCreatedObjectUndo(panneau, "Panneau de tutoriel");
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }
        Debug.Log("[Tutoriel] Panneau placé devant le joueur." +
                  (EditorApplication.isPlaying ? " (En Play : il disparaît quand tu arrêtes le jeu.)" : ""));
    }

    static GameObject ConstruirePanneau(string chemin)
    {
        // Matériau bois pour le poteau et la planche
        string cheminBois = $"{DossierInterface}/Mat_PanneauBois.mat";
        Material bois = AssetDatabase.LoadAssetAtPath<Material>(cheminBois);
        if (bois == null)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            bois = new Material(lit);
            Color brun = new Color(0.42f, 0.28f, 0.16f);
            if (bois.HasProperty("_BaseColor")) bois.SetColor("_BaseColor", brun);
            if (bois.HasProperty("_Color")) bois.SetColor("_Color", brun);
            AssetDatabase.CreateAsset(bois, cheminBois);
        }

        GameObject racine = new GameObject("PanneauTutoriel");

        // Poteau et planche (sans collider : purement visuel)
        GameObject poteau = CubeDecor("Poteau", racine.transform, new Vector3(0f, 0.6f, 0.03f), new Vector3(0.08f, 1.2f, 0.08f), bois);
        GameObject planche = CubeDecor("Planche", racine.transform, new Vector3(0f, 1.45f, 0.03f), new Vector3(0.9f, 0.6f, 0.04f), bois);

        // Canvas monde : 860 x 560 px = 0,86 x 0,56 m, juste devant la planche (côté -Z = côté lisible)
        GameObject goCanvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
        goCanvas.transform.SetParent(racine.transform, false);
        RectTransform rc = goCanvas.GetComponent<RectTransform>();
        rc.sizeDelta = new Vector2(860f, 560f);
        rc.localPosition = new Vector3(0f, 1.45f, 0f);
        rc.localScale = Vector3.one * 0.001f;
        goCanvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        goCanvas.GetComponent<UnityEngine.UI.CanvasScaler>().dynamicPixelsPerUnit = 4f;
        goCanvas.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();

        Sprite sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        UnityEngine.UI.Image fond = ImageUI("Fond", goCanvas.transform, new Color(0.1f, 0.08f, 0.06f, 0.95f), sprite);
        fond.type = UnityEngine.UI.Image.Type.Sliced; // coins nets (sinon l'image est étirée et floue)
        Etirer(fond.rectTransform, 0f, 0f, 1f, 1f, 16f);

        TMPro.TextMeshProUGUI titre = TexteUI("TitrePanneau", goCanvas.transform, "BIENVENUE À BORD", 34, TMPro.FontStyles.Bold,
            TMPro.TextAlignmentOptions.Left, new Color(1f, 0.85f, 0.5f));
        Placer(titre.rectTransform, 0f, 0.86f, 0.75f, 0.97f, 40f);

        TMPro.TextMeshProUGUI compteur = TexteUI("Compteur", goCanvas.transform, "1 / 7", 30, TMPro.FontStyles.Bold,
            TMPro.TextAlignmentOptions.Right, new Color(1f, 0.85f, 0.5f));
        Placer(compteur.rectTransform, 0.75f, 0.86f, 1f, 0.97f, 40f);

        TMPro.TextMeshProUGUI titreEtape = TexteUI("TitreEtape", goCanvas.transform, "Bienvenue, pêcheur !", 50, TMPro.FontStyles.Bold,
            TMPro.TextAlignmentOptions.Left, Color.white);
        Placer(titreEtape.rectTransform, 0f, 0.72f, 1f, 0.86f, 40f);

        TMPro.TextMeshProUGUI texte = TexteUI("TexteEtape", goCanvas.transform, "…", 30, TMPro.FontStyles.Normal,
            TMPro.TextAlignmentOptions.TopLeft, new Color(0.92f, 0.92f, 0.92f));
        Placer(texte.rectTransform, 0f, 0.30f, 1f, 0.72f, 40f);
        texte.enableAutoSizing = true;
        texte.fontSizeMin = 20f;
        texte.fontSizeMax = 30f;

        TMPro.TextMeshProUGUI astuce = TexteUI("Astuce", goCanvas.transform, "", 28, TMPro.FontStyles.Italic,
            TMPro.TextAlignmentOptions.TopLeft, new Color(1f, 0.65f, 0.2f));
        Placer(astuce.rectTransform, 0f, 0.22f, 1f, 0.30f, 40f);
        astuce.fontSize = 24;

        UnityEngine.UI.Image fondBarre = ImageUI("FondBarre", goCanvas.transform, new Color(1f, 1f, 1f, 0.15f), sprite);
        Placer(fondBarre.rectTransform, 0f, 0.17f, 1f, 0.20f, 40f);
        UnityEngine.UI.Image barre = ImageUI("Barre", fondBarre.transform, new Color(0.35f, 0.85f, 0.4f), sprite);
        Etirer(barre.rectTransform, 0f, 0f, 1f, 1f, 0f);
        barre.type = UnityEngine.UI.Image.Type.Filled;
        barre.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
        barre.fillAmount = 0f;

        UnityEngine.UI.Button precedent = BoutonUI("BoutonPrecedent", goCanvas.transform, "Précédent", sprite);
        Placer(precedent.GetComponent<RectTransform>(), 0.04f, 0.03f, 0.25f, 0.14f, 0f);
        UnityEngine.UI.Button suivant = BoutonUI("BoutonSuivant", goCanvas.transform, "Suivant", sprite);
        suivant.GetComponent<UnityEngine.UI.Image>().color = new Color(0.3f, 0.65f, 0.35f);
        Placer(suivant.GetComponent<RectTransform>(), 0.27f, 0.03f, 0.48f, 0.14f, 0f);
        UnityEngine.UI.Button passer = BoutonUI("BoutonPasser", goCanvas.transform, "Passer", sprite);
        Placer(passer.GetComponent<RectTransform>(), 0.52f, 0.03f, 0.73f, 0.14f, 0f);
        UnityEngine.UI.Button recommencer = BoutonUI("BoutonRecommencer", goCanvas.transform, "Recommencer", sprite);
        Placer(recommencer.GetComponent<RectTransform>(), 0.75f, 0.03f, 0.96f, 0.14f, 0f);

        // Script et références
        PanneauTutoriel panneau = racine.AddComponent<PanneauTutoriel>();
        SerializedObject so = new SerializedObject(panneau);
        so.FindProperty("titrePanneau").objectReferenceValue = titre;
        so.FindProperty("compteur").objectReferenceValue = compteur;
        so.FindProperty("titreEtape").objectReferenceValue = titreEtape;
        so.FindProperty("texteEtape").objectReferenceValue = texte;
        so.FindProperty("astuce").objectReferenceValue = astuce;
        so.FindProperty("barreProgression").objectReferenceValue = barre;
        so.FindProperty("boutonPrecedent").objectReferenceValue = precedent;
        so.FindProperty("boutonSuivant").objectReferenceValue = suivant;
        so.FindProperty("boutonPasser").objectReferenceValue = passer;
        so.FindProperty("boutonRecommencer").objectReferenceValue = recommencer;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(racine, chemin);
        Object.DestroyImmediate(racine);
        AssetDatabase.SaveAssets();
        return prefab;
    }

    static GameObject CubeDecor(string nom, Transform parent, Vector3 position, Vector3 taille, Material mat)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = nom;
        Object.DestroyImmediate(cube.GetComponent<Collider>());
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = position;
        cube.transform.localScale = taille;
        cube.GetComponent<Renderer>().sharedMaterial = mat;
        return cube;
    }

    static UnityEngine.UI.Image ImageUI(string nom, Transform parent, Color couleur, Sprite sprite)
    {
        GameObject go = new GameObject(nom, typeof(RectTransform), typeof(UnityEngine.UI.Image));
        go.transform.SetParent(parent, false);
        UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
        img.sprite = sprite;
        img.color = couleur;
        img.raycastTarget = false;
        return img;
    }

    static TMPro.TextMeshProUGUI TexteUI(string nom, Transform parent, string texte, float taille, TMPro.FontStyles style,
        TMPro.TextAlignmentOptions alignement, Color couleur)
    {
        GameObject go = new GameObject(nom, typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TMPro.TextMeshProUGUI t = go.GetComponent<TMPro.TextMeshProUGUI>();
        t.text = texte;
        t.fontSize = taille;
        t.fontStyle = style;
        t.alignment = alignement;
        t.color = couleur;
        t.textWrappingMode = TMPro.TextWrappingModes.Normal;
        t.raycastTarget = false;
        return t;
    }

    static UnityEngine.UI.Button BoutonUI(string nom, Transform parent, string libelle, Sprite sprite)
    {
        UnityEngine.UI.Image img = ImageUI(nom, parent, new Color(0.25f, 0.45f, 0.65f), sprite);
        img.raycastTarget = true;
        img.type = UnityEngine.UI.Image.Type.Sliced;
        UnityEngine.UI.Button b = img.gameObject.AddComponent<UnityEngine.UI.Button>();
        b.targetGraphic = img;
        TMPro.TextMeshProUGUI t = TexteUI("Texte", img.transform, libelle, 28, TMPro.FontStyles.Bold,
            TMPro.TextAlignmentOptions.Center, Color.white);
        t.textWrappingMode = TMPro.TextWrappingModes.NoWrap; // « Recommencer » sur une seule ligne
        t.enableAutoSizing = true;
        t.fontSizeMin = 16f;
        t.fontSizeMax = 28f;
        Etirer(t.rectTransform, 0f, 0f, 1f, 1f, 0f);
        return b;
    }

    // Ancres en fractions du parent + marge horizontale (px)
    static void Placer(RectTransform r, float xMin, float yMin, float xMax, float yMax, float margeX)
    {
        r.anchorMin = new Vector2(xMin, yMin);
        r.anchorMax = new Vector2(xMax, yMax);
        r.offsetMin = new Vector2(margeX, 0f);
        r.offsetMax = new Vector2(-margeX, 0f);
    }

    static void Etirer(RectTransform r, float xMin, float yMin, float xMax, float yMax, float marge)
    {
        r.anchorMin = new Vector2(xMin, yMin);
        r.anchorMax = new Vector2(xMax, yMax);
        r.offsetMin = new Vector2(marge, marge);
        r.offsetMax = new Vector2(-marge, -marge);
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
