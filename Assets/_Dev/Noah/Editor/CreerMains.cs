using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Menus Outils → Noah pour les mains virtuelles :
/// - « Ajouter les mains virtuelles » : dans le XR Origin de la scène ouverte, cache le modèle des manettes,
///   ajoute une main 3D (modèles du sample XR Hands) sous chaque manette, puis enregistre le rig comme prefab
///   « _Projet/Prefabs/Joueur/XR Origin Mains ». Relancer le menu remplace les mains.
/// - « Afficher les mains sur l'objet sélectionné » : aperçu de la main droite qui tient l'objet (PoseMain).
/// </summary>
public static class CreerMains
{
    const string CheminPrefab = "Assets/_Projet/Prefabs/Joueur/XR Origin Mains.prefab";
    const string NomApercu = "__ApercuMain";

    // =====================================================================
    // Mains dans le XR Origin
    // =====================================================================

    [MenuItem("Outils/Noah/Ajouter les mains virtuelles")]
    static void Ajouter()
    {
        var scene = EditorSceneManager.GetActiveScene();
        var tous = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        var manetteGauche = tous.FirstOrDefault(t => t.name == "Left Controller");
        var manetteDroite = tous.FirstOrDefault(t => t.name == "Right Controller");
        if (manetteGauche == null || manetteDroite == null)
        {
            Debug.LogError("« Left Controller » ou « Right Controller » introuvable : la scène doit contenir le XR Origin (XR Rig).");
            return;
        }
        if (Materiaux() == null || ModeleMain(MainVirtuelle.Cote.Gauche) == null || ModeleMain(MainVirtuelle.Cote.Droite) == null)
        {
            Debug.LogError("Modèles ou matériaux de main introuvables : il faut les samples « XR Hands → HandVisualizer » et « XRI → Hands Interaction Demo ».");
            return;
        }

        Installer(manetteGauche, "MainGauche", MainVirtuelle.Cote.Gauche);
        Installer(manetteDroite, "MainDroite", MainVirtuelle.Cote.Droite);

        // Enregistre tout le rig comme prefab réutilisable par l'équipe.
        if (!AssetDatabase.IsValidFolder("Assets/_Projet/Prefabs/Joueur"))
            AssetDatabase.CreateFolder("Assets/_Projet/Prefabs", "Joueur");
        PrefabUtility.SaveAsPrefabAssetAndConnect(manetteDroite.root.gameObject, CheminPrefab, InteractionMode.UserAction);

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = manetteDroite.Find("MainDroite").gameObject;
        Debug.Log($"Mains ajoutées. Prefab du rig : {CheminPrefab}");
    }

    static void Installer(Transform manette, string nom, MainVirtuelle.Cote cote)
    {
        // Cache le modèle de la manette (« Left/Right Controller Visual » dans le rig XRI).
        foreach (Transform enfant in manette)
            if (enfant.name.Contains("Controller Visual") || enfant.name.StartsWith("XR Controller"))
            {
                Undo.RecordObject(enfant.gameObject, "Cacher manette");
                enfant.gameObject.SetActive(false);
            }

        var ancienne = manette.Find(nom);
        if (ancienne != null) Undo.DestroyObjectImmediate(ancienne.gameObject);

        var main = new GameObject(nom);
        Undo.RegisterCreatedObjectUndo(main, "Ajouter main");
        main.transform.SetParent(manette, false);

        var modele = InstancierMain(cote, main.transform);
        MainVirtuelle.PoseParDefaut(cote, out var position, out var rotation);

        var script = main.AddComponent<MainVirtuelle>();
        script.cote = cote;
        script.modele = modele.transform;
        script.decalagePosition = position;
        script.decalageRotation = rotation.eulerAngles;
        script.Recaler(); // place la main tout de suite pour la voir dans l'éditeur
    }

    // =====================================================================
    // Aperçu des poses dans l'éditeur
    // =====================================================================

