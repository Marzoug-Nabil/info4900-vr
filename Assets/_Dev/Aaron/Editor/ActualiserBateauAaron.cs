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
