using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>
/// Inventaire de l'intégration de 01_Bateau, sans rien modifier ni enregistrer.
/// - Menu Outils → Noah → Vérifier l'intégration de 01_Bateau
/// - Ligne de commande : Unity -batchmode -projectPath . -executeMethod VerifierIntegrationBateau.LancerCLI -verifSortie dossier
/// Répond à : chaque système de l'équipe est-il dans la scène ? Vient-il du prefab à jour (lié, pas une copie) ?
/// Des overrides de la scène masquent-ils les mises à jour du prefab ? Reste-t-il des objets de test ?
/// </summary>
public static class VerifierIntegrationBateau
{
    const string SceneBateau = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string DossierScripts = "Assets/_Projet/Scripts/";
    static string rapport;
    static int echecs, avertissements;

    // Système attendu : type, nombre minimum, responsable, remarque.
    struct Attendu
    {
        public string type, qui, note; public int min;
        public Attendu(string type, int min, string qui, string note = "") { this.type = type; this.min = min; this.qui = qui; this.note = note; }
    }

    static readonly Attendu[] Attendus =
    {
        new Attendu("XROrigin", 1, "Noah", "rig du joueur"),
        new Attendu("MainVirtuelle", 2, "Noah", "deux mains"),
        new Attendu("CanneAPeche", 1, "Noah"),
        new Attendu("LiaisonCannePoissons", 1, "Noah/Nabil", "canne branchée aux poissons"),
        new Attendu("Arc", 1, "Noah"),
        new Attendu("Fleche", 1, "Noah"),
        new Attendu("CrochetMain", 1, "Nabil"),
        new Attendu("Casier", 1, "Nabil", "pas encore de prefab (seulement un casier de test dans Nabil_Test)"),
        new Attendu("FlottementBateau", 1, "Aaron"),
        new Attendu("RepereTeleportation", 1, "Aaron"),
        new Attendu("RetourParEchelle", 1, "Aaron", "remontée par l'échelle"),
        new Attendu("ZoneDepotPoissons", 1, "Aaron/Nabil"),
        new Attendu("WaterVolume", 1, "Issa"),
        new Attendu("WaterWaves", 1, "Issa"),
        new Attendu("UnderwaterEffect", 1, "Issa"),
        new Attendu("NageJoueur", 1, "Issa"),
        new Attendu("BrasseJoueur", 1, "Issa"),
        new Attendu("ApneeJoueur", 1, "Issa"),
        new Attendu("RemousEau", 1, "Issa"),
        new Attendu("HorizonSuitEau", 1, "Issa", "jonction eau proche / horizon"),
        new Attendu("GenerateurPoissons", 1, "Nabil"),
        new Attendu("ZoneNage", 1, "Nabil"),
        new Attendu("CarnetPeche", 1, "Nabil"),
        new Attendu("SeauVente", 1, "Ayoube"),
        new Attendu("TableauPrix", 1, "Ayoube"),
        new Attendu("AffichageArgent", 1, "Ayoube", "affichage de l'argent / du quota"),
        new Attendu("PanneauTutoriel", 1, "Nabil/Aaron"),
        new Attendu("AmbianceSonore", 1, "Ayoube"),
        new Attendu("SonsInteractions", 1, "Ayoube"),
        new Attendu("NuagesDerivants", 1, "Ayoube", "prefab CielEtHorizon"),
    };

    // Ajoutés par le code au lancement : leur absence dans la scène est normale.
    static readonly Dictionary<string, string> AjoutesAuLancement = new Dictionary<string, string>
    {
        { "SonsCanne", "sur chaque CanneAPeche" }, { "SonsArc", "sur chaque Arc" }, { "ViseurArc", "par Arc" },
        { "ReinitialiserScene", "par le code (AfterSceneLoad)" }, { "TexteFlottant", "par le code" },
        { "Appat", "par LiaisonCannePoissons sur le flotteur" },
    };

