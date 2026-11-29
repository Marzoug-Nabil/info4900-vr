using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Menu Outils → Noah. Construit les prefabs (canne, arc, flèche) et les place appuyés contre le mur de la scène
/// ouverte (objet « Mur » ou « Cube »). Ils restent en place jusqu'à ce qu'on les prenne (RestePose).
/// L'arc et les flèches utilisent les modèles du pack « Free medieval weapons » (trouvé n'importe où dans Assets).
/// Relancer un menu remplace l'ancienne version.
/// </summary>
public static class CreerObjetsNoah
{
    const string DossierPrefabs = "Assets/_Projet/Prefabs/Objets";
    const string DossierMateriaux = "Assets/_Projet/Materials/Objets";
    const string DossierModeles = "Assets/_Projet/Models/Objets";
    const string DossierPack = "Free medieval weapons";
    const int NombreFleches = 10;

    [MenuItem("Outils/Noah/Tout recréer (canne + arc + flèches)")]
    static void ToutCreer()
    {
        CreerCanne();
        CreerArc();
        CreerFleches();
    }

    // =====================================================================
    // Canne à pêche (modèles Blender : Models/Objets/Canne_Modele.fbx et Flotteur_Modele.fbx)
    // =====================================================================

    [MenuItem("Outils/Noah/Créer canne à pêche")]
    static void CreerCanne()
    {
        var modeleCanne = ChargerModele("Canne_Modele");
        var modeleFlotteur = ChargerModele("Flotteur_Modele");
        if (modeleCanne == null || modeleFlotteur == null) return;

        Supprimer("CanneAPeche");

        var bois = AssetDatabase.LoadAssetAtPath<Texture2D>($"{DossierModeles}/Bois.png");
        var boisTige = AssetDatabase.LoadAssetAtPath<Texture2D>($"{DossierModeles}/Bois_Tige.png");

        var matManche = MateriauLit("Canne_Manche", Color.white, 0f, 0.45f, bois);
        var matTige = Materiau("Canne_Tige", Unlit, new Color(0.85f, 0.85f, 0.85f), boisTige);
        matTige.SetTextureScale("_BaseMap", new Vector2(1f, 0.2f)); // quelques veines sur la largeur
        var matLigne = Materiau("Canne_Ligne", Unlit, Color.white);

        // Matériaux du FBX (noms donnés dans Blender) → nos matériaux URP.
        var materiaux = new Dictionary<string, Material>
        {
            { "Wood", matManche },
            { "RodMetal", MateriauLit("Canne_Metal", new Color(0.55f, 0.56f, 0.58f), 1f, 0.7f) },
            { "ReelBody", MateriauLit("Canne_Moulinet", new Color(0.05f, 0.05f, 0.06f), 0.8f, 0.65f) },
            { "ReelAccent", MateriauLit("Canne_Accent", new Color(0.8f, 0.55f, 0.2f), 1f, 0.7f) },
            { "FishingLine", MateriauLit("Canne_Bobine", new Color(0.75f, 0.85f, 0.7f), 0f, 0.5f) },
            { "BobberRed", MateriauLit("Canne_Flotteur", new Color(0.85f, 0.05f, 0.04f), 0f, 0.75f) },
            { "BobberWhite", MateriauLit("Canne_FlotteurBlanc", new Color(0.92f, 0.92f, 0.9f), 0f, 0.75f) },
            { "HookMetal", MateriauLit("Canne_Hamecon", new Color(0.25f, 0.26f, 0.28f), 1f, 0.7f) },
        };

        // Origine = point de prise (juste derrière le porte-moulinet). La canne pointe vers +Z, moulinet en dessous.
        var racine = new GameObject("CanneAPeche");
        var t = racine.transform;

        var visuel = AjouterModele(modeleCanne, t, materiaux);
        Transform Trouver(string nom) => visuel.GetComponentsInChildren<Transform>(true).First(o => o.name == nom);
        var repPrise = Trouver("Repere_Prise");
        var repBout = Trouver("Repere_Bout");
        var moulinet = Trouver("Moulinet");

        // Oriente le modèle avec ses repères, peu importe les axes d'export du FBX.
        Vector3 avant = repBout.position - repPrise.position;
        Vector3 haut = Vector3.ProjectOnPlane(repPrise.position - moulinet.position, avant);
        visuel.transform.rotation = Quaternion.Inverse(Quaternion.LookRotation(avant, haut)) * visuel.transform.rotation;
        visuel.transform.position -= repPrise.position;

        var manche = Trouver("Manche");
        var colliderManche = manche.gameObject.AddComponent<BoxCollider>(); // une boîte ne roule pas

        var baseTige = Vide("BaseTige", t, t.InverseTransformPoint(Trouver("Repere_BaseTige").position));
        var bout = Vide("Bout", t, t.InverseTransformPoint(repBout.position));
        var pointDePrise = Vide("PointDePrise", t, Vector3.zero);
        foreach (var rep in visuel.GetComponentsInChildren<Transform>(true).Where(o => o.name.StartsWith("Repere_")).ToArray())
            Object.DestroyImmediate(rep.gameObject);

        // Tige dessinée avec un LineRenderer pour pouvoir plier (même épaisseur que la tige du modèle).
        var tige = Ligne("Tige", t, matTige, 0.021f, 0.0056f, baseTige.localPosition, bout.localPosition);
        tige.textureMode = LineTextureMode.Stretch;

        // Anneaux : enfants directs de la canne, le script les déplace avec la flexion.
        var anneaux = visuel.GetComponentsInChildren<Transform>(true)
            .Where(o => o.name.StartsWith("Anneau_")).OrderBy(o => t.InverseTransformPoint(o.position).z).ToArray();
        foreach (var a in anneaux) a.SetParent(t, true);

        // Manivelle : l'axe tourne autour de son X local. « cote » = côté de la canne où elle se trouve (+1 ou -1).
        var manivelle = Trouver("Manivelle");
        var axe = Vide("AxeManivelle", t, t.InverseTransformPoint(manivelle.position));
        float cote = Mathf.Sign(axe.localPosition.x);
        var bornesManivelle = manivelle.GetComponent<Renderer>().bounds; // la racine est à l'origine
        manivelle.SetParent(axe, true);

        // Centre de la poignée : au bout du bras (≈ 2 × le centre du bras), un peu avant l'extrémité extérieure.
        Vector3 versBras = bornesManivelle.center - axe.position;
        versBras.x = 0f;
        var poignee = Vide("Poignee", axe, Vector3.zero);
        poignee.position = new Vector3(
            cote > 0 ? bornesManivelle.max.x - 0.012f : bornesManivelle.min.x + 0.012f,
            axe.position.y + versBras.y * 1.85f, axe.position.z + versBras.z * 1.85f);

        // Repères des mains sur la poignée : doigts vers le moulinet, dos de la main vers la canne.
        var repereMains = Vide("MainsManivelle", t, t.InverseTransformPoint(poignee.position));
        Vector3 versMoulinet = new Vector3(-cote, 0f, 0f);
        var repereDroite = Vide("MainDroite", repereMains, Vector3.zero);
        repereDroite.localRotation = Quaternion.LookRotation(Vector3.Cross(versMoulinet, Vector3.up), Vector3.up);
        var repereGauche = Vide("MainGauche", repereMains, Vector3.zero);
        repereGauche.localRotation = Quaternion.LookRotation(-Vector3.Cross(versMoulinet, Vector3.up), Vector3.up);

        var zone = Vide("ZoneManivelle", t, axe.localPosition + new Vector3(cote * 0.035f, 0, 0));
        var colliderZone = zone.gameObject.AddComponent<SphereCollider>();
        colliderZone.radius = 0.065f; // couvre le cercle de la poignée
        var interactableZone = zone.gameObject.AddComponent<XRSimpleInteractable>();
        interactableZone.colliders.Clear();
        interactableZone.colliders.Add(colliderZone);

        // Flotteur rouge et blanc, avec bas de ligne, plomb et hameçon (sans collider).
        var flotteur = new GameObject("Flotteur");
        flotteur.transform.SetParent(t, false);
        flotteur.transform.localPosition = bout.localPosition + Vector3.down * 0.5f;
        var visuelFlotteur = AjouterModele(modeleFlotteur, flotteur.transform, materiaux);
        // L'hameçon pend sous le flotteur : le centre des bornes est donc sous l'origine.
        Vector3 versHaut = flotteur.transform.position - BornesLocales(flotteur.transform).center;
        visuelFlotteur.transform.rotation = Quaternion.FromToRotation(versHaut, Vector3.up) * visuelFlotteur.transform.rotation;
        flotteur.AddComponent<SphereCollider>().radius = 0.022f;
        var rbFlotteur = flotteur.AddComponent<Rigidbody>();
        rbFlotteur.freezeRotation = true; // reste debout, l'hameçon vers le bas
        rbFlotteur.mass = 0.05f;
        rbFlotteur.linearDamping = 0.3f;
        rbFlotteur.interpolation = RigidbodyInterpolation.Interpolate;
        rbFlotteur.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        var ligne = Ligne("Ligne", t, matLigne, 0.003f, 0.003f, bout.localPosition, flotteur.transform.localPosition);

        // Point de prise : la canne suit l'axe de la poignée de la main (Z) et le moulinet (-Y de la canne)
        // est du côté des doigts, sous la main, comme une vraie canne.
        pointDePrise.localRotation = Quaternion.LookRotation(Vector3.forward, Vector3.right);
        Attrapable(racine, 0.5f, pointDePrise, colliderManche);
        AjouterPose(racine, 0.55f, 0.8f, 0.85f, 0.85f, 0.85f, inverserMainGauche: true);

        // Main qui tourne la manivelle : collée à la poignée, doigts pincés autour.
        AjouterPose(zone.gameObject, 0.5f, 0.55f, 0.6f, 0.7f, 0.75f);
        var poseManivelle = zone.GetComponent<PoseMain>();
        poseManivelle.repereDroite = repereDroite;
        poseManivelle.repereGauche = repereGauche;

        var canne = racine.AddComponent<CanneAPeche>();
        canne.baseTige = baseTige;
        canne.bout = bout;
        canne.flotteur = rbFlotteur;
        canne.ligne = ligne;
        canne.tige = tige;
        canne.zoneManivelle = interactableZone;
        canne.axeManivelle = axe;
        canne.poigneeManivelle = poignee;
        canne.repereMainsManivelle = repereMains;
        canne.anneaux = anneaux;

        // Liaison avec les poissons de Nabil : le flotteur flotte et sert d'appât (ferrage, moulinet, vibrations).
        racine.AddComponent<LiaisonCannePoissons>();

        // Debout contre le mur, à droite, moulinet vers le joueur (le dessus de la canne, +Y, vers le mur).
        float arriereManche = -t.InverseTransformPoint(manche.GetComponent<Renderer>().bounds.min).z;
        var mur = Mur();
        AppuyerContreMur(racine, "CanneAPeche", mur, mur.center.x + 1.0f, arriereManche + 0.02f, bout.localPosition.z, 12f, Vector3.forward);
    }

