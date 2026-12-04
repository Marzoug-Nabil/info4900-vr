using System;
using System.Linq;
using NaughtyWaterBuoyancy;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

internal static class ActualiserBateauAaron
{
    private const string SceneBateau = "Assets/_Projet/Scenes/01_Bateau.unity";
    private const string Dossier = IntegrerBateauOfficielAaron.DossierAmenagement;

    [MenuItem("Outils/Aaron/Aménager le râtelier")]
    public static void AmenagerRatelier()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != SceneBateau || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Ouvrir 01_Bateau en mode édition.");

        var bouton = scene.GetRootGameObjects()
            .SelectMany(racine => racine.GetComponentsInChildren<BoutonReinitialiser>())
            .Single();
        Transform ratelier = bouton.transform.parent;
        Transform crochet = bouton.objets.Single(objet => objet && objet.GetComponent<CrochetMain>()).transform;
        Transform fleche = bouton.objets.Single(objet => objet && objet.GetComponent<Fleche>()).transform;
        Transform arc = bouton.objets.Single(objet => objet && objet.GetComponent<Arc>()).transform;
        Transform supportArc = ratelier.Find("BowStorage");
        var filtre = ratelier.GetComponent<MeshFilter>();
        const string chemin = Dossier + "/RatelierSansBras.asset";
        Mesh maillage = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
        if (maillage == null)
        {
            var original = filtre.sharedMesh;
            var sommets = original.vertices;
            var indices = original.triangles;
            var conserves = new System.Collections.Generic.List<int>(indices.Length);
            for (int i = 0; i < indices.Length; i += 3)
            {
                if (SurUnBras(sommets[indices[i]]) && SurUnBras(sommets[indices[i + 1]]) &&
                    SurUnBras(sommets[indices[i + 2]]))
                    continue;
                conserves.AddRange(new[] { indices[i], indices[i + 1], indices[i + 2] });
            }
            if (indices.Length - conserves.Count != 144)
                throw new InvalidOperationException("La géométrie du râtelier a changé.");
            maillage = UnityEngine.Object.Instantiate(original);
            maillage.name = "RatelierSansBras";
            maillage.SetTriangles(conserves, 0);
            AssetDatabase.CreateAsset(maillage, chemin);
        }
        Undo.RecordObject(filtre, "Retirer les bras du râtelier");
        filtre.sharedMesh = maillage;
        PrefabUtility.RecordPrefabInstancePropertyModifications(filtre);

        if (ratelier.Find("AttachesOutils") == null)
        {
            var groupe = new GameObject("AttachesOutils");
            Undo.RegisterCreatedObjectUndo(groupe, "Ajouter les attaches du râtelier");
            groupe.transform.SetParent(ratelier, false);
            var metal = AssetDatabase.LoadAssetAtPath<Material>(Dossier + "/MetalEchelle.mat");
            CreerAttache(groupe.transform, "AttacheArc", metal, -0.28f, 0.48f, 0.035f);
            CreerAttache(groupe.transform, "AttacheFleche", metal, -0.20f, 0.03f, 0.024f);
            CreerAttache(groupe.transform, "AttacheCrochet", metal, -0.25f, -0.32f, 0.043f);
        }

        PlacerOutil(supportArc, ratelier.TransformPoint(new Vector3(-0.28f, 1.20f, 0.61f)));
        PlacerOutil(arc, ratelier.TransformPoint(new Vector3(-0.28f, 1.20f, 0.60f)));
        PlacerOutil(fleche, ratelier.TransformPoint(new Vector3(-0.20f, 1.19f, 0.03f)));
        PlacerOutil(crochet, ratelier.TransformPoint(new Vector3(-0.25f, 1.31f, -0.32f)));
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static bool SurUnBras(Vector3 point) =>
        point.x <= 0.021f && point.y >= 1.049f && point.y <= 1.371f &&
        (Mathf.Abs(point.z) <= 0.061f || Mathf.Abs(point.z - 0.82f) <= 0.061f);

    private static void PlacerOutil(Transform outil, Vector3 position)
    {
        Undo.RecordObject(outil, "Placer l’outil sur le râtelier");
        outil.position = position;
        PrefabUtility.RecordPrefabInstancePropertyModifications(outil);
    }

