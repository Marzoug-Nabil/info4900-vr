using System.IO;
using System.Linq;
using NaughtyWaterBuoyancy;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;

/// <summary>
/// Menu Outils → Noah → Créer la scène démo.
/// Remplace Noah_Test.unity par une copie de 01_Bateau (les liens vers les prefabs sont gardés),
/// puis applique, seulement dans cette scène :
///  1. Eau : Depth et Opaque Texture sur la caméra (le shader d'eau en a besoin).
///  2. Canne : LiaisonCannePoissons (le flotteur sert d'appât).
///  3. Mains : peau opaque (MainJoueur) au lieu du bleu translucide du sample XR Hands.
///  4. Rig : Floor à 1,65 m, téléportation et rotation par crans, pas de saut, modèles des manettes cachés.
///  5. Restes de test enlevés : AppatTest (Nabil), Plane (Aaron).
///  6. Eau d'Issa par défaut : les overrides de 01_Bateau sur EauJour (matériau, vagues, maillage) sont annulés.
///  7. Tous les poissons de Nabil (toutes les espèces du dossier Especes), zone tout autour du bateau.
///  8. Le bateau flotte (FlottementDemo) et emmène le joueur quand il est dessus.
///  9. La caisse du bateau sert de casier : les poissons déposés y restent visibles (CaisseCasier).
/// 10. Menu pause (bouton Menu) : déplacement Marche/Téléportation, vagues Issa/Aaron, ciel Aaron/Ayoube (défauts : eau d'Issa, ciel d'Aaron), Recommencer.
/// 11. Décor d'Ayoube (CielEtHorizon) placé ; le ciel est choisi au lancement par PresetCiel.
/// 12. Eau trois fois plus creuse sous le bateau (le fond descend, le bateau reste en surface).
/// 13. L'échelle : aura bleue quand une main la vise, la prendre (grip) remonte sur le pont.
/// 14. Bancs de petits poissons (BancsDePoissons), zone de pêche 3 fois plus grande, plus de poissons.
/// 15. Nage fluide (NageFluide) : élan, flottaison, mains qui poussent l'eau, corps orienté au joystick droit.
///     NageJoueur et BrasseJoueur (Issa) sont désactivés dans la démo.
/// 16. Propulseur de poignet (main gauche) : bouton X gardé dans l'eau = petit jet vers où pointe la main.
/// 12b. Fond marin solide : le joueur qui coule se pose sur le sable (MeshCollider), et un sol invisible
///     sous toute l'eau l'arrête au-delà du relief.
/// Règle aussi le profil de build « Noah_Test » pour qu'il ne construise que la démo.
/// 01_Bateau n'est pas modifiée.
/// </summary>
public static class CreerSceneDemoNoah
{
    const string SceneSource = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string SceneDemo = "Assets/_Dev/Noah/Noah_Test.unity";
    const string ProfilBuild = "Assets/Settings/Build Profiles/Noah_Test.asset";
    const string CheminPeau = "Assets/_Projet/Materials/MainJoueur.mat";
    const string DossierEspeces = "Assets/_Projet/Prefabs/Poissons/Especes";
    const string PrefabDecorAyoube = "Assets/_Projet/Prefabs/Decor/CielEtHorizon.prefab";
    const string CielAyoube = "Assets/_Projet/Materials/Decor/Ciel.mat";
    const string CielAaron = "Assets/_Projet/Prefabs/Bateau/Amenagement/CielMaritime.mat";
    const string EauAaron = "Assets/_Projet/Prefabs/Bateau/Amenagement/EauMaritimeTest.mat";

    [MenuItem("Outils/Noah/Créer la scène démo (01_Bateau + correctifs)")]
    public static void Creer()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // Copie du fichier : Noah_Test garde son .meta (même GUID), les prefabs restent liés.
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        File.Copy(SceneSource, SceneDemo, true);
        AssetDatabase.ImportAsset(SceneDemo, ImportAssetOptions.ForceUpdate);
        var scene = EditorSceneManager.OpenScene(SceneDemo, OpenSceneMode.Single);