    /// Ajoute LiaisonCannePoissons au prefab existant, sans le regénérer : les références vers la canne
    /// (ex. le support du râtelier dans le prefab Bateau) restent valides.
    [MenuItem("Outils/Noah/Brancher la canne aux poissons (prefab existant)")]
    public static void BrancherCannePoissons()
    {
        string chemin = $"{DossierPrefabs}/CanneAPeche.prefab";
        var contenu = PrefabUtility.LoadPrefabContents(chemin);
        try
        {
            if (contenu.GetComponent<LiaisonCannePoissons>() != null)
            {
                Debug.Log("La canne est déjà branchée aux poissons.");
                return;
            }
            contenu.AddComponent<LiaisonCannePoissons>();
            PrefabUtility.SaveAsPrefabAsset(contenu, chemin);
            Debug.Log($"LiaisonCannePoissons ajoutée à {chemin}.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contenu);
        }
    }

    /// Charge un modèle de Models/Objets et règle son import (pas d'animation, de caméra ni de lumière).
    static GameObject ChargerModele(string nom)
    {
        string chemin = $"{DossierModeles}/{nom}.fbx";
        if (!(AssetImporter.GetAtPath(chemin) is ModelImporter importer))
        {
            Debug.LogError($"Modèle introuvable : {chemin}");
            return null;
        }
        if (importer.animationType != ModelImporterAnimationType.None || importer.importAnimation ||
            importer.importCameras || importer.importLights || !importer.preserveHierarchy)
        {
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.preserveHierarchy = true;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<GameObject>(chemin);
    }

    /// Copie du modèle, sans lien avec le FBX, avec nos matériaux URP (choisis selon le nom du matériau Blender).
    static GameObject AjouterModele(GameObject modele, Transform parent, Dictionary<string, Material> materiaux)
    {
        var visuel = (GameObject)PrefabUtility.InstantiatePrefab(modele, parent);
        PrefabUtility.UnpackPrefabInstance(visuel, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        visuel.name = "Visuel";
        visuel.transform.localPosition = Vector3.zero;
        foreach (var c in visuel.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(c);
        foreach (var c in visuel.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        foreach (var r in visuel.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string nom = mats[i] != null ? mats[i].name : "";
                var remplacement = materiaux.FirstOrDefault(p => nom.StartsWith(p.Key)).Value;
                if (remplacement != null) mats[i] = remplacement;
                else Debug.LogWarning($"Matériau « {nom} » de {r.name} sans équivalent URP.");
            }
            r.sharedMaterials = mats;
        }
        return visuel;
    }

    static Material MateriauLit(string nom, Color couleur, float metal, float lisse, Texture2D texture = null)
    {
        var mat = Materiau(nom, Lit, couleur, texture);
        mat.SetFloat("_Metallic", metal);
        mat.SetFloat("_Smoothness", lisse);
        return mat;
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

        var arc = racine.AddComponent<Arc>();
        arc.attacheHaut = t.InverseTransformPoint(Os("WB.top.horn").position);
        arc.attacheBas = t.InverseTransformPoint(Os("WB.down.horn").position);
        arc.osCorde = Os("WB.string");
        arc.encocheRepos = t.InverseTransformPoint(arc.osCorde.position);
        arc.corde = Ligne("Corde", t, Materiau("Arc_Corde", Unlit, new Color(0.95f, 0.95f, 0.9f)), 0.003f, 0.003f,
            arc.attacheHaut, arc.encocheRepos, arc.attacheBas);

        // Collider sur tout l'arc (des deux bouts, de la corde au ventre) : le rayon le touche partout,
        // ce qui permet de le viser (aura) et de le prendre facilement. On le tient quand même par la poignée.
        var colliderArc = racine.AddComponent<BoxCollider>();
        float zMin = Mathf.Min(arc.attacheHaut.z, arc.encocheRepos.z) - 0.01f;
        colliderArc.center = new Vector3(0f, (arc.attacheHaut.y + arc.attacheBas.y) / 2f, (zMin + 0.08f) / 2f);
        colliderArc.size = new Vector3(0.04f, arc.attacheHaut.y - arc.attacheBas.y, 0.08f - zMin);

        // La poignée passe dans le poing : branches (Y) le long de l'axe de la poignée de la main,
        // dos de la main droite vers +X de l'arc → le tir (+Z) part dans le sens des doigts.
        var priseArc = Vide("PointDePrise", t, new Vector3(0f, 0f, 0.01f));
        priseArc.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.right);
        Attrapable(racine, 1f, priseArc, colliderArc);
        AjouterPose(racine, 0.75f, 0.8f, 0.85f, 0.85f, 0.85f, inverserMainGauche: true);

        // Debout contre le mur, au milieu, à plat contre lui (tir vers la droite).
        var mur = Mur();
        AppuyerContreMur(racine, "Arc", mur, mur.center.x + 0.3f, -arc.attacheBas.y + 0.03f, arc.attacheHaut.y, 10f, Vector3.right, axeY: true);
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
        // Pincée près de la queue, la flèche pointe dans le sens des doigts (même repère que l'arc).
        var pointDePrise = Vide("PointDePrise", t, new Vector3(0, 0, -demiLongueur + 0.08f));
        pointDePrise.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.right);

        var collider = racine.AddComponent<BoxCollider>();
        collider.size = new Vector3(Mathf.Max(bornes.size.x, 0.02f), Mathf.Max(bornes.size.y, 0.02f), bornes.size.z);

        var rb = Attrapable(racine, 0.05f, pointDePrise, collider).GetComponent<Rigidbody>();
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        // Flèche pincée entre le pouce et l'index, les autres doigts repliés.
        AjouterPose(racine, 0.55f, 0.6f, 0.75f, 0.85f, 0.9f, inverserMainGauche: true);

        racine.AddComponent<Fleche>().queue = queue;

        var prefab = PrefabUtility.SaveAsPrefabAsset(racine, $"{DossierPrefabs}/Fleche.prefab");
        Object.DestroyImmediate(racine);

        // Flèches debout contre le mur, à gauche de l'arc, pointe en haut.
        var mur = Mur();
        for (int i = 0; i < NombreFleches; i++)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = $"Fleche_{i + 1}";
            Undo.RegisterCreatedObjectUndo(instance, "Créer flèches");
            Appuyer(instance.transform, mur, mur.center.x - 0.3f - i * 0.07f, demiLongueur + 0.02f, demiLongueur, 8f, Vector3.back);
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    // =====================================================================
    // Propulseur de poignet (main gauche, dans l'eau) : formes simples, bulles, lumière
    // =====================================================================

    const string CheminPropulseur = DossierPrefabs + "/PropulseurPoignet.prefab";

    /// Crée (ou remplace) le prefab du propulseur. Il n'est pas placé dans la scène : la scène démo l'ajoute
    /// au XR Origin, et il se fixe tout seul sur le poignet gauche au lancement.
    [MenuItem("Outils/Noah/Créer propulseur de poignet")]
    public static GameObject CreerPropulseur()
    {
        var corps = MateriauLit("Propulseur_Corps", new Color(0.16f, 0.24f, 0.28f), 0.7f, 0.65f);
        var buse = MateriauLit("Propulseur_Buse", new Color(0.07f, 0.07f, 0.08f), 0.8f, 0.5f);
        var lumiere = MateriauLit("Propulseur_Lumiere", new Color(0.1f, 0.35f, 0.4f), 0f, 0.8f);
        lumiere.EnableKeyword("_EMISSION");
        lumiere.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        lumiere.SetColor("_EmissionColor", new Color(0.2f, 0.9f, 1.4f) * 0.15f);

        var racine = new GameObject("PropulseurPoignet");
        var script = racine.AddComponent<PropulseurPoignet>();
        // Visuel (déplacé sur le poignet au lancement). Repère : Z = vers les doigts, Y = dos de la main.
        // Le corps est un petit cylindre couché le long de l'avant-bras.
        var visuel = new GameObject("Visuel").transform;
        visuel.SetParent(racine.transform, false);
        script.visuel = visuel;
        Forme(PrimitiveType.Cylinder, "Corps", visuel, Vector3.zero, new Vector3(0.036f, 0.045f, 0.036f), corps);
        Forme(PrimitiveType.Cylinder, "Buse", visuel, new Vector3(0f, 0f, -0.052f), new Vector3(0.024f, 0.009f, 0.024f), buse);
        script.lumiere = Forme(PrimitiveType.Cylinder, "Lumiere", visuel, new Vector3(0f, 0f, 0.03f), new Vector3(0.039f, 0.004f, 0.039f), lumiere);
        Forme(PrimitiveType.Cube, "Aileron", visuel, new Vector3(0f, 0.02f, -0.01f), new Vector3(0.004f, 0.012f, 0.05f), corps);

        // Bulles : vers l'arrière, vers le bas et vers l'extérieur (loin des yeux), petites, et jamais plus de 2 % de l'écran.
        var objetBulles = new GameObject("Bulles");
        objetBulles.transform.SetParent(visuel, false);
        objetBulles.transform.localPosition = new Vector3(0f, 0f, -0.06f);
        objetBulles.transform.localRotation = Quaternion.LookRotation(new Vector3(-0.35f, -0.45f, -1f));
        script.bulles = Bulles(objetBulles);

        var son = visuel.gameObject.AddComponent<AudioSource>();
        son.playOnAwake = false;
        son.loop = true;
        son.spatialBlend = 0.6f;
        son.minDistance = 0.4f;
        son.maxDistance = 6f;
        son.volume = 0f;
        script.son = son;

        var prefab = PrefabUtility.SaveAsPrefabAsset(racine, CheminPropulseur);
        Object.DestroyImmediate(racine);
        AssetDatabase.SaveAssets();
        Debug.Log($"Propulseur de poignet créé : {CheminPropulseur}");
        return prefab;
    }

    // Primitive sans collider (le propulseur ne doit rien heurter ni être attrapé).
    static Renderer Forme(PrimitiveType type, string nom, Transform parent, Vector3 position, Vector3 taille, Material mat)
    {
        var objet = GameObject.CreatePrimitive(type);
        objet.name = nom;
        Object.DestroyImmediate(objet.GetComponent<Collider>());
        objet.transform.SetParent(parent, false);
        objet.transform.localPosition = position;
        if (type == PrimitiveType.Cylinder) objet.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // axe le long de Z
        objet.transform.localScale = taille;
        var rendu = objet.GetComponent<Renderer>();
        rendu.sharedMaterial = mat;
        rendu.shadowCastingMode = ShadowCastingMode.Off;
        return rendu;
    }

    static ParticleSystem Bulles(GameObject objet)
    {
        var ps = objet.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var principal = ps.main;
        principal.loop = true;
        principal.playOnAwake = true;
        principal.duration = 1f;
        principal.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
        principal.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        principal.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.018f);
        principal.startColor = new Color(0.85f, 0.95f, 1f, 0.8f);
        principal.gravityModifier = -0.08f; // les bulles montent
        principal.maxParticles = 80;
        principal.simulationSpace = ParticleSystemSimulationSpace.Local; // Custom (XR Origin) au lancement

        var emission = ps.emission;
        emission.rateOverTime = 0f;

        var forme = ps.shape;
        forme.shapeType = ParticleSystemShapeType.Cone;
        forme.angle = 18f;
        forme.radius = 0.006f;

        var couleur = ps.colorOverLifetime;
        couleur.enabled = true;
        var degrade = new Gradient();
        degrade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.12f), new GradientAlphaKey(0f, 1f) });
        couleur.color = degrade;

