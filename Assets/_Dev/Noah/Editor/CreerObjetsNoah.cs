using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Menu Outils → Noah. Construit les prefabs (canne, arc, flèche) et les place sur le cube de la scène ouverte.
/// L'arc et les flèches utilisent les modèles du pack « Free medieval weapons » (trouvé n'importe où dans Assets).
/// Relancer un menu remplace l'ancienne version.
/// </summary>
public static class CreerObjetsNoah
{
    const string DossierPrefabs = "Assets/_Projet/Prefabs/Objets";
    const string DossierMateriaux = "Assets/_Projet/Materials/Objets";
    const string DossierPack = "Free medieval weapons";
    const float DessusCube = 1f; // le cube de Noah_Test est à (0, 0.5, 2), taille 1

    [MenuItem("Outils/Noah/Tout recréer (canne + arc + flèches)")]
    static void ToutCreer()
    {
        CreerCanne();
        CreerArc();
        CreerFleches();
    }

    // =====================================================================
    // Canne à pêche (formes simples)
    // =====================================================================

    [MenuItem("Outils/Noah/Créer canne à pêche")]
    static void CreerCanne()
    {
        Supprimer("CanneAPeche");

        var matManche = Materiau("Canne_Manche", Lit, new Color(0.40f, 0.24f, 0.12f));
        var matTige = Materiau("Canne_Tige", Unlit, new Color(0.10f, 0.10f, 0.10f));
        var matMoulinet = Materiau("Canne_Moulinet", Lit, new Color(0.7f, 0.7f, 0.75f));
        var matFlotteur = Materiau("Canne_Flotteur", Lit, new Color(0.9f, 0.1f, 0.1f));
        var matLigne = Materiau("Canne_Ligne", Unlit, Color.white);

        // Origine = centre du manche. La canne pointe vers +Z.
        var racine = new GameObject("CanneAPeche");
        var t = racine.transform;

        var manche = Forme(PrimitiveType.Cylinder, "Manche", t, Vector3.zero, new Vector3(90, 0, 0),
            new Vector3(0.035f, 0.15f, 0.035f), matManche);
        var colliderManche = manche.AddComponent<BoxCollider>(); // une boîte ne roule pas

        var baseTige = Vide("BaseTige", t, new Vector3(0, 0, 0.15f));
        var bout = Vide("Bout", t, new Vector3(0, 0, 1.95f));
        var pointDePrise = Vide("PointDePrise", t, new Vector3(0, 0, -0.05f));

        // Tige dessinée avec un LineRenderer pour pouvoir plier.
        var tige = Ligne("Tige", t, matTige, 0.014f, 0.004f, baseTige.localPosition, bout.localPosition);

        // Moulinet sous le manche, manivelle du côté gauche (-X).
        Forme(PrimitiveType.Sphere, "Moulinet", t, new Vector3(0, -0.06f, 0.1f), Vector3.zero,
            new Vector3(0.05f, 0.06f, 0.06f), matMoulinet);
        var axe = Vide("AxeManivelle", t, new Vector3(-0.035f, -0.06f, 0.1f));
        Forme(PrimitiveType.Cube, "Bras", axe, new Vector3(-0.004f, 0.025f, 0), Vector3.zero,
            new Vector3(0.006f, 0.05f, 0.008f), matMoulinet);
        Forme(PrimitiveType.Cylinder, "Poignee", axe, new Vector3(-0.014f, 0.05f, 0), new Vector3(0, 0, 90),
            new Vector3(0.016f, 0.012f, 0.016f), matManche);

        var zone = Vide("ZoneManivelle", t, new Vector3(-0.06f, -0.06f, 0.1f));
        var colliderZone = zone.gameObject.AddComponent<SphereCollider>();
        colliderZone.radius = 0.04f;
        var interactableZone = zone.gameObject.AddComponent<XRSimpleInteractable>();
        interactableZone.colliders.Clear();
        interactableZone.colliders.Add(colliderZone);

        var flotteur = Forme(PrimitiveType.Sphere, "Flotteur", t, bout.localPosition + Vector3.down * 0.5f,
            Vector3.zero, Vector3.one * 0.05f, matFlotteur);
        flotteur.AddComponent<SphereCollider>();
        var rbFlotteur = flotteur.AddComponent<Rigidbody>();
        rbFlotteur.mass = 0.05f;
        rbFlotteur.linearDamping = 0.3f;
        rbFlotteur.interpolation = RigidbodyInterpolation.Interpolate;
        rbFlotteur.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        var ligne = Ligne("Ligne", t, matLigne, 0.003f, 0.003f, bout.localPosition, flotteur.transform.localPosition);

        Attrapable(racine, 0.5f, pointDePrise, colliderManche);

        var canne = racine.AddComponent<CanneAPeche>();
        canne.baseTige = baseTige;
        canne.bout = bout;
        canne.flotteur = rbFlotteur;
        canne.ligne = ligne;
        canne.tige = tige;
        canne.zoneManivelle = interactableZone;
        canne.axeManivelle = axe;

        // Sur le cube, côté droit, à l'envers (moulinet vers le haut) pour qu'elle reste stable.
        Placer(racine, "CanneAPeche", new Vector3(0.4f, DessusCube + 0.0175f, 1.65f), Quaternion.Euler(0, 0, 180));
    }