    [MenuItem("Outils/Noah/Afficher les mains sur l'objet sélectionné")]
    static void Apercu()
    {
        var objet = Selection.activeGameObject;
        if (objet == null)
        {
            Debug.LogWarning("Sélectionne d'abord un objet qui a un PoseMain (canne, arc, flèche…).");
            return;
        }

        // Deuxième clic : on enlève l'aperçu.
        var anciens = objet.GetComponentsInChildren<Transform>(true).Where(t => t.name == NomApercu).ToArray();
        if (anciens.Length > 0)
        {
            foreach (var a in anciens) Object.DestroyImmediate(a.gameObject);
            return;
        }

        var poses = objet.GetComponentsInChildren<PoseMain>(true);
        if (poses.Length == 0)
        {
            Debug.LogWarning($"{objet.name} n'a pas de PoseMain.");
            return;
        }

        // Main droite posée sur le point de prise de chaque objet attrapable.
        const MainVirtuelle.Cote cote = MainVirtuelle.Cote.Droite;
        var pliages = new float[5];
        foreach (var pose in poses)
        {
            var grab = pose.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grab == null) continue; // ex. manivelle : la main reste sur la manette
            var prise = grab.attachTransform != null ? grab.attachTransform : grab.transform;

            var modele = InstancierMain(cote, prise);
            modele.name = NomApercu;
            foreach (var t in modele.GetComponentsInChildren<Transform>(true))
                t.gameObject.hideFlags = HideFlags.DontSave; // jamais enregistré dans la scène ou le prefab

            // Même repère de paume que MainVirtuelle, puis on l'aligne sur le point de prise.
            var paume = MainVirtuelle.TrouverOs(modele.transform, cote, "Palm");
            var repere = new GameObject("PriseMain").transform;
            repere.gameObject.hideFlags = HideFlags.DontSave;
            repere.SetParent(paume, false);
            repere.localPosition = MainVirtuelle.CentrePrise;
            repere.localRotation = MainVirtuelle.RotationPrise(cote, false);
            MainVirtuelle.Caler(modele.transform, repere, prise.position, prise.rotation);

            pose.Pliages(0f, pliages);
            MainVirtuelle.PlierModele(modele.transform, cote, pliages, new Vector3(70f, 90f, 60f), new Vector3(20f, 35f, 45f));
        }
        Debug.Log("Aperçu de la main droite affiché. Reclique le menu pour l'enlever.");
    }

    // =====================================================================
    // Outils
    // =====================================================================

    static GameObject InstancierMain(MainVirtuelle.Cote cote, Transform parent)
    {
        var modele = (GameObject)PrefabUtility.InstantiatePrefab(ModeleMain(cote), parent);
        modele.name = "Modele";
        foreach (var r in modele.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            r.sharedMaterials = Materiaux();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.updateWhenOffscreen = true; // les doigts bougent : évite que la main disparaisse
        }
        return modele;
    }

    static GameObject ModeleMain(MainVirtuelle.Cote cote)
    {
        string nom = cote == MainVirtuelle.Cote.Gauche ? "LeftHand" : "RightHand";
        var go = Trouver<GameObject>(nom, "HandVisualizer/Models");
        if (go != null) return go;

        string direct = $"Assets/Samples/XR Hands/1.8.1/HandVisualizer/Models/{nom}.fbx";
        return AssetDatabase.LoadAssetAtPath<GameObject>(direct);
    }

    /// Matériaux des mains (Hands Interaction Demo si présent, sinon XR Hands HandVisualizer ou URP Lit).
    static Material[] Materiaux()
    {
        var depth = Trouver<Material>("DepthOnly", "Hands Interaction Demo");
        var medium = Trouver<Material>("Unity_Hand_Medium", "Hands Interaction Demo");
        if (depth != null && medium != null)
            return new[] { depth, medium };

        var defaut = AssetDatabase.LoadAssetAtPath<Material>("Assets/Samples/XR Hands/1.8.1/HandVisualizer/Materials/HandsDefaultMaterial.mat");
        if (defaut != null)
            return new[] { defaut };

        string cheminMat = "Assets/_Projet/Materials/MainJoueur.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(cheminMat);
        if (mat == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Projet/Materials"))
                AssetDatabase.CreateFolder("Assets/_Projet", "Materials");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            mat = new Material(shader != null ? shader : Shader.Find("Standard"));
            mat.color = new Color(0.85f, 0.72f, 0.62f);
            AssetDatabase.CreateAsset(mat, cheminMat);
        }
        return new[] { mat };
    }

    /// Trouve un asset par son nom exact dans un dossier dont le chemin contient « dossier ».
    static T Trouver<T>(string nom, string dossier) where T : Object
    {
        string type = typeof(T) == typeof(GameObject) ? "GameObject" : typeof(T).Name;
        string chemin = AssetDatabase.FindAssets($"{nom} t:{type}")
            .Select(AssetDatabase.GUIDToAssetPath)
            .FirstOrDefault(c => c.Contains(dossier) && System.IO.Path.GetFileNameWithoutExtension(c) == nom);
        return chemin == null ? null : AssetDatabase.LoadAssetAtPath<T>(chemin);
    }
}