    private static void CreerAttache(Transform parent, string nom, Material metal, float x, float z, float ouverture)
    {
        var attache = new GameObject(nom);
        attache.transform.SetParent(parent, false);
        attache.transform.localPosition = new Vector3(x, 1.48f, z);
        const float epaisseur = 0.018f;
        float profondeur = -x - 0.06f;
        BarreAttache(attache.transform, "Embase", metal, new Vector3(profondeur, 0f, 0f),
            new Vector3(0.022f, 0.075f, ouverture * 2f + 0.045f));
        foreach (float cote in new[] { -ouverture, ouverture })
        {
            BarreAttache(attache.transform, "Patte", metal,
                new Vector3((profondeur - 0.025f) * 0.5f, 0f, cote),
                new Vector3(profondeur + 0.025f, epaisseur, epaisseur));
            BarreAttache(attache.transform, "Rebord", metal,
                new Vector3(-0.025f, 0.017f, cote), new Vector3(epaisseur, 0.045f, epaisseur));
        }
    }

    private static void BarreAttache(Transform parent, string nom, Material metal, Vector3 position, Vector3 taille)
    {
        GameObject barre = GameObject.CreatePrimitive(PrimitiveType.Cube);
        barre.name = nom;
        barre.transform.SetParent(parent, false);
        barre.transform.localPosition = position;
        barre.transform.localScale = taille;
        barre.GetComponent<MeshRenderer>().sharedMaterial = metal;
        UnityEngine.Object.DestroyImmediate(barre.GetComponent<Collider>());
    }

    [MenuItem("Outils/Aaron/Afficher les cercles de téléportation")]
    public static void AfficherCerclesTeleportation()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != SceneBateau || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Ouvrir 01_Bateau en mode édition.");