    // =====================================================================
    // Arc (modèle « Wooden Bow »)
    // =====================================================================

    [MenuItem("Outils/Noah/Créer arc")]
    static void CreerArc()
    {
        var prefabPack = TrouverDansPack<GameObject>("Wooden Bow", "Prefab");
        if (prefabPack == null) return;

        Supprimer("Arc");
        var racine = new GameObject("Arc");
        var t = racine.transform;

        // Dans le modèle, le tir est vers +X : on le tourne pour que le tir soit vers +Z.
        var visuel = AjouterVisuel(prefabPack, t, Quaternion.Euler(0, -90, 0), MateriauPack("Arc_Modele", "Wooden Bow_1_Wooden Bow_1"));
        var peau = visuel.GetComponentInChildren<SkinnedMeshRenderer>();
        if (peau == null || peau.sharedMesh == null)
        {
            Object.DestroyImmediate(racine);
            Debug.LogError("Le mesh de l'arc est manquant. Réimporte le pack en cochant le fichier .fbx de l'arc (dossier Models).");
            return;
        }
        peau.updateWhenOffscreen = true; // la corde bouge avec un os

        // La poignée (os WB.main) devient l'origine de l'arc.
        Transform Os(string nom) => visuel.GetComponentsInChildren<Transform>().First(o => o.name == nom);
        visuel.transform.localPosition = -t.InverseTransformPoint(Os("WB.main").position);

        var colliderPoignee = racine.AddComponent<BoxCollider>();
        colliderPoignee.center = new Vector3(0, 0, 0.01f);
        colliderPoignee.size = new Vector3(0.04f, 0.15f, 0.05f);

        var arc = racine.AddComponent<Arc>();
        arc.attacheHaut = t.InverseTransformPoint(Os("WB.top.horn").position);
        arc.attacheBas = t.InverseTransformPoint(Os("WB.down.horn").position);
        arc.osCorde = Os("WB.string");
        arc.encocheRepos = t.InverseTransformPoint(arc.osCorde.position);
        arc.corde = Ligne("Corde", t, Materiau("Arc_Corde", Unlit, new Color(0.95f, 0.95f, 0.9f)), 0.003f, 0.003f,
            arc.attacheHaut, arc.encocheRepos, arc.attacheBas);

        Attrapable(racine, 1f, Vide("PointDePrise", t, Vector3.zero), colliderPoignee);

        // Couché à plat sur le cube, au milieu : branches vers l'avant (+Z), tir vers la droite (+X).
        Placer(racine, "Arc", new Vector3(0.1f, DessusCube + 0.022f, 2f), Quaternion.LookRotation(Vector3.right, Vector3.forward));
    }