    [MenuItem("Outils/Noah/Vérifier l'intégration de 01_Bateau")]
    static void Menu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Lancer(Path.GetFullPath("Logs/IntegrationBateau"));
        EditorUtility.RevealInFinder(rapport);
    }

    public static void LancerCLI()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-verifSortie");
        string dossier = i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.GetFullPath("Logs/IntegrationBateau");
        try { Lancer(dossier); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(3); }
        EditorApplication.Exit(echecs > 0 ? 2 : 0);
    }

    static void Lancer(string dossier)
    {
        Directory.CreateDirectory(dossier);
        rapport = Path.Combine(dossier, "integration.txt");
        echecs = avertissements = 0;
        File.WriteAllText(rapport, $"Intégration de {SceneBateau} — {DateTime.Now}\n");
        var scene = EditorSceneManager.OpenScene(SceneBateau, OpenSceneMode.Single);

        Systemes();
        ScriptsNonUtilises();
        Prefabs(scene);
        ReferencesVides();
        ObjetsDeTest(scene);
        CorrectifsDemo(scene);
        Projet();

        Ligne($"\nBILAN : {echecs} échec(s), {avertissements} avertissement(s).");
        Debug.Log($"[Intégration bateau] Rapport : {rapport}");
    }

    // ---------- Rapport ----------
    static void Ligne(string t) => File.AppendAllText(rapport, t + "\n");
    static void Titre(string t) => Ligne($"\n=== {t} ===");
    static void Ok(string t) => Ligne("  [OK]    " + t);
    static void Info(string t) => Ligne("  [INFO]  " + t);
    static void Avert(string t) { avertissements++; Ligne("  [AVERT] " + t); }
    static void Echec(string t) { echecs++; Ligne("  [ÉCHEC] " + t); }

    static string Chemin(Transform t) => t.parent == null ? t.name : Chemin(t.parent) + "/" + t.name;

    static Type TrouverType(string nom) => AppDomain.CurrentDomain.GetAssemblies()
        .Where(a => !a.IsDynamic)
        .SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
        .FirstOrDefault(t => t.Name == nom && typeof(Component).IsAssignableFrom(t));

    static Component[] Trouver(Type t) =>
        Object.FindObjectsByType(t, FindObjectsInactive.Include, FindObjectsSortMode.None).Cast<Component>().ToArray();

    // Où se trouve l'objet : prefab lié (et lequel) ou objet propre à la scène.
    static string Origine(Component c)
    {
        var racine = PrefabUtility.GetNearestPrefabInstanceRoot(c.gameObject);
        if (racine == null) return "objet de la scène (pas un prefab)";
        var source = PrefabUtility.GetCorrespondingObjectFromSource(racine);
        return "prefab " + (source != null ? AssetDatabase.GetAssetPath(source).Replace("Assets/_Projet/Prefabs/", "") : "MANQUANT");
    }

    // ---------- 1. Systèmes ----------
    static void Systemes()
    {
        Titre("1. Systèmes de l'équipe présents dans la scène");
        foreach (var a in Attendus)
        {
            var type = TrouverType(a.type);
            if (type == null) { Echec($"{a.type} ({a.qui}) : script introuvable dans le projet"); continue; }
            var trouves = Trouver(type);
            int actifs = trouves.Count(c => c.gameObject.activeInHierarchy && (!(c is Behaviour b) || b.enabled));
            string ou = string.Join(" ; ", trouves.Take(3).Select(c => $"« {Chemin(c.transform)} » [{Origine(c)}]"));
            string suite = (a.note != "" ? $" — {a.note}" : "") + (ou != "" ? $"\n            {ou}" : "");
            if (trouves.Length < a.min) Echec($"{a.type} ({a.qui}) : {trouves.Length}/{a.min}{suite}");
            else if (actifs < a.min) Avert($"{a.type} ({a.qui}) : présent mais désactivé ({actifs} actif(s) sur {trouves.Length}){suite}");
            else Ok($"{a.type} ({a.qui}) : {trouves.Length}{suite}");
        }
        foreach (var kv in AjoutesAuLancement) Info($"{kv.Key} : ajouté au lancement {kv.Value}");
    }

    // ---------- 2. Scripts du projet absents ----------
    static void ScriptsNonUtilises()
    {
        Titre("2. Composants de _Projet/Scripts absents de la scène (hors ajouts au lancement)");
        var connus = new HashSet<string>(Attendus.Select(a => a.type).Concat(AjoutesAuLancement.Keys));
        foreach (var guid in AssetDatabase.FindAssets("t:MonoScript", new[] { DossierScripts.TrimEnd('/') }))
        {
            string chemin = AssetDatabase.GUIDToAssetPath(guid);
            if (chemin.Contains("/Editor/")) continue;
            var classe = AssetDatabase.LoadAssetAtPath<MonoScript>(chemin)?.GetClass();
            if (classe == null || classe.IsAbstract || !typeof(MonoBehaviour).IsAssignableFrom(classe) || connus.Contains(classe.Name)) continue;
            int n = Trouver(classe).Length;
            if (n == 0) Info($"{classe.Name} ({chemin.Replace(DossierScripts, "")}) : absent (normal s'il est sur les poissons ou ajouté par un autre script)");
        }
    }

    // ---------- 3. Prefabs ----------
    static readonly string[] ProprietesBanales =
        { "m_LocalPosition", "m_LocalRotation", "m_LocalScale", "m_LocalEulerAnglesHint", "m_Name", "m_RootOrder", "m_AnchoredPosition", "m_SizeDelta", "m_AnchorMin", "m_AnchorMax", "m_Pivot" };

    static void Prefabs(UnityEngine.SceneManagement.Scene scene)
    {
        Titre("3. Prefabs : liés et à jour ?");
        var racines = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Select(t => t.gameObject).Where(PrefabUtility.IsAnyPrefabInstanceRoot).ToList();
        foreach (var r in racines)
        {
            string chemin = Chemin(r.transform);
            if (PrefabUtility.IsPrefabAssetMissing(r)) { Echec($"« {chemin} » : prefab source supprimé"); continue; }
            var source = PrefabUtility.GetCorrespondingObjectFromSource(r);
            string asset = AssetDatabase.GetAssetPath(source);
            if (!asset.StartsWith("Assets/_Projet/")) continue; // packs externes et template : ignorés
            bool imbrique = PrefabUtility.GetOutermostPrefabInstanceRoot(r) != r;

            var mods = (PrefabUtility.GetPropertyModifications(r) ?? new PropertyModification[0])
                .Where(m => m.target != null && !ProprietesBanales.Any(p => m.propertyPath.StartsWith(p)))
                .Where(m => !(m.target is Transform) && !(m.target is GameObject && m.propertyPath == "m_IsActive" && false))
                .ToList();
            // Ne garder que les modifications qui visent ce prefab (pas ceux imbriqués, traités à part).
            mods = mods.Where(m => AssetDatabase.GetAssetPath(m.target) == asset).ToList();
            // Ajouts et retraits : rapportés une seule fois, sur le prefab le plus extérieur.
            var ajoutsComp = imbrique ? new List<AddedComponent>() : PrefabUtility.GetAddedComponents(r).Where(a => a.instanceComponent != null).ToList();
            var retraitsComp = imbrique ? new List<RemovedComponent>() : PrefabUtility.GetRemovedComponents(r);
            var ajoutsGo = imbrique ? new List<AddedGameObject>() : PrefabUtility.GetAddedGameObjects(r);
            var retraitsGo = imbrique ? new List<RemovedGameObject>() : PrefabUtility.GetRemovedGameObjects(r);

            string titre = $"« {chemin} » ← {asset.Replace("Assets/_Projet/Prefabs/", "")}{(imbrique ? " (imbriqué)" : "")}";
            int total = mods.Count + ajoutsComp.Count + retraitsComp.Count + ajoutsGo.Count + retraitsGo.Count;
            if (total == 0) { Ok(titre + " : identique au prefab (hors position)"); continue; }

            bool important = retraitsComp.Count > 0 || retraitsGo.Count > 0 || mods.Any(m => !(m.target is GameObject));
            string bilan = $"{titre} : {mods.Count} réglage(s) changé(s), +{ajoutsComp.Count}/-{retraitsComp.Count} composant(s), +{ajoutsGo.Count}/-{retraitsGo.Count} objet(s)";
            if (important) Avert(bilan + " (ces overrides masquent les mises à jour du prefab)"); else Info(bilan);

            foreach (var m in mods.GroupBy(m => m.target).Take(15))
            {
                string cible = m.Key is Component c ? $"{c.GetType().Name} de « {c.name} »" : $"objet « {m.Key.name} »";
                var valeurs = m.Take(8).Select(p => $"{p.propertyPath}={(p.objectReference != null ? p.objectReference.name : Court(p.value))}");
                Ligne($"            {cible} : {string.Join(", ", valeurs)}{(m.Count() > 8 ? $" … (+{m.Count() - 8})" : "")}");
            }
            foreach (var a in ajoutsComp) Ligne($"            + composant {a.instanceComponent.GetType().Name} sur « {a.instanceComponent.name} »");
            foreach (var a in retraitsComp) Ligne($"            - composant {(a.assetComponent != null ? a.assetComponent.GetType().Name : "?")} retiré de « {(a.containingInstanceGameObject != null ? a.containingInstanceGameObject.name : "?")} »");
            foreach (var a in ajoutsGo) Ligne($"            + objet « {a.instanceGameObject.name} »");
            foreach (var a in retraitsGo) Ligne($"            - objet « {(a.assetGameObject != null ? a.assetGameObject.name : "?")} » retiré");
        }

        // Prefabs de l'équipe qui ne sont pas dans la scène.
        var utilises = new HashSet<string>(racines.Select(r => AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(r))));
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Projet/Prefabs" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (p.Contains("/Poissons/")) continue; // créés par GenerateurPoissons
            if (!utilises.Contains(p)) Info($"Prefab non placé dans la scène : {p.Replace("Assets/_Projet/Prefabs/", "")}");
        }
    }

    static string Court(string v) => v == null ? "null" : v.Length > 40 ? v.Substring(0, 40) + "…" : v;

    // ---------- 4. Références vides ----------
    static void ReferencesVides()
    {
        Titre("4. Champs de référence vides sur les scripts du projet");
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mb == null) continue;
            var script = MonoScript.FromMonoBehaviour(mb);
            string chemin = script != null ? AssetDatabase.GetAssetPath(script) : "";
            if (!chemin.StartsWith("Assets/_Projet/")) continue;
            var vides = new List<string>();
            var it = new SerializedObject(mb).GetIterator();
            bool entrer = true;
            while (it.NextVisible(entrer))
            {
                entrer = it.propertyType == SerializedPropertyType.Generic && !it.isArray;
                if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue == null && it.name != "m_Script")
                    vides.Add(it.propertyPath);
            }
            if (vides.Count > 0)
                Info($"{mb.GetType().Name} sur « {Chemin(mb.transform)} » : {string.Join(", ", vides.Take(10))}{(vides.Count > 10 ? " …" : "")} (vide = trouvé automatiquement ou optionnel ? à vérifier)");
        }
    }

    // ---------- 5. Objets de test ----------
    static void ObjetsDeTest(UnityEngine.SceneManagement.Scene scene)
    {
        Titre("5. Restes de test (scripts de _Dev, objets « Test », plan)");
        bool rien = true;
        foreach (var t in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)))
        {
            foreach (var c in t.GetComponents<Component>())
            {
                if (c == null) { Echec($"Script manquant sur « {Chemin(t)} »"); rien = false; continue; }
                if (c is MonoBehaviour mb && MonoScript.FromMonoBehaviour(mb) is MonoScript s && AssetDatabase.GetAssetPath(s).StartsWith("Assets/_Dev/"))
                { Avert($"« {Chemin(t)} » utilise un script de test : {AssetDatabase.GetAssetPath(s)} (actif : {t.gameObject.activeInHierarchy && mb.enabled})"); rien = false; }
            }
            if (t.name.IndexOf("Test", StringComparison.OrdinalIgnoreCase) >= 0 || t.parent == null && t.name == "Plane")
            { Avert($"Objet « {Chemin(t)} » (actif : {t.gameObject.activeInHierarchy})"); rien = false; }
        }
        if (rien) Ok("Aucun reste de test");
    }

    // ---------- 6. Correctifs de la démo de Noah ----------
    static void CorrectifsDemo(UnityEngine.SceneManagement.Scene scene)
    {
        Titre("6. Correctifs trouvés dans la démo (Noah_Test) : appliqués dans 01_Bateau ?");
        var rig = Object.FindAnyObjectByType<XROrigin>(FindObjectsInactive.Include);
        if (rig == null) { Echec("Pas de XR Origin"); return; }
        var cam = rig.Camera;
        var donnees = cam != null ? cam.GetComponent<UniversalAdditionalCameraData>() : null;
        var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        bool prof = donnees != null && donnees.requiresDepthOption == CameraOverrideOption.On || donnees != null && donnees.requiresDepthOption == CameraOverrideOption.UsePipelineSettings && urp != null && urp.supportsCameraDepthTexture;
        bool opaque = donnees != null && donnees.requiresColorOption == CameraOverrideOption.On || donnees != null && donnees.requiresColorOption == CameraOverrideOption.UsePipelineSettings && urp != null && urp.supportsCameraOpaqueTexture;
        if (prof && opaque) Ok("Caméra : Depth et Opaque Texture (shader d'eau)"); else Echec($"Caméra : Depth {prof}, Opaque {opaque} — sans elles l'eau est blanche ou fausse");

        Info($"XR Origin : mode {rig.RequestedTrackingOriginMode}, hauteur caméra {rig.CameraYOffset:F2} m (démo : Floor, 1,65 m)");
        var hauteur = rig.GetComponent<HauteurCamera>();
        Info("HauteurCamera : " + (hauteur != null ? $"+{hauteur.hauteurEnPlus:F2} m" : "absent (démo : 0 m, donc équivalent)"));

        foreach (var nom in new[] { "ContinuousMoveProvider", "TeleportationProvider", "SnapTurnProvider", "ContinuousTurnProvider", "GravityProvider", "JumpProvider" })
        {
            var t = TrouverType(nom);
            var c = t == null ? null : rig.GetComponentsInChildren(t, true).Cast<Behaviour>().FirstOrDefault();
            Info($"{nom} : {(c == null ? "absent" : c.enabled && c.gameObject.activeInHierarchy ? "actif" : "désactivé")}");
        }
        var cim = TrouverType("ControllerInputActionManager");
        if (cim != null)
            foreach (var m in rig.GetComponentsInChildren(cim, true))
            {
                var so = new SerializedObject(m);
                var p = so.FindProperty("m_SmoothMotionEnabled");
                Info($"« {m.name} » : marche au joystick {(p != null ? (p.boolValue ? "oui" : "non") : "?")} (démo : main gauche oui, droite non)");
            }

        foreach (var main in rig.GetComponentsInChildren<MainVirtuelle>(true))
        {
            var mats = main.modele == null ? new string[0] : main.modele.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name).Distinct().ToArray();
            Info($"{main.name} : matériau(x) {string.Join(", ", mats)} (démo : MainJoueur, peau opaque)");
            foreach (Transform frere in main.transform.parent)
                if ((frere.name.Contains("Controller Visual") || frere.name.StartsWith("XR Controller")) && frere.gameObject.activeSelf)
                    Avert($"{main.name} : modèle de manette « {frere.name} » encore visible");
        }

        var horizon = scene.GetRootGameObjects().FirstOrDefault(r => r.name.StartsWith("EauHorizonJour"));
        var mf = horizon != null ? horizon.GetComponent<MeshFilter>() : null;
        Info("Eau lointaine : maillage " + (mf != null && mf.sharedMesh != null ? $"« {mf.sharedMesh.name} » ({AssetDatabase.GetAssetPath(mf.sharedMesh)}), {mf.sharedMesh.vertexCount} sommets" : "aucun") + " (trou sous EauJour fait par Issa ; la démo en faisait un elle-même)");

        var bateau = Object.FindAnyObjectByType<FlottementBateau>(FindObjectsInactive.Include);
        if (bateau != null)
        {
            var so = new SerializedObject(bateau);
            Info($"Bateau : échelle {bateau.transform.lossyScale.x:F2}, FlottementBateau {(bateau.enabled ? "actif" : "désactivé")}, eau {(so.FindProperty("eau")?.objectReferenceValue != null ? "OK" : "vide")}, joueur {(so.FindProperty("joueur")?.objectReferenceValue != null ? "OK" : "vide")}");
        }
        var zone = Object.FindAnyObjectByType<ZoneNage>(FindObjectsInactive.Include);
        if (zone != null) Info($"Zone de nage : centre {zone.Boite.center}, taille {zone.taille} (démo : tout autour du bateau, hors coque)");
    }

    // ---------- 7. Projet ----------
    static void Projet()
    {
        Titre("7. Réglages du projet");
        var scenes = EditorBuildSettings.scenes;
        Info("Scènes du build : " + (scenes.Length == 0 ? "aucune" : string.Join(", ", scenes.Select(s => $"{Path.GetFileNameWithoutExtension(s.path)}{(s.enabled ? "" : " (désactivée)")}"))));
        var b = scenes.FirstOrDefault(s => s.path == SceneBateau);
        if (b == null || !b.enabled) Avert("01_Bateau n'est pas une scène active du build"); else if (scenes.First(s => s.enabled).path != SceneBateau) Avert("01_Bateau n'est pas la première scène du build");
        else Ok("01_Bateau est la première scène du build");
        Info("Profil de build actif : " + (UnityEditor.Build.Profile.BuildProfile.GetActiveBuildProfile()?.name ?? "plateforme par défaut") + $", plateforme {EditorUserBuildSettings.activeBuildTarget}");
        bool tag = UnityEditorInternal.InternalEditorUtility.tags.Contains("Water");
        if (tag) Ok("Tag « Water » défini"); else Avert("Tag « Water » absent");
    }
}
