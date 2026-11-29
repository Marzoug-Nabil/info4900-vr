using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Menu Outils > Issa > Créer la bouteille d'oxygène et la montre :
//  - CaisseBouteille.prefab : caisse en bois avec la bouteille d'oxygène à vendre dessus (BouteilleOxygene, 200 $).
//  - MontrePlongee.prefab : montre du poignet gauche (MontrePlongee), visible une fois la bouteille achetée.
//  - Dans 01_Bateau (pont avant surélevé) : 3 bases de téléportation copiées de DestinationOutils (Aaron),
//    une en haut de chaque escalier et une devant la caisse ; la caisse ; la montre.
// L'outil fait foi : pour changer un réglage, le changer ici puis relancer le menu.
public static class CreerBouteilleIssa
{
    const string Dossier = "Assets/_Projet/Prefabs/Objets";
    const string CheminCaisse = Dossier + "/CaisseBouteille.prefab";
    const string CheminMontre = Dossier + "/MontrePlongee.prefab";

    // Pont avant surélevé de 01_Bateau (mesuré dans la scène). La proue est vers +Z.
    const float HauteurPont = 3.53f;
    static readonly Vector3 PositionCaisse = new Vector3(-7.4f, HauteurPont, 4.6f);
    static readonly (string nom, Vector3 position, float cap)[] Bases =
    {
        ("DestinationEscalierBabord", new Vector3(-8.38f, HauteurPont, 1.56f), 0f),
        ("DestinationEscalierTribord", new Vector3(-4.87f, HauteurPont, 1.35f), 0f),
        ("DestinationBouteille", new Vector3(-7.4f, HauteurPont, 3.75f), 0f), // face à la caisse
    };

