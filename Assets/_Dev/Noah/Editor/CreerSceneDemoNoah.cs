using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

/// <summary>
/// Menu Outils → Noah → Créer la scène démo.
/// Remplace Noah_Test.unity par une copie de 01_Bateau (les liens vers les prefabs sont gardés),
/// puis applique les correctifs trouvés pendant la vérification, seulement dans cette scène :
///  1. Eau : la caméra du joueur demande la Depth Texture et l'Opaque Texture de URP (le shader d'eau en a besoin).
///  2. Canne : LiaisonCannePoissons sur chaque canne (le flotteur flotte et sert d'appât).
///  3. Mains : matériau de peau opaque (au lieu du matériau bleu translucide du sample XR Hands).
///  4. Marche au joystick gauche (la téléportation reste sur le joystick droit).
///  5. Caméra 0,5 m plus haute (HauteurCamera sur le XR Origin).
///  6. Bateau réduit : bastingage à hauteur de taille, pont à environ 2,5 m de l'eau, coque enfoncée sans couler.
///  7. Eau lointaine (EauHorizonJour) trouée là où se trouve l'eau d'Issa (EauJour) : les deux ne se mélangent plus.
///  8. Zone des poissons tout autour du bateau (sans traverser la coque : PoissonsHorsCoque).
///  9. Le bateau flotte (FlottementDemo) et emmène le joueur.
/// 10. Rig et ambiance réglés dans la scène même : la démo est identique sur toutes les machines,
///     peu importe les changements locaux de 01_Bateau ou du prefab « XR Origin Mains ».
/// Règle aussi le profil de build « Noah_Test » pour qu'il ne construise que la démo.
/// 01_Bateau n'est pas modifiée.
/// </summary>
public static class CreerSceneDemoNoah
{
    const string SceneSource = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string SceneDemo = "Assets/_Dev/Noah/Noah_Test.unity";
    const string ProfilBuild = "Assets/Settings/Build Profiles/Noah_Test.asset";
    const string CheminPeau = "Assets/_Projet/Materials/MainJoueur.mat";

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
        MarcheJoystick();
        ReduireBateau();
        MonterCamera();
        ReglerRig();
        AjouterAmbiance();
        TrouerEauHorizon();
        PoissonsAutourDuBateau();
        FlotterBateau();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        ReglerProfilBuild();
        AssetDatabase.SaveAssets();
        Debug.Log($"Scène démo créée : {SceneDemo}");
    }

    // 1. Le shader Custom/URP_OceanWater lit la profondeur et l'image opaque de la caméra.
    static void CorrigerEau()
    {
        var cam = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>().Camera;
        var donnees = cam.GetUniversalAdditionalCameraData();
        donnees.requiresDepthOption = CameraOverrideOption.On;
        donnees.requiresColorOption = CameraOverrideOption.On;
        PrefabUtility.RecordPrefabInstancePropertyModifications(donnees);
        Debug.Log($"Eau : Depth et Opaque Texture activées sur « {cam.name} ».");
    }

    // 2. Normalement déjà fait par le prefab CanneAPeche ; ajouté ici si une canne ne l'a pas.
    static void BrancherCannes()
    {
        foreach (var canne in Object.FindObjectsByType<CanneAPeche>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (canne.GetComponent<LiaisonCannePoissons>() == null)
                canne.gameObject.AddComponent<LiaisonCannePoissons>();
    }

    // 3. Peau opaque sur les deux mains.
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

    // 4. Joystick gauche = marcher (Aaron l'avait désactivé dans 01_Bateau pour garder seulement la téléportation).
    static void MarcheJoystick()
    {
        var rig = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        foreach (var marche in rig.GetComponentsInChildren<ContinuousMoveProvider>(true))
        {
            marche.enabled = true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(marche);
        }
        foreach (var gravite in rig.GetComponentsInChildren<GravityProvider>(true))
        {
            gravite.enabled = true; // garde les pieds sur le pont et dans les escaliers
            PrefabUtility.RecordPrefabInstancePropertyModifications(gravite);
        }
        foreach (var manette in rig.GetComponentsInChildren<ControllerInputActionManager>(true))
        {
            // Main gauche : marche. Main droite : téléportation et rotation, comme avant.
            manette.smoothMotionEnabled = manette.name.Contains("Left");
            PrefabUtility.RecordPrefabInstancePropertyModifications(manette);
        }
    }

    // 5. Hauteur de la caméra : 0 (le +0,5 m rendait le joueur trop grand, et les objets lâchés
    //    tombaient 50 cm de plus que prévu : la gravité paraissait lente).
    static void MonterCamera()
    {
        var rig = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        var hauteur = rig.GetComponent<HauteurCamera>();
        if (hauteur == null) hauteur = rig.gameObject.AddComponent<HauteurCamera>();
        hauteur.hauteurEnPlus = 0f;
    }

    // ---------- 6. Taille du bateau ----------

    const float BastingageVise = 1.0f;   // hauteur du bastingage au-dessus du pont (m), comme un vrai garde-corps
    const float FrancBordVise = 2.5f;    // hauteur du pont au-dessus de l'eau (m)

    static GameObject Racine(string nom) =>
        EditorSceneManager.GetActiveScene().GetRootGameObjects().First(r => r.name == nom);

    static Transform Enfant(GameObject parent, string nom) =>
        parent.GetComponentsInChildren<Transform>(true).First(t => t.name == nom);

    static Renderer Coque() => Enfant(Racine("Bateau"), "StylShip_Body").GetComponent<Renderer>();

    static void ReduireBateau()
    {
        var bateau = Racine("Bateau");
        var eau = Object.FindAnyObjectByType<NaughtyWaterBuoyancy.WaterVolume>();
        var rig = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        var coque = Coque();
        var spawn = Enfant(bateau, "PlayerSpawnPoint");
        float niveau = eau.transform.position.y;

        Physics.SyncTransforms();
        float bastingage = MesurerBastingage(coque.bounds, spawn.position.y);
        float echelle = bastingage > 0.3f ? Mathf.Clamp(BastingageVise / bastingage, 0.5f, 1f) : 0.65f;
        Vector3 centreAvant = coque.bounds.center;

        // Les objets attrapables gardent leur taille (les mains tiennent une canne et un arc de taille normale).
        var objets = bateau.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>(true)
            .Select(g => (g.transform, g.transform.lossyScale)).ToList();

        bateau.transform.localScale *= echelle;
        foreach (var (t, tailleMonde) in objets)
        {
            Vector3 parent = t.parent.lossyScale;
            t.localScale = new Vector3(tailleMonde.x / parent.x, tailleMonde.y / parent.y, tailleMonde.z / parent.z);
        }

        // Garde le bateau au même endroit (centre de la coque), puis règle sa hauteur dans l'eau.
        Physics.SyncTransforms();
        Vector3 decalage = centreAvant - coque.bounds.center;
        bateau.transform.position += new Vector3(decalage.x, 0f, decalage.z);
        Physics.SyncTransforms();
        float pont = spawn.position.y, quille = coque.bounds.min.y;
        float profondeur = pont - quille;
        float tirant = Mathf.Clamp(profondeur - FrancBordVise, 0.3f * profondeur, 0.6f * profondeur);
        bateau.transform.position += Vector3.up * (niveau - tirant - quille);
        PrefabUtility.RecordPrefabInstancePropertyModifications(bateau.transform);

        Physics.SyncTransforms();
        rig.transform.position = spawn.position;
        PrefabUtility.RecordPrefabInstancePropertyModifications(rig.transform);
        Debug.Log($"Bateau : bastingage mesuré {bastingage:F2} m → échelle {echelle:F2}. Pont à {spawn.position.y - niveau:F2} m de l'eau, " +
                  $"coque enfoncée de {tirant:F2} m sur {profondeur:F2} m. Longueur {coque.bounds.size.z:F1} m, largeur {coque.bounds.size.x:F1} m.");
    }

    /// Hauteur du bastingage au-dessus du pont : rayons vers le bas le long des deux bords (médiane des maximums).
    static float MesurerBastingage(Bounds coque, float pont)
    {
        var hauteurs = new System.Collections.Generic.List<float>();
        for (int i = -4; i <= 4; i++)
        {
            float z = coque.center.z + i * coque.extents.z * 0.12f;
            foreach (float cote in new[] { -1f, 1f })
            {
                float max = -1f;
                for (float d = 0.05f; d <= 2f; d += 0.1f)
                {
                    float x = coque.center.x + cote * (coque.extents.x - d);
                    foreach (var hit in Physics.RaycastAll(new Vector3(x, pont + 4f, z), Vector3.down, 4.5f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        float h = hit.point.y - pont;
                        if (h > 0.2f && h < 2.5f) max = Mathf.Max(max, h);
                    }
                }
                if (max > 0f) hauteurs.Add(max);
            }
        }
        if (hauteurs.Count == 0) return -1f;
        hauteurs.Sort();
        return hauteurs[hauteurs.Count / 2];
    }

    // ---------- 7. Eau lointaine trouée ----------

    const string CheminTrou = "Assets/_Dev/Noah/EauHorizonTrouee.asset";

    static void TrouerEauHorizon()
    {
        var eauJour = Object.FindAnyObjectByType<NaughtyWaterBuoyancy.WaterVolume>().GetComponent<Renderer>().bounds;
        var horizon = Racine("EauHorizonJour");
        float y = horizon.transform.position.y;
        const float loin = 10000f;

        // Grille 3 × 3 de grands rectangles dont on enlève celui du milieu (là où est l'eau d'Issa).
        float[] xs = { eauJour.center.x - loin, eauJour.min.x, eauJour.max.x, eauJour.center.x + loin };
        float[] zs = { eauJour.center.z - loin, eauJour.min.z, eauJour.max.z, eauJour.center.z + loin };
        var sommets = new Vector3[16];
        var uv = new Vector2[16];
        for (int j = 0; j < 4; j++)
            for (int i = 0; i < 4; i++)
            {
                sommets[j * 4 + i] = new Vector3(xs[i], 0f, zs[j]);
                uv[j * 4 + i] = new Vector2(xs[i], zs[j]) / 10f;
            }
        var triangles = new System.Collections.Generic.List<int>();
        for (int j = 0; j < 3; j++)
            for (int i = 0; i < 3; i++)
            {
                if (i == 1 && j == 1) continue; // le trou
                int a = j * 4 + i, b = a + 1, c = a + 4, d = a + 5;
                triangles.AddRange(new[] { a, c, b, b, c, d });
            }

        var maillage = AssetDatabase.LoadAssetAtPath<Mesh>(CheminTrou);
        bool nouveau = maillage == null;
        if (nouveau) maillage = new Mesh { name = "EauHorizonTrouee" };
        maillage.Clear();
        maillage.vertices = sommets;
        maillage.uv = uv;
        maillage.triangles = triangles.ToArray();
        maillage.normals = Enumerable.Repeat(Vector3.up, 16).ToArray();
        maillage.RecalculateBounds();
        maillage.RecalculateTangents();
        if (nouveau) AssetDatabase.CreateAsset(maillage, CheminTrou);
        else EditorUtility.SetDirty(maillage);

        // Le maillage est en mètres : plus besoin de l'échelle 2000 du plan d'origine.
        horizon.transform.SetPositionAndRotation(new Vector3(0f, y, 0f), Quaternion.identity);
        horizon.transform.localScale = Vector3.one;
        PrefabUtility.RecordPrefabInstancePropertyModifications(horizon.transform);
        var filtre = horizon.GetComponent<MeshFilter>();
        filtre.sharedMesh = maillage;
        PrefabUtility.RecordPrefabInstancePropertyModifications(filtre);
        var collider = horizon.GetComponent<MeshCollider>();
        if (collider != null)
        {
            collider.sharedMesh = maillage;
            PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
        }
        Debug.Log($"Eau lointaine trouée de x {eauJour.min.x:F0}..{eauJour.max.x:F0}, z {eauJour.min.z:F0}..{eauJour.max.z:F0} (eau d'Issa).");
    }

    // ---------- 8. Poissons autour du bateau ----------

    const float MargePoissons = 12f;  // largeur de la bande de nage autour de la coque (m) : couvre un lancer normal

    static void PoissonsAutourDuBateau()
    {
        var gen = Object.FindAnyObjectByType<GenerateurPoissons>(FindObjectsInactive.Include);
        var so = new SerializedObject(gen);
        var zone = (ZoneNage)so.FindProperty("zone").objectReferenceValue;
        var eau = Object.FindAnyObjectByType<NaughtyWaterBuoyancy.WaterVolume>();
        Bounds c = Coque().bounds;

        zone.transform.position = new Vector3(c.center.x, eau.transform.position.y - 1.5f, c.center.z);
        zone.taille = new Vector3(c.size.x + 2f * MargePoissons, 3f, c.size.z + 2f * MargePoissons);
        EditorUtility.SetDirty(zone);
        so.FindProperty("maxPoissons").intValue = 20; // zone plus grande : un peu plus de poissons (reste léger pour le Quest)
        so.ApplyModifiedPropertiesWithoutUndo();

        var hors = gen.GetComponent<PoissonsHorsCoque>();
        if (hors == null) hors = gen.gameObject.AddComponent<PoissonsHorsCoque>();
        hors.generateur = gen;
        hors.coque = Coque();
        hors.marge = 1f;
        Debug.Log($"Zone des poissons : {zone.taille.x:F0} × {zone.taille.z:F0} m autour du bateau.");
    }

    // ---------- 9. Le bateau flotte ----------

    static void FlotterBateau()
    {
        var bateau = Racine("Bateau");
        var ancien = bateau.GetComponent<FlottementBateau>();
        if (ancien != null)
        {
            ancien.enabled = false; // remplacé par FlottementDemo dans la démo
            PrefabUtility.RecordPrefabInstancePropertyModifications(ancien);
        }
        var flottement = bateau.GetComponent<FlottementDemo>();
        if (flottement == null) flottement = bateau.AddComponent<FlottementDemo>();
        flottement.eau = Object.FindAnyObjectByType<NaughtyWaterBuoyancy.WaterVolume>();
        flottement.joueur = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>().transform;
        flottement.coque = Coque();
    }

    // ---------- 10. Rig et ambiance indépendants de la machine ----------

    static void Activer(Behaviour composant, bool actif)
    {
        composant.enabled = actif;
        PrefabUtility.RecordPrefabInstancePropertyModifications(composant);
    }

    static void ReglerRig()
    {
        var rig = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        rig.RequestedTrackingOriginMode = Unity.XR.CoreUtils.XROrigin.TrackingOriginMode.Floor;
        rig.CameraYOffset = 1.65f;
        PrefabUtility.RecordPrefabInstancePropertyModifications(rig);

        foreach (var c in rig.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationProvider>(true)) Activer(c, true);
        foreach (var c in rig.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning.SnapTurnProvider>(true)) Activer(c, true);
        foreach (var c in rig.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning.ContinuousTurnProvider>(true)) Activer(c, false);
        foreach (var c in rig.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump.JumpProvider>(true)) Activer(c, false);

        // Les mains remplacent les manettes : modèles des manettes cachés.
        foreach (var main in rig.GetComponentsInChildren<MainVirtuelle>(true))
            foreach (Transform frere in main.transform.parent)
                if (frere.name.Contains("Controller Visual") || frere.name.StartsWith("XR Controller"))
                {
                    frere.gameObject.SetActive(false);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(frere.gameObject);
                }

        // Plan de test d'Aaron : jamais visible dans la démo.
        var plan = EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(r => r.name == "Plane");
        if (plan != null) plan.SetActive(false);
    }

    const string CheminAmbiance = "Assets/_Projet/Prefabs/Decor/AmbianceSonore.prefab";

    static void AjouterAmbiance()
    {
        if (Object.FindAnyObjectByType<AmbianceSonore>(FindObjectsInactive.Include) != null) return;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CheminAmbiance);
        if (prefab == null) { Debug.LogWarning($"Prefab introuvable : {CheminAmbiance}"); return; }
        PrefabUtility.InstantiatePrefab(prefab, EditorSceneManager.GetActiveScene());
        Debug.Log("Ambiance sonore ajoutée à la démo.");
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