        var taille = ps.sizeOverLifetime;
        taille.enabled = true;
        taille.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.3f));

        var bruit = ps.noise;
        bruit.enabled = true;
        bruit.strength = 0.15f;
        bruit.frequency = 2f;

        var rendu = objet.GetComponent<ParticleSystemRenderer>();
        rendu.renderMode = ParticleSystemRenderMode.Billboard;
        rendu.maxParticleSize = 0.02f; // fraction de l'écran
        rendu.shadowCastingMode = ShadowCastingMode.Off;
        rendu.receiveShadows = false;
        rendu.sharedMaterial = MateriauBulles();
        return ps;
    }

    // Particules URP transparentes, qui s'effacent près de la caméra (une bulle devant l'œil ne gêne pas).
    static Material MateriauBulles()
    {
        var mat = Materiau("Propulseur_Bulles", Shader.Find("Universal Render Pipeline/Particles/Unlit"), Color.white, TextureBulle());
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetFloat("_CameraFadingEnabled", 1f);
        mat.SetFloat("_CameraNearFadeDistance", 0.12f);
        mat.SetFloat("_CameraFarFadeDistance", 0.45f);
        mat.SetVector("_CameraFadeParams", new Vector4(0.12f, 1f / (0.45f - 0.12f), 0f, 0f));
        mat.EnableKeyword("_FADING_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Texture de bulle dessinée par le code : anneau clair, intérieur presque transparent, petit reflet.
    static Texture2D TextureBulle()
    {
        string chemin = DossierMateriaux + "/BulleJet.png";
        if (!File.Exists(chemin))
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float anneau = Mathf.Exp(-Mathf.Pow((r - 0.82f) / 0.09f, 2f));
                    float interieur = r < 0.82f ? 0.12f : 0f;
                    float reflet = Mathf.Exp(-(Mathf.Pow(u + 0.35f, 2f) + Mathf.Pow(v - 0.35f, 2f)) / 0.02f);
                    float a = Mathf.Clamp01(Mathf.Max(anneau * 0.9f, interieur) + reflet) * (r < 1f ? 1f : 0f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            File.WriteAllBytes(chemin, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(chemin);
            var importeur = (TextureImporter)AssetImporter.GetAtPath(chemin);
            importeur.alphaIsTransparency = true;
            importeur.wrapMode = TextureWrapMode.Clamp;
            importeur.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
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

    /// Ajoute la pose des doigts de la main qui tient l'objet.
    static void AjouterPose(GameObject objet, float pouce, float index, float majeur, float annulaire,
        float auriculaire, bool inverserMainGauche = false)
    {
        var pose = objet.AddComponent<PoseMain>();
        pose.pouce = pouce;
        pose.index = index;
        pose.majeur = majeur;
        pose.annulaire = annulaire;
        pose.auriculaire = auriculaire;
        pose.inverserMainGauche = inverserMainGauche;
    }

    static XRGrabInteractable Attrapable(GameObject racine, float masse, Transform pointDePrise, Collider collider)
    {
        // Un script avec [RequireComponent] (ex. Arc) a pu les ajouter déjà : on les réutilise.
        var rb = racine.TryGetComponent(out Rigidbody existant) ? existant : racine.AddComponent<Rigidbody>();
        rb.mass = masse;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        var grab = racine.TryGetComponent(out XRGrabInteractable grabExistant) ? grabExistant : racine.AddComponent<XRGrabInteractable>();
        grab.attachTransform = pointDePrise;
        grab.colliders.Clear();
        grab.colliders.Add(collider); // seul ce collider permet de prendre l'objet
        grab.farAttachMode = InteractableFarAttachMode.Near; // attrapé de loin : vient dans la main
        grab.attachEaseInTime = 0.12f;

        // Aura quand une main vise l'objet.
        racine.AddComponent<Surbrillance>().materiauAura = MateriauAura();
        racine.AddComponent<RestePose>(); // reste contre le mur jusqu'à ce qu'on le prenne
        return grab;
    }

    /// Boîte du mur de la scène (objet racine « Mur » ou « Cube »), face au joueur placé à l'origine.
    static Bounds Mur()
    {
        foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if ((go.name == "Mur" || go.name == "Cube") && go.TryGetComponent(out Renderer r))
                return r.bounds;
        Debug.LogWarning("Aucun objet « Mur » ou « Cube » dans la scène : mur imaginaire à 1,5 m.");
        return new Bounds(new Vector3(0f, 0.5f, 2f), new Vector3(8f, 1f, 1f));
    }

    /// Place un objet debout, penché de « inclinaison » degrés vers le mur.
    /// L'axe long (Z, ou Y si « axeY ») monte ; « bas » / « haut » = distance entre l'origine et le bout du bas / du haut ;
    /// « direction » = où pointe l'autre axe (Y, ou Z si « axeY »).
    static void Appuyer(Transform objet, Bounds mur, float x, float bas, float haut, float inclinaison, Vector3 direction, bool axeY = false)
    {
        float a = inclinaison * Mathf.Deg2Rad;
        var axe = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)); // vers le haut, penché vers le mur (+Z)
        float y = bas * axe.y;
        // Le point d'appui (à la hauteur du mur, ou le bout du haut si l'objet est plus court) touche la face du mur.
        float s = Mathf.Clamp((mur.max.y - y) / axe.y, 0f, haut);
        float z = mur.min.z - 0.03f - s * axe.z;
        var autre = Vector3.ProjectOnPlane(direction, axe);
        var rotation = axeY ? Quaternion.LookRotation(autre, axe) : Quaternion.LookRotation(axe, autre);
        objet.SetPositionAndRotation(new Vector3(x, y, z), rotation);
    }

    static void AppuyerContreMur(GameObject racine, string nom, Bounds mur, float x, float bas, float haut, float inclinaison,
        Vector3 direction, bool axeY = false)
    {
        Placer(racine, nom, Vector3.zero, Quaternion.identity);
        Appuyer(Selection.activeGameObject.transform, mur, x, bas, haut, inclinaison, direction, axeY);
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

    /// Matériau de l'aura (shader Projet/Aura), créé s'il n'existe pas.
    static Material MateriauAura()
    {
        string chemin = "Assets/_Projet/Materials/Aura.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Projet/Aura"));
            AssetDatabase.CreateAsset(mat, chemin);
        }
        return mat;
    }

    static Material Materiau(string nom, Shader shader, Color couleur, Texture2D texture = null)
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
        mat.SetTexture("_BaseMap", texture);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