    [MenuItem("Outils/Issa/Créer la bouteille d'oxygène et la montre")]
    static void Creer()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Quitter le mode Play d'abord."); return; }
        GameObject caisse = ConstruireCaisse();
        GameObject montre = ConstruireMontre();
        if (caisse == null || montre == null) return;
        Placer(caisse, montre);
    }

    // ---------- Caisse + bouteille ----------

    static GameObject ConstruireCaisse()
    {
        var bois = AssetDatabase.LoadAssetAtPath<Material>(Dossier + "/Mat_CrochetBois.mat");
        var metal = AssetDatabase.LoadAssetAtPath<Material>(Dossier + "/Mat_CrochetMetal.mat");
        if (bois == null || metal == null) { Debug.LogError("Matériaux du crochet introuvables (Outils > Nabil > 16)."); return null; }
        Material jaune = Materiau(Dossier + "/Mat_BouteilleJaune.mat", new Color(0.95f, 0.75f, 0.1f), 0.3f, 0.6f);

        var racine = new GameObject("CaisseBouteille");

        // Caisse simple : un bloc de bois (son collider sert de support) et deux planches de décor.
        const float h = 0.4f;
        Piece(PrimitiveType.Cube, "Caisse", racine.transform, new Vector3(0f, h / 2f, 0f), Quaternion.identity, new Vector3(0.5f, h, 0.5f), bois, true);
        Piece(PrimitiveType.Cube, "Planche", racine.transform, new Vector3(0f, h * 0.3f, -0.255f), Quaternion.identity, new Vector3(0.52f, 0.06f, 0.02f), bois, false);
        Piece(PrimitiveType.Cube, "Planche", racine.transform, new Vector3(0f, h * 0.75f, -0.255f), Quaternion.identity, new Vector3(0.52f, 0.06f, 0.02f), bois, false);

        // Bouteille debout sur la caisse : corps jaune, dôme, robinet.
        var bouteille = new GameObject("BouteilleOxygene");
        bouteille.transform.SetParent(racine.transform, false);
        bouteille.transform.localPosition = new Vector3(0f, h, 0f);
        const float r = 0.09f, corps = 0.5f;
        Piece(PrimitiveType.Cylinder, "Corps", bouteille.transform, new Vector3(0f, corps / 2f, 0f), Quaternion.identity, new Vector3(2f * r, corps / 2f, 2f * r), jaune, false);
        Piece(PrimitiveType.Sphere, "Dome", bouteille.transform, new Vector3(0f, corps, 0f), Quaternion.identity, new Vector3(2f * r, 1.2f * r, 2f * r), jaune, false);
        Piece(PrimitiveType.Cylinder, "Robinet", bouteille.transform, new Vector3(0f, corps + 0.07f, 0f), Quaternion.identity, new Vector3(0.04f, 0.03f, 0.04f), metal, false);
        Piece(PrimitiveType.Cylinder, "Molette", bouteille.transform, new Vector3(0f, corps + 0.1f, 0f), Quaternion.identity, new Vector3(0.07f, 0.008f, 0.07f), metal, false);

        var zone = bouteille.AddComponent<CapsuleCollider>();
        zone.center = new Vector3(0f, (corps + 0.12f) / 2f, 0f);
        zone.height = corps + 0.12f;
        zone.radius = r;
        var rb = bouteille.AddComponent<Rigidbody>();
        rb.isKinematic = true; // reste posée sur la caisse
        rb.useGravity = false;
        var grab = bouteille.AddComponent<XRGrabInteractable>();
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grab.throwOnDetach = false;

        // Prix au-dessus : même texte que le montant de la caisse et du filet.
        var prix = new GameObject("Prix");
        prix.transform.SetParent(bouteille.transform, false);
        prix.transform.localPosition = new Vector3(0f, corps + 0.3f, 0f);
        var tmp = prix.AddComponent<TextMeshPro>();
        tmp.text = "200 $";
        tmp.fontSize = 0.8f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(1.5f, 0.4f);

        var script = bouteille.AddComponent<BouteilleOxygene>();
        var so = new SerializedObject(script);
        so.FindProperty("texte").objectReferenceValue = tmp;
        so.FindProperty("prix").intValue = 200;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(racine, CheminCaisse);
        Object.DestroyImmediate(racine);
        return prefab;
    }

    // ---------- Montre ----------

    static GameObject ConstruireMontre()
    {
        Material noir = Materiau(Dossier + "/Mat_MontreNoir.mat", new Color(0.08f, 0.08f, 0.1f), 0f, 0.7f);
        Material orange = Materiau(Dossier + "/Mat_MontreOrange.mat", new Color(1f, 0.45f, 0.05f), 0.2f, 0.6f);

        // Repère : Z rentre dans le poignet, Y = « midi ». Le cadran est visible depuis -Z (hors de la main).
        var racine = new GameObject("MontrePlongee");
        var visuel = new GameObject("Visuel");
        visuel.transform.SetParent(racine.transform, false);
        Quaternion aplat = Quaternion.Euler(90f, 0f, 0f); // axe des cylindres le long de Z
        Piece(PrimitiveType.Cube, "Bracelet", visuel.transform, new Vector3(0f, 0f, 0.004f), Quaternion.identity, new Vector3(0.024f, 0.08f, 0.006f), noir, false);
        // (un cylindre Unity fait 2 × son échelle en hauteur : 0,002 → 4 mm d'épaisseur)
        Piece(PrimitiveType.Cylinder, "Lunette", visuel.transform, Vector3.zero, aplat, new Vector3(0.046f, 0.002f, 0.046f), orange, false);
        Piece(PrimitiveType.Cylinder, "Cadran", visuel.transform, new Vector3(0f, 0f, -0.0008f), aplat, new Vector3(0.038f, 0.002f, 0.038f), noir, false);

        var texte = new GameObject("Temps");
        texte.transform.SetParent(visuel.transform, false);
        texte.transform.localPosition = new Vector3(0f, 0f, -0.0035f); // juste devant le cadran
        var tmp = texte.AddComponent<TextMeshPro>();
        tmp.text = "2:30";
        tmp.fontSize = 0.13f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(0.04f, 0.02f);

        var script = racine.AddComponent<MontrePlongee>();
        var so = new SerializedObject(script);
        so.FindProperty("texte").objectReferenceValue = tmp;
        so.FindProperty("visuel").objectReferenceValue = visuel;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(racine, CheminMontre);
        Object.DestroyImmediate(racine);
        return prefab;
    }

    static void Piece(PrimitiveType type, string nom, Transform parent, Vector3 position, Quaternion rotation, Vector3 echelle, Material mat, bool garderCollider)
    {
        GameObject piece = GameObject.CreatePrimitive(type);
        piece.name = nom;
        if (!garderCollider) Object.DestroyImmediate(piece.GetComponent<Collider>());
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = position;
        piece.transform.localRotation = rotation;
        piece.transform.localScale = echelle;
        piece.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static Material Materiau(string chemin, Color couleur, float metallique, float lisse)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", couleur);
        m.SetFloat("_Metallic", metallique);
        m.SetFloat("_Smoothness", lisse);
        AssetDatabase.CreateAsset(m, chemin);
        return m;
    }

    // ---------- Placement dans 01_Bateau ----------

    static void Placer(GameObject prefabCaisse, GameObject prefabMontre)
    {
        var scene = EditorSceneManager.GetActiveScene();
        GameObject modele = GameObject.Find("DestinationOutils");
        GameObject bateau = GameObject.Find("Bateau");
        if (modele == null || bateau == null)
        {
            Debug.LogError("[Issa] Ouvrir 01_Bateau : base DestinationOutils (Aaron) ou Bateau introuvable.");
            return;
        }

        // Bases : copies exactes de celle d'Aaron (même parent, mêmes réglages, même faisceau bleu).
        foreach (var (nom, position, cap) in Bases)
        {
            Transform existante = modele.transform.parent.Find(nom);
            GameObject copie = existante != null ? existante.gameObject : Object.Instantiate(modele, modele.transform.parent);
            if (existante == null) Undo.RegisterCreatedObjectUndo(copie, "Base " + nom);
            copie.name = nom;
            copie.transform.SetPositionAndRotation(position + Vector3.up * 0.01f, Quaternion.Euler(0f, cap, 0f));
        }

        // Caisse de la bouteille, attachée au bateau ; le joueur arrive par l'arrière (-Z).
        GameObject caisse = Instance(prefabCaisse, "CaisseBouteille", bateau.transform);
        caisse.transform.SetPositionAndRotation(PositionCaisse, Quaternion.identity); // planches (côté -Z) vers le joueur
        caisse.transform.localScale = Vector3.one / bateau.transform.lossyScale.x; // taille réelle malgré l'échelle du bateau

        Instance(prefabMontre, "MontrePlongee", null);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Issa] Bouteille d'oxygène, montre et 3 bases placées dans {scene.path}.");
    }

    // Réutilise l'objet déjà placé par un lancement précédent, sinon en crée un.
    static GameObject Instance(GameObject prefab, string nom, Transform parent)
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == nom && PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) == prefab)
                return t.gameObject;

        var objet = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        objet.name = nom;
        Undo.RegisterCreatedObjectUndo(objet, "Placer " + nom);
        return objet;
    }
}