    // =====================================================================
    // Flèches (modèle « Arrow »)
    // =====================================================================

    [MenuItem("Outils/Noah/Créer flèches")]
    static void CreerFleches()
    {
        var prefabPack = TrouverDansPack<GameObject>("Arrow", "Prefab");
        if (prefabPack == null) return;

        Supprimer("Fleche");
        var racine = new GameObject("Fleche");
        var t = racine.transform;

        // Dans le modèle, la pointe est vers +Y : on la tourne vers +Z, puis on centre la flèche.
        var visuel = AjouterVisuel(prefabPack, t, Quaternion.Euler(90, 0, 0), MateriauPack("Fleche_Modele", "Arrows_Arrows"));
        var bornes = BornesLocales(t);
        visuel.transform.localPosition = -bornes.center;

        float demiLongueur = bornes.extents.z;
        var queue = Vide("Queue", t, new Vector3(0, 0, -demiLongueur));
        var pointDePrise = Vide("PointDePrise", t, new Vector3(0, 0, -demiLongueur + 0.08f));

        var collider = racine.AddComponent<BoxCollider>();
        collider.size = new Vector3(Mathf.Max(bornes.size.x, 0.02f), Mathf.Max(bornes.size.y, 0.02f), bornes.size.z);

        var rb = Attrapable(racine, 0.05f, pointDePrise, collider).GetComponent<Rigidbody>();
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        racine.AddComponent<Fleche>().queue = queue;

        var prefab = PrefabUtility.SaveAsPrefabAsset(racine, $"{DossierPrefabs}/Fleche.prefab");
        Object.DestroyImmediate(racine);

        // 5 flèches alignées sur le cube, côté gauche, queue vers le joueur.
        for (int i = 0; i < 5; i++)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = $"Fleche_{i + 1}";
            instance.transform.SetPositionAndRotation(
                new Vector3(-0.4f + i * 0.08f, DessusCube + collider.size.y / 2f + 0.001f, 2f), Quaternion.identity);
            Undo.RegisterCreatedObjectUndo(instance, "Créer flèches");
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    // =====================================================================
    // Outils
    // =====================================================================

    static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");
    static Shader Unlit => Shader.Find("Universal Render Pipeline/Unlit");

    /// Trouve un asset du pack par son nom exact, peu importe où le pack est rangé.
    static T TrouverDansPack<T>(string nom, string type) where T : Object
    {
        string chemin = AssetDatabase.FindAssets($"{nom} t:{type}")
            .Select(AssetDatabase.GUIDToAssetPath)
            .FirstOrDefault(c => c.Contains($"/{DossierPack}/") && Path.GetFileNameWithoutExtension(c) == nom);
        if (chemin == null && type == "Prefab")
            Debug.LogError($"« {nom} » introuvable : importe le pack « {DossierPack} » depuis l'Asset Store.");
        return chemin == null ? null : AssetDatabase.LoadAssetAtPath<T>(chemin);
    }

    /// Copie du prefab du pack, sans lien avec lui, avec nos matériaux URP et sans collider ni Animator.
    static GameObject AjouterVisuel(GameObject prefabPack, Transform parent, Quaternion rotation, Material mat)
    {
        var visuel = (GameObject)PrefabUtility.InstantiatePrefab(prefabPack, parent);
        PrefabUtility.UnpackPrefabInstance(visuel, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        visuel.name = "Visuel";
        visuel.transform.localPosition = Vector3.zero;
        visuel.transform.localRotation = rotation;
        foreach (var c in visuel.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(c);
        foreach (var c in visuel.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        foreach (var r in visuel.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
        return visuel;
    }

    /// Les matériaux du pack utilisent le shader Standard (rose en URP) : on refait un matériau URP avec ses textures.
    static Material MateriauPack(string nom, string prefixeTextures)
    {
        var mat = Materiau(nom, Lit, Color.white);
        void Texture(string suffixe, string propriete, string motCle)
        {
            var tex = TrouverDansPack<Texture2D>($"{prefixeTextures}_{suffixe}", "Texture2D");
            if (tex == null) return;
            mat.SetTexture(propriete, tex);
            if (motCle != null) mat.EnableKeyword(motCle);
        }
        Texture("AlbedoTransparency", "_BaseMap", null);
        Texture("Normal", "_BumpMap", "_NORMALMAP");
        Texture("MetallicSmoothness", "_MetallicGlossMap", "_METALLICSPECGLOSSMAP");
        Texture("AO", "_OcclusionMap", "_OCCLUSIONMAP");
        return mat;
    }

    /// Boîte englobante des renderers, dans le repère de « racine » (qui doit être à l'origine).
    static Bounds BornesLocales(Transform racine)
    {
        var renderers = racine.GetComponentsInChildren<Renderer>();
        var bornes = renderers[0].bounds;
        foreach (var r in renderers) bornes.Encapsulate(r.bounds);
        return bornes;
    }

    static XRGrabInteractable Attrapable(GameObject racine, float masse, Transform pointDePrise, Collider collider)
    {
        var rb = racine.AddComponent<Rigidbody>();
        rb.mass = masse;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        var grab = racine.AddComponent<XRGrabInteractable>();
        grab.attachTransform = pointDePrise;
        grab.colliders.Clear();
        grab.colliders.Add(collider); // seul ce collider permet de prendre l'objet
        return grab;
    }

    /// Supprime les objets à la racine de la scène dont le nom commence par « debut ».
    static void Supprimer(string debut)
    {
        foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name.StartsWith(debut))
                Undo.DestroyObjectImmediate(go);
    }

    static void Placer(GameObject racine, string nom, Vector3 position, Quaternion rotation)
    {
        string chemin = $"{DossierPrefabs}/{nom}.prefab";
        var instance = PrefabUtility.SaveAsPrefabAssetAndConnect(racine, chemin, InteractionMode.UserAction);
        instance.transform.SetPositionAndRotation(position, rotation);
        Undo.RegisterCreatedObjectUndo(instance, "Créer " + nom);
        Selection.activeGameObject = instance;
        EditorSceneManager.MarkSceneDirty(instance.scene);
        Debug.Log($"Créé : {chemin}");
    }

    static Transform Vide(string nom, Transform parent, Vector3 position)
    {
        var go = new GameObject(nom);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        return go.transform;
    }

    /// Forme primitive sans collider (on ajoute les colliders voulus à part).
    static GameObject Forme(PrimitiveType type, string nom, Transform parent, Vector3 position,
        Vector3 rotation, Vector3 echelle, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = nom;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localEulerAngles = rotation;
        go.transform.localScale = echelle;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static LineRenderer Ligne(string nom, Transform parent, Material mat, float largeurDebut, float largeurFin,
        params Vector3[] points)
    {
        var go = new GameObject(nom);
        go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.sharedMaterial = mat;
        lr.widthCurve = new AnimationCurve(new Keyframe(0f, largeurDebut), new Keyframe(1f, largeurFin));
        lr.numCapVertices = 2;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.positionCount = points.Length;
        lr.SetPositions(points);
        return lr;
    }

    static Material Materiau(string nom, Shader shader, Color couleur)
    {
        if (!AssetDatabase.IsValidFolder(DossierMateriaux))
            AssetDatabase.CreateFolder("Assets/_Projet/Materials", "Objets");

        string chemin = $"{DossierMateriaux}/{nom}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, chemin);
        }
        mat.shader = shader;
        mat.SetColor("_BaseColor", couleur);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