        CorrigerEau();
        BrancherCannes();
        MainsOpaques();
        ReglerRig();
        AjouterAmbiance();
        RetirerTests();
        EauIssaParDefaut();
        PoissonsDeNabil();
        PoissonsAutourDuBateau();
        FlotterBateau();
        CreuserEau();
        FondSolide();
        EchelleAvecAura();
        CaisseEnCasier();
        MenuEtOptions();
        PropulseurMainGauche();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        ReglerProfilBuild();
        AssetDatabase.SaveAssets();
        Debug.Log($"Scène démo créée : {SceneDemo}");
    }

    static GameObject Racine(string nom) =>
        EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(r => r.name == nom);

    static Transform Enfant(GameObject parent, string nom) =>
        parent.GetComponentsInChildren<Transform>(true).First(t => t.name == nom);

    static Renderer Coque() => Enfant(Racine("Bateau"), "StylShip_Body").GetComponent<Renderer>();

    static XROrigin Rig() => Object.FindAnyObjectByType<XROrigin>(FindObjectsInactive.Include);

    static void Activer(Behaviour composant, bool actif)
    {
        composant.enabled = actif;
        PrefabUtility.RecordPrefabInstancePropertyModifications(composant);
    }

    // ---------- 1. Le shader Custom/URP_OceanWater lit la profondeur et l'image opaque de la caméra ----------
    static void CorrigerEau()
    {
        var donnees = Rig().Camera.GetUniversalAdditionalCameraData();
        donnees.requiresDepthOption = CameraOverrideOption.On;
        donnees.requiresColorOption = CameraOverrideOption.On;
        PrefabUtility.RecordPrefabInstancePropertyModifications(donnees);
    }

    // ---------- 2. Normalement déjà fait par le prefab CanneAPeche ----------
    static void BrancherCannes()
    {
        foreach (var canne in Object.FindObjectsByType<CanneAPeche>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (canne.GetComponent<LiaisonCannePoissons>() == null)
                canne.gameObject.AddComponent<LiaisonCannePoissons>();
    }

    // ---------- 3. Peau opaque sur les deux mains ----------
    static void MainsOpaques()
    {
        var peau = AssetDatabase.LoadAssetAtPath<Material>(CheminPeau);
        if (peau == null)
        {
            peau = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "MainJoueur" };
            peau.SetColor("_BaseColor", new Color(0.85f, 0.72f, 0.62f));
            peau.SetFloat("_Smoothness", 0.3f);
            AssetDatabase.CreateAsset(peau, CheminPeau);
        }

        foreach (var main in Object.FindObjectsByType<MainVirtuelle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (var rendu in main.modele.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                rendu.sharedMaterials = Enumerable.Repeat(peau, rendu.sharedMesh != null ? rendu.sharedMesh.subMeshCount : 1).ToArray();
                PrefabUtility.RecordPrefabInstancePropertyModifications(rendu);
            }
    }

    // ---------- 4. Rig identique sur toutes les machines ----------
    // Marche ou téléportation : choisi au lancement par ChoixDeplacement (menu pause). Ici, les valeurs par défaut (marche).
    static void ReglerRig()
    {
        var rig = Rig();
        rig.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
        rig.CameraYOffset = 1.65f;
        PrefabUtility.RecordPrefabInstancePropertyModifications(rig);

        foreach (var c in rig.GetComponentsInChildren<ContinuousMoveProvider>(true)) Activer(c, true);
        foreach (var c in rig.GetComponentsInChildren<GravityProvider>(true)) Activer(c, true); // pieds sur le pont
        foreach (var c in rig.GetComponentsInChildren<TeleportationProvider>(true)) Activer(c, true);
        foreach (var c in rig.GetComponentsInChildren<SnapTurnProvider>(true)) Activer(c, true);
        foreach (var c in rig.GetComponentsInChildren<ContinuousTurnProvider>(true)) Activer(c, false);
        foreach (var c in rig.GetComponentsInChildren<JumpProvider>(true)) Activer(c, false);

        // Les mains remplacent les manettes : modèles des manettes cachés.
        foreach (var main in rig.GetComponentsInChildren<MainVirtuelle>(true))
            foreach (Transform frere in main.transform.parent)
                if (frere.name.Contains("Controller Visual") || frere.name.StartsWith("XR Controller"))
                {
                    frere.gameObject.SetActive(false);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(frere.gameObject);
                }
    }

    const string CheminAmbiance = "Assets/_Projet/Prefabs/Decor/AmbianceSonore.prefab";

    static void AjouterAmbiance()
    {
        if (Object.FindAnyObjectByType<AmbianceSonore>(FindObjectsInactive.Include) != null) return;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CheminAmbiance);
        if (prefab != null) PrefabUtility.InstantiatePrefab(prefab, EditorSceneManager.GetActiveScene());
    }

    // ---------- 5. Restes de test ----------
    static void RetirerTests()
    {
        foreach (var nom in new[] { "AppatTest", "Plane" })
        {
            var go = Racine(nom);
            if (go != null) { Object.DestroyImmediate(go); Debug.Log($"Démo : « {nom} » enlevé."); }
        }
    }

    // ---------- 6. Eau d'Issa : on revient au prefab EauJour ----------
    static void EauIssaParDefaut()
    {
        var eau = Object.FindAnyObjectByType<WaterVolume>(FindObjectsInactive.Include).gameObject;
        foreach (var c in new Component[] { eau.GetComponent<MeshRenderer>(), eau.GetComponent<MeshFilter>(), eau.GetComponent<WaterWaves>(), eau.GetComponent<BoxCollider>() })
            if (c != null) PrefabUtility.RevertObjectOverride(c, InteractionMode.AutomatedAction);
    }

    // ---------- 7. Poissons de Nabil (comme son menu « 3. Installer ou mettre à jour les poissons ») ----------
    static void PoissonsDeNabil()
    {
        var especes = AssetDatabase.FindAssets("t:EspecePoisson", new[] { DossierEspeces })
            .Select(g => AssetDatabase.LoadAssetAtPath<EspecePoisson>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(e => e != null && e.prefab != null).ToArray();
        var gen = Object.FindAnyObjectByType<GenerateurPoissons>(FindObjectsInactive.Include);
        var so = new SerializedObject(gen);
        var liste = so.FindProperty("especes");
        liste.arraySize = especes.Length;
        for (int i = 0; i < especes.Length; i++) liste.GetArrayElementAtIndex(i).objectReferenceValue = especes[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log($"Démo : {especes.Length} espèces de poissons dans le générateur.");
    }

    const float MargePoissons = 12f;
    const int PoissonsSeuls = 45, NombreBancs = 4, PoissonsParBanc = 8;  // largeur de la bande de nage autour de la coque (m) : couvre un lancer normal

    static void PoissonsAutourDuBateau()
    {
        var gen = Object.FindAnyObjectByType<GenerateurPoissons>(FindObjectsInactive.Include);
        var so = new SerializedObject(gen);
        var zone = (ZoneNage)so.FindProperty("zone").objectReferenceValue;
        var eau = Object.FindAnyObjectByType<WaterVolume>();
        Bounds c = Coque().bounds;

        zone.transform.position = new Vector3(c.center.x, eau.transform.position.y - 1.5f, c.center.z);
        // Superficie 3 fois plus grande qu'avant : chaque côté × √3.
        float cote = Mathf.Sqrt(3f);
        zone.taille = new Vector3((c.size.x + 2f * MargePoissons) * cote, 3f, (c.size.z + 2f * MargePoissons) * cote);
        EditorUtility.SetDirty(zone);
        // Plusieurs poissons de chaque espèce : 45 seuls + les bancs.
        so.FindProperty("maxPoissons").intValue = PoissonsSeuls + NombreBancs * PoissonsParBanc;
        so.ApplyModifiedPropertiesWithoutUndo();

        var bancs = gen.GetComponent<BancsDePoissons>();
        if (bancs == null) bancs = gen.gameObject.AddComponent<BancsDePoissons>();
        bancs.generateur = gen;
        bancs.nombreBancs = NombreBancs;
        bancs.poissonsParBanc = PoissonsParBanc;
        // Petites espèces de Nabil qui nagent en banc (1 kg au plus).
        bancs.especes = AssetDatabase.FindAssets("t:EspecePoisson", new[] { DossierEspeces })
            .Select(g => AssetDatabase.LoadAssetAtPath<EspecePoisson>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(e => e != null && e.enBanc && e.poidsMax <= 1f && e.prefab != null).ToArray();
        Debug.Log($"Démo : {bancs.especes.Length} espèces possibles pour les bancs.");

        var hors = gen.GetComponent<PoissonsHorsCoque>();
        if (hors == null) hors = gen.gameObject.AddComponent<PoissonsHorsCoque>();
        hors.generateur = gen;
        hors.coque = Coque();
        hors.marge = 1f;
    }

    // ---------- 8. Le bateau flotte ----------
    static void FlotterBateau()
    {
        var bateau = Racine("Bateau");
        var ancien = bateau.GetComponent<FlottementBateau>();
        if (ancien != null) Activer(ancien, false); // remplacé par FlottementDemo dans la démo
        var flottement = bateau.GetComponent<FlottementDemo>();
        if (flottement == null) flottement = bateau.AddComponent<FlottementDemo>();
        flottement.eau = Object.FindAnyObjectByType<WaterVolume>();
        flottement.joueur = Rig().transform;
        flottement.coque = Coque();
    }

    // ---------- 12. Eau trois fois plus creuse ----------
    static void CreuserEau()
    {
        var fond = Racine("FondMarin");
        if (fond == null) { Debug.LogWarning("Démo : pas de FondMarin à creuser."); return; }
        float surface = Object.FindAnyObjectByType<WaterWaves>(FindObjectsInactive.Include).transform.position.y;
        // Profondeur sous le bateau : on mesure le relief juste sous la coque (collider temporaire).
        Bounds c = Coque().bounds;
        float sol = fond.transform.position.y;
        var temporaires = fond.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && f.GetComponent<Collider>() == null)
            .Select(f => f.gameObject.AddComponent<MeshCollider>()).ToList();
        Physics.SyncTransforms();
        if (Physics.Raycast(new Vector3(c.center.x, surface + 50f, c.center.z), Vector3.down, out RaycastHit h, 500f) && h.collider.transform.IsChildOf(fond.transform))
            sol = h.point.y;
        foreach (var t in temporaires) Object.DestroyImmediate(t);
        float profondeur = surface - sol;
        fond.transform.position += Vector3.down * (2f * profondeur); // profondeur × 3 ; le bateau flotte toujours en surface
        Debug.Log($"Démo : eau creusée de {profondeur:F1} m à {3f * profondeur:F1} m sous le bateau.");
    }

    // ---------- 13. Échelle : aura et remontée par le grip ----------
    static void EchelleAvecAura()
    {
        var aura = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Projet/Materials/Aura.mat");
        foreach (var echelle in Object.FindObjectsByType<RetourParEchelle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var surbrillance = echelle.GetComponent<Surbrillance>();
            if (surbrillance == null) surbrillance = echelle.gameObject.AddComponent<Surbrillance>();
            surbrillance.materiauAura = aura;
            // La prise est un collider à côté des barreaux : l'aura va sur tout le modèle de l'échelle.
            Transform modele = echelle.transform.parent != null ? echelle.transform.parent : echelle.transform;
            surbrillance.cibles = modele.GetComponentsInChildren<MeshRenderer>(true);
        }
    }

    // ---------- 12b. Fond marin solide (le FondMarin d'Aaron n'a pas de collider) ----------
    static void FondSolide()
    {
        var fond = Racine("FondMarin");
        float bas = float.PositiveInfinity;
        if (fond != null)
            foreach (var filtre in fond.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filtre.sharedMesh == null) continue;
                var collider = filtre.GetComponent<MeshCollider>();
                if (collider == null) collider = filtre.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filtre.sharedMesh;
                var rendu = filtre.GetComponent<Renderer>();
                if (rendu != null) bas = Mathf.Min(bas, rendu.bounds.min.y);
            }
        else Debug.LogWarning("Démo : pas de FondMarin, seul le sol invisible arrête le joueur.");

        // Sol invisible sous toute la zone d'eau, juste sous le relief.
        var eau = Object.FindAnyObjectByType<WaterVolume>().GetComponent<Collider>().bounds;
        if (float.IsInfinity(bas)) bas = eau.center.y - 8f;
        var sol = new GameObject("SolInvisibleFond");
        var boite = sol.AddComponent<BoxCollider>();
        sol.transform.position = new Vector3(eau.center.x, bas - 0.25f, eau.center.z);
        boite.size = new Vector3(eau.size.x + 20f, 0.5f, eau.size.z + 20f);
    }

    // ---------- 9. La caisse du bateau sert de casier ----------
    static void CaisseEnCasier()
    {
        var depot = Object.FindAnyObjectByType<ZoneDepotPoissons>(FindObjectsInactive.Include);
        if (depot == null) { Debug.LogWarning("Démo : pas de ZoneDepotPoissons (caisse) trouvée."); return; }
        Activer(depot, false); // CaisseCasier la remplace (même zone, mêmes règles, mais garde les poissons)
        if (depot.GetComponent<CaisseCasier>() == null) depot.gameObject.AddComponent<CaisseCasier>();
    }

    // ---------- 10 et 11. Menu pause et options ----------
    static void MenuEtOptions()
    {
        var scene = EditorSceneManager.GetActiveScene();
        var rig = Rig();
        if (rig.GetComponent<ChoixDeplacement>() == null) rig.gameObject.AddComponent<ChoixDeplacement>();

        // Nage fluide : remplace NageJoueur et BrasseJoueur (Issa) dans la démo seulement.
        var fluide = rig.GetComponent<NageFluide>();
        if (fluide == null) fluide = rig.gameObject.AddComponent<NageFluide>();
        var eauJour = Object.FindAnyObjectByType<WaterVolume>(FindObjectsInactive.Include);
        fluide.eau = eauJour;
        var nageIssa = eauJour.GetComponent<NageJoueur>();
        if (nageIssa != null) Activer(nageIssa, false);
        var brasseIssa = eauJour.GetComponent<BrasseJoueur>();
        if (brasseIssa != null) Activer(brasseIssa, false);

        var menu = new GameObject("MenuPause");
        menu.AddComponent<MenuPause>();

        // Décor d'Ayoube (désactivé ou non au lancement par PresetCiel).
        var decor = Racine("CielEtHorizon");
        if (decor == null)
            decor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDecorAyoube), scene);

        var options = new GameObject("OptionsDemo");
        var vagues = options.AddComponent<PresetVagues>();
        vagues.eau = Object.FindAnyObjectByType<WaterWaves>(FindObjectsInactive.Include);
        var horizon = Racine("EauHorizonJour");
        vagues.horizon = horizon != null ? horizon.GetComponent<Renderer>() : null;
        vagues.materiauAaron = AssetDatabase.LoadAssetAtPath<Material>(EauAaron);

        var ciel = options.AddComponent<PresetCiel>();
        ciel.cielAyoube = AssetDatabase.LoadAssetAtPath<Material>(CielAyoube);
        ciel.decorAyoube = decor;
        ciel.cielAaron = AssetDatabase.LoadAssetAtPath<Material>(CielAaron);
        var iles = Racine("IlesCotieres");
        ciel.decorAaron = iles != null ? new[] { iles } : new GameObject[0];

        // Dans l'éditeur, la scène s'ouvre avec le ciel par défaut (Aaron, choisi pour 01_Bateau).
        if (ciel.cielAaron != null) RenderSettings.skybox = ciel.cielAaron;
        if (iles != null) iles.SetActive(true);
        if (decor != null) decor.SetActive(false);
    }

    // ---------- 16. Propulseur de poignet ----------
    // Placé dans le XR Origin ; au lancement, il se fixe tout seul sur le poignet de la main gauche.
    static void PropulseurMainGauche()
    {
        var prefab = CreerObjetsNoah.CreerPropulseur(); // toujours la version à jour du générateur
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, EditorSceneManager.GetActiveScene());
        instance.transform.SetParent(Rig().transform, false);
    }

    // Le profil « Noah_Test » construit seulement la démo (Build And Run → casque).
    static void ReglerProfilBuild()
    {
        var profil = AssetDatabase.LoadMainAssetAtPath(ProfilBuild);
        if (profil == null) return;
        var so = new SerializedObject(profil);
        var scenes = so.FindProperty("m_Scenes");
        if (scenes == null) return;
        bool trouvee = false;
        for (int i = 0; i < scenes.arraySize; i++)
        {
            var s = scenes.GetArrayElementAtIndex(i);
            bool demo = s.FindPropertyRelative("m_path").stringValue == SceneDemo;
            s.FindPropertyRelative("m_enabled").boolValue = demo;
            trouvee |= demo;
        }
        if (!trouvee)
        {
            scenes.InsertArrayElementAtIndex(0);
            var s = scenes.GetArrayElementAtIndex(0);
            s.FindPropertyRelative("m_path").stringValue = SceneDemo;
            s.FindPropertyRelative("m_enabled").boolValue = true;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(profil);
    }
}