        foreach (var cible in scene.GetRootGameObjects().SelectMany(racine =>
                     racine.GetComponentsInChildren<BaseTeleportationInteractable>()))
        {
            Transform faisceau = cible.transform.Find("FaisceauBleu");
            if (faisceau != null)
                InstallerCercle(cible, faisceau.GetComponent<RepereTeleportation>());
        }
        EditorSceneManager.MarkSceneDirty(scene);
    }

    [MenuItem("Outils/Aaron/Ajouter la destination devant la clé")]
    public static void AjouterDestinationCle()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != SceneBateau || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Ouvrir 01_Bateau en mode édition.");

        Transform bateau = scene.GetRootGameObjects().Single(objet => objet.name == "Bateau").transform;
        Transform zones = bateau.Find("ZonesTeleportationBateau");
        if (zones.Find("DestinationCle") != null)
            return;

        Transform caisse = bateau.Find("CaisseCle");
        if (caisse == null)
            throw new InvalidOperationException("La caisse de la clé est introuvable.");
        var modele = zones.Find("DestinationOutils").GetComponent<TeleportationAnchor>();
        Physics.SyncTransforms();
        foreach (float distance in new[] { 0.72f, 0.85f, 1f })
        foreach (float cote in new[] { 0f, 0.18f, -0.18f })
        {
            Vector3 point = caisse.position - caisse.forward * distance + caisse.right * cote;
            if (!Physics.Raycast(point + Vector3.up * 0.20f, Vector3.down, out RaycastHit sol, 0.42f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                !sol.collider.transform.IsChildOf(bateau) || sol.normal.y < 0.97f ||
                Physics.CheckCapsule(sol.point + Vector3.up * 0.36f, sol.point + Vector3.up * 1.55f, 0.30f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                continue;

            var objet = new GameObject("DestinationCle");
            Undo.RegisterCreatedObjectUndo(objet, "Ajouter la destination devant la clé");
            objet.transform.SetParent(zones, false);
            Vector3 regard = Vector3.ProjectOnPlane(caisse.position - sol.point, Vector3.up);
            objet.transform.SetPositionAndRotation(sol.point + Vector3.up * 0.006f, Quaternion.LookRotation(regard));
            Vector3 echelle = objet.transform.lossyScale;
            var collider = objet.AddComponent<BoxCollider>();
            collider.size = new Vector3(0.62f / echelle.x, 0.008f / echelle.y, 0.62f / echelle.z);
            var ancre = objet.AddComponent<TeleportationAnchor>();
            ancre.teleportAnchorTransform = objet.transform;
            ancre.teleportationProvider = modele.teleportationProvider;
            ancre.interactionLayers = modele.interactionLayers;
            ancre.teleportTrigger = modele.teleportTrigger;
            ancre.matchOrientation = MatchOrientation.TargetUpAndForward;
            ancre.filterSelectionByHitNormal = true;
            ancre.upNormalToleranceDegrees = modele.upNormalToleranceDegrees;
            ancre.colliders.Clear();
            ancre.colliders.Add(collider);
            InstallerFaisceau(ancre, 1.08f);
            EditorSceneManager.MarkSceneDirty(scene);
            return;
        }

        throw new InvalidOperationException("Aucune arrivée dégagée devant la caisse de la clé.");
    }

    [MenuItem("Outils/Aaron/Garder les trois destinations du bateau")]
    public static void SimplifierDestinations()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != SceneBateau || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Ouvrir 01_Bateau en mode édition.");

        Transform zones = scene.GetRootGameObjects().Single(objet => objet.name == "Bateau")
            .transform.Find("ZonesTeleportationBateau");
        DesactiverZonesDeCirculation(zones);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    [MenuItem("Outils/Aaron/Mettre à jour les destinations et le fond marin")]
    public static void Appliquer()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != SceneBateau || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Ouvrir 01_Bateau en mode édition.");

        GameObject[] racines = scene.GetRootGameObjects();
        Transform bateau = racines.Single(objet => objet.name == "Bateau").transform;
        Transform zones = bateau.Find("ZonesTeleportationBateau");
        WaterVolume eau = racines.Single(objet => objet.name == "EauJour").GetComponent<WaterVolume>();
        XROrigin rig = racines.SelectMany(objet => objet.GetComponentsInChildren<XROrigin>(true)).Single();
        var modele = zones.Find("PontCentral").GetComponent<TeleportationArea>();

        RetirerTonneau(bateau);
        Degager(bateau, zones, "DestinationOutils", new Vector3(-5.24f, 0f, -2.08f));
        Degager(bateau, zones, "DestinationDepot", new Vector3(-6.194f, 0f, -1.30f));
        Degager(bateau, zones, "PontAvantBabord", new Vector3(-7.20f, 0f, -0.40f));
        Degager(bateau, zones, "PontArriere", new Vector3(-6.82f, 0f, -5.46f));
        AncreNageAaron ancre = InstallerDestinationEau(scene, bateau, eau, rig, modele);
        foreach (BaseTeleportationInteractable cible in zones.GetComponentsInChildren<BaseTeleportationInteractable>())
            InstallerFaisceau(cible, 1.08f);
        InstallerFaisceau(ancre, 1.65f);
        CreerFondProfondAaron.Appliquer(racines.Single(objet => objet.name == "FondMarin"),
            racines.Single(objet => objet.name == "IlesCotieres"), eau.transform.position.y);
        DesactiverZonesDeCirculation(zones);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static void DesactiverZonesDeCirculation(Transform zones)
    {
        foreach (string nom in new[] { "PontArriere", "PontCentral", "PontAvantBabord" })
        {
            GameObject zone = zones.Find(nom).gameObject;
            if (!zone.activeSelf)
                continue;
            Undo.RecordObject(zone, "Retirer un point de circulation");
            zone.SetActive(false);
        }
    }

    private static void RetirerTonneau(Transform bateau)
    {
        foreach (SeauVente seau in bateau.GetComponentsInChildren<SeauVente>(true))
        {
            GameObject racine = PrefabUtility.GetNearestPrefabInstanceRoot(seau.gameObject);
            Undo.DestroyObjectImmediate(racine != null && racine.transform.parent == bateau ? racine : seau.gameObject);
        }

        TableauPrix tableau = bateau.GetComponentInChildren<TableauPrix>();
        if (tableau != null)
        {
            var prix = new SerializedObject(tableau);
            prix.FindProperty("pied").stringValue = "Dépose ton poisson dans la grosse caisse.";
            prix.ApplyModifiedProperties();
        }

        PanneauTutoriel panneau = bateau.GetComponentInChildren<PanneauTutoriel>();
        if (panneau == null)
            return;
        var reglages = new SerializedObject(panneau);
        var etapes = reglages.FindProperty("etapes");
        for (int i = 0; i < etapes.arraySize; i++)
        {
            var texte = etapes.GetArrayElementAtIndex(i).FindPropertyRelative("texte");
            texte.stringValue = texte.stringValue
                .Replace("dans le seau : il est vendu !", "dans la grosse caisse pour le compter dans ton objectif.")
                .Replace("au seau pour le vendre", "à la grosse caisse pour le déposer")
                .Replace("en vendant tes poissons", "en déposant tes poissons dans la caisse");
        }
        reglages.ApplyModifiedProperties();
    }

    private static void Degager(Transform bateau, Transform zones, string nom, Vector3 destination)
    {
        Transform cible = zones.Find(nom);
        Vector3 actuelle = cible.position;
        destination.y = actuelle.y;
        var collidersBateau = bateau.GetComponentsInChildren<Collider>();
        var origine = destination + Vector3.up * 0.24f;
        bool support = Physics.RaycastAll(origine, Vector3.down, 0.31f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            .Any(hit => collidersBateau.Contains(hit.collider) && !hit.collider.transform.IsChildOf(zones) && hit.normal.y > 0.96f);
        bool obstacle = Physics.CheckCapsule(destination + Vector3.up * 0.38f, destination + Vector3.up * 1.56f,
            0.32f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (!support || obstacle)
        {
            Debug.LogWarning($"Le déplacement de {nom} a été ignoré : vérification du dégagement en échec.");
            return;
        }
        Undo.RecordObject(cible, "Éloigner la destination des obstacles");
        cible.position = destination;
        Physics.SyncTransforms();
    }

    private static AncreNageAaron InstallerDestinationEau(Scene scene, Transform bateau, WaterVolume eau,
        XROrigin rig, TeleportationArea modele)
    {
        GameObject objet = scene.GetRootGameObjects().SingleOrDefault(racine => racine.name == "DestinationEau");
        Vector3 echelle = bateau.Find("EchelleBabord").position;
        if (objet == null)
        {
            objet = new GameObject("DestinationEau");
            Undo.RegisterCreatedObjectUndo(objet, "Ajouter le point de nage");
            objet.AddComponent<BoxCollider>();
            objet.AddComponent<AncreNageAaron>();
        }
        var collider = objet.GetComponent<BoxCollider>();
        Undo.RecordObjects(new UnityEngine.Object[] { objet.transform, collider }, "Placer la cible de nage au large");
        objet.transform.SetPositionAndRotation(new Vector3(echelle.x - 4.503f, eau.transform.position.y + 0.065f, echelle.z - 1.054f),
            Quaternion.LookRotation(Vector3.right));
        // La cible est dans le faisceau, au-dessus des crêtes. L’ancre calcule l’arrivée à la surface.
        collider.center = Vector3.up * 1.085f;
        collider.size = new Vector3(0.90f, 0.012f, 0.86f);
        var ancre = objet.GetComponent<AncreNageAaron>();
        ancre.teleportAnchorTransform = objet.transform;
        ancre.teleportationProvider = modele.teleportationProvider;
        ancre.interactionLayers = modele.interactionLayers;
        ancre.teleportTrigger = modele.teleportTrigger;
        ancre.matchOrientation = MatchOrientation.TargetUpAndForward;
        ancre.filterSelectionByHitNormal = true;
        ancre.upNormalToleranceDegrees = modele.upNormalToleranceDegrees;
        ancre.colliders.Clear();
        ancre.colliders.Add(collider);
        var reglages = new SerializedObject(ancre);
        reglages.FindProperty("joueur").objectReferenceValue = rig;
        reglages.FindProperty("eau").objectReferenceValue = eau;
        reglages.ApplyModifiedPropertiesWithoutUndo();
        return ancre;
    }

    private static void InstallerFaisceau(BaseTeleportationInteractable cible, float hauteur)
    {
        var ancien = cible.transform.Find("RepereSol");
        if (ancien != null)
            Undo.DestroyObjectImmediate(ancien.gameObject);
        if (cible.transform.Find("FaisceauBleu") != null)
            return;

        Shader shader = Shader.Find("Aaron/FaisceauTeleportation");
        if (shader == null)
            throw new InvalidOperationException("Shader du faisceau introuvable.");
        Material normal = Materiau("FaisceauBleu", shader, new Color(0.065f, 0.56f, 1f, 0.76f));
        Material vise = Materiau("FaisceauBleuVise", shader, new Color(0.34f, 0.84f, 1f, 1f));
        var objet = new GameObject("FaisceauBleu");
        Undo.RegisterCreatedObjectUndo(objet, "Installer le faisceau bleu");
        objet.transform.SetParent(cible.transform, false);
        Vector3 echelle = cible.transform.lossyScale;
        objet.transform.localScale = new Vector3(0.32f / echelle.x, hauteur / echelle.y, 0.32f / echelle.z);
        objet.AddComponent<MeshFilter>().sharedMesh = MaillageFaisceau();
        var rendu = objet.AddComponent<MeshRenderer>();
        rendu.sharedMaterials = new[] { normal };
        rendu.shadowCastingMode = ShadowCastingMode.Off;
        rendu.receiveShadows = false;
        var etat = new SerializedObject(objet.AddComponent<RepereTeleportation>());
        etat.FindProperty("cible").objectReferenceValue = cible;
        etat.FindProperty("repere").objectReferenceValue = rendu;
        etat.FindProperty("normal").objectReferenceValue = normal;
        etat.FindProperty("vise").objectReferenceValue = vise;
        etat.ApplyModifiedPropertiesWithoutUndo();
        InstallerCercle(cible, objet.GetComponent<RepereTeleportation>());
    }

    private static void InstallerCercle(BaseTeleportationInteractable cible, RepereTeleportation etat)
    {
        if (cible.transform.Find("CercleBleu") != null)
            return;

        const string chemin = Dossier + "CercleTeleportation.mat";
        Material materiau = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (materiau == null)
        {
            materiau = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
                { name = "CercleTeleportation", color = new Color(0.08f, 0.55f, 1f) };
            AssetDatabase.CreateAsset(materiau, chemin);
        }

        Bounds surface = cible.colliders[0].bounds;
        float diametre = Mathf.Clamp(Mathf.Min(surface.size.x, surface.size.z), 0.4f, 0.78f);
        var cercle = new GameObject("CercleBleu");
        Undo.RegisterCreatedObjectUndo(cercle, "Ajouter le cercle bleu");
        cercle.transform.SetParent(cible.transform, false);
        cercle.transform.position = new Vector3(surface.center.x, surface.max.y + 0.012f, surface.center.z);
        Vector3 echelle = cible.transform.lossyScale;
        cercle.transform.localScale = new Vector3(diametre / echelle.x, 1f, diametre / echelle.z);
        cercle.AddComponent<MeshFilter>().sharedMesh = MaillageCercle();
        var rendu = cercle.AddComponent<MeshRenderer>();
        rendu.sharedMaterial = materiau;
        rendu.shadowCastingMode = ShadowCastingMode.Off;
        var reglages = new SerializedObject(etat);
        reglages.FindProperty("cercleRepos").objectReferenceValue = rendu;
        reglages.ApplyModifiedProperties();
        var faisceau = etat.GetComponent<MeshRenderer>();
        Undo.RecordObject(faisceau, "Masquer le faisceau au repos");
        faisceau.enabled = false;
    }

    private static Mesh MaillageCercle()
    {
        const string chemin = Dossier + "MaillageCercleTeleportation.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
        if (mesh != null)
            return mesh;

        const int segments = 48;
        var points = new Vector3[segments * 2];
        var indices = new int[segments * 6];
        for (int i = 0; i < segments; i++)
        {
            float angle = 2f * Mathf.PI * i / segments;
            Vector3 rayon = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            int a = i * 2;
            int b = (i + 1) % segments * 2;
            points[a] = rayon * 0.5f;
            points[a + 1] = rayon * 0.40f;
            int j = i * 6;
            indices[j] = a; indices[j + 1] = a + 1; indices[j + 2] = b;
            indices[j + 3] = b; indices[j + 4] = a + 1; indices[j + 5] = b + 1;
        }
        mesh = new Mesh { name = "MaillageCercleTeleportation", vertices = points, triangles = indices };
        mesh.RecalculateNormals();
        AssetDatabase.CreateAsset(mesh, chemin);
        return mesh;
    }

    private static Material Materiau(string nom, Shader shader, Color couleur)
    {
        string chemin = Dossier + nom + ".mat";
        Material materiau = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (materiau != null)
            return materiau;
        materiau = new Material(shader) { name = nom };
        materiau.SetColor("_Teinte", couleur);
        AssetDatabase.CreateAsset(materiau, chemin);
        return materiau;
    }

    private static Mesh MaillageFaisceau()
    {
        const string chemin = Dossier + "MaillageFaisceau.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
        if (mesh != null)
            return mesh;

        const int faces = 20;
        var sommets = new Vector3[faces * 2];
        var normales = new Vector3[sommets.Length];
        var uv = new Vector2[sommets.Length];
        var triangles = new int[faces * 6];
        for (int i = 0; i < faces; i++)
        {
            float angle = i * Mathf.PI * 2f / faces;
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            sommets[i * 2] = direction * 0.50f;
            sommets[i * 2 + 1] = direction * 0.31f + Vector3.up;
            normales[i * 2] = normales[i * 2 + 1] = direction;
            uv[i * 2 + 1] = Vector2.up;
            int a = i * 2;
            int b = ((i + 1) % faces) * 2;
            int j = i * 6;
            triangles[j] = a; triangles[j + 1] = a + 1; triangles[j + 2] = b;
            triangles[j + 3] = b; triangles[j + 4] = a + 1; triangles[j + 5] = b + 1;
        }
        mesh = new Mesh { name = "MaillageFaisceau", vertices = sommets, normals = normales, uv = uv, triangles = triangles };
        AssetDatabase.CreateAsset(mesh, chemin);
        return mesh;
    }
}
