using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Le crochet court (CrochetCourt, 55 cm) devient le crochet du jeu. Deux menus :
///
/// Outils → Noah → Améliorer le crochet (CrochetCourt) : modifie le prefab créé par le menu d'Issa.
/// - Modèle Blender (Crochet_Modele.fbx, script _Dev/Noah/Blender/CreerCrochet_Modele.py) à la place des cylindres.
///   Le modèle est orienté et placé grâce à ses repères : base du manche en z = 0, crochet vers -Y.
/// - Tenu dans la paume comme la canne : point de prise sur la poignée (PoseMain), doigts fermés.
/// - Aura bleue quand une main le vise (Surbrillance).
/// - Même physique que la canne quand on le lâche (PhysiqueObjetLong) : colliders en boîtes, seule la poignée
///   reste active quand il est tenu, centre de masse vers le crochet en métal.
/// - La pointe (CrochetMain) suit le bout du modèle.
/// Relancer le menu d'Issa (Créer le crochet court et le filet) regénère l'ancien crochet : relancer alors ce menu.
///
/// Outils → Noah → Crochet court seul dans 01_Bateau : retire le grand crochet (CrochetMain de Nabil) de la scène
/// et met le crochet court à sa place.
/// </summary>
public static class AmeliorerCrochetNoah
{
    const string CheminPrefab = "Assets/_Projet/Prefabs/Objets/CrochetCourt.prefab";
    const string CheminGrand = "Assets/_Projet/Prefabs/Objets/CrochetMain.prefab";
    const string CheminModele = "Assets/_Projet/Models/Objets/Crochet_Modele.fbx";
    const string CheminAura = "Assets/_Projet/Materials/Aura.mat";
    const string CheminBois = "Assets/_Projet/Materials/Objets/Canne_Manche.mat";
    const string CheminMetal = "Assets/_Projet/Materials/Objets/Canne_Metal.mat";
    const string CheminPoignee = "Assets/_Projet/Materials/Objets/Crochet_Poignee.mat";
    const string CheminLaiton = "Assets/_Projet/Materials/Objets/Crochet_Laiton.mat";
    const string CheminLigature = "Assets/_Projet/Materials/Objets/Crochet_Ligature.mat";
    const string SceneBateau = "Assets/_Projet/Scenes/01_Bateau.unity";

    [MenuItem("Outils/Noah/Améliorer le crochet (CrochetCourt)")]
    public static void Ameliorer()
    {
        var modele = PreparerModele();
        if (modele == null) { Debug.LogError($"[Crochet] {CheminModele} introuvable : lancer le script Blender."); return; }

        var racine = PrefabUtility.LoadPrefabContents(CheminPrefab);
        try
        {
            Transform t = racine.transform;
            Transform Enfant(string nom) => t.GetComponentsInChildren<Transform>(true).FirstOrDefault(o => o.name == nom);
            var pointe = Enfant("Pointe");
            var prise = Enfant("PointDePrise");
            if (pointe == null || prise == null)
            {
                Debug.LogError("[Crochet] Pointe ou PointDePrise introuvable : regénérer le crochet (Outils > Issa).");
                return;
            }

            // ---------- Ancien visuel (cylindres d'Issa) et anciens colliders ----------
            foreach (var nom in new[] { "Manche", "Tige", "Retour", "Modele" })
                foreach (var vieux in t.Cast<Transform>().Where(o => o.name == nom).ToArray())
                    Object.DestroyImmediate(vieux.gameObject);
            foreach (var vieux in t.Cast<Transform>().Where(o => o.name.StartsWith("Collision")).ToArray())
                Object.DestroyImmediate(vieux.gameObject);
            foreach (var c in racine.GetComponents<Collider>()) Object.DestroyImmediate(c);

            // ---------- Modèle Blender, orienté par ses repères ----------
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(modele, t);
            instance.name = "Modele";
            Transform m = instance.transform;
            m.localPosition = Vector3.zero; m.localRotation = Quaternion.identity; m.localScale = Vector3.one;
            Transform Repere(string nom) => m.GetComponentsInChildren<Transform>(true).First(o => o.name == nom);
            Vector3 Local(string nom) => t.InverseTransformPoint(Repere(nom).position);

            Vector3 axe = Local("Repere_Bout") - Local("Repere_Base");
            Vector3 cote = Vector3.ProjectOnPlane(Local("Repere_Pointe") - Local("Repere_Base"), axe);
            // Repère actuel du modèle : Z = manche, Y = à l'opposé du crochet. On le ramène sur les axes du prefab.
            m.localRotation = Quaternion.Inverse(Quaternion.LookRotation(axe.normalized, -cote.normalized));
            float longueur = (Local("Repere_Bout") - Local("Repere_Base")).magnitude;
            if (Mathf.Abs(longueur - 0.435f) > 0.01f) m.localScale *= 0.435f / longueur; // échelle d'import corrigée
            m.localPosition -= Local("Repere_Base");

            // ---------- Matériaux URP ----------
            var bois = AssetDatabase.LoadAssetAtPath<Material>(CheminBois);
            var metal = AssetDatabase.LoadAssetAtPath<Material>(CheminMetal);
            // Mêmes couleurs que dans CreerCrochet_Modele.py.
            var poignee = Materiau(CheminPoignee, "Crochet_Poignee", new Color(0.07f, 0.13f, 0.27f), 0.1f, 0f);    // corde bleu marine
            var laiton = Materiau(CheminLaiton, "Crochet_Laiton", new Color(0.8f, 0.58f, 0.24f), 0.68f, 1f);
            var ligature = Materiau(CheminLigature, "Crochet_Ligature", new Color(0.62f, 0.08f, 0.06f), 0.2f, 0f); // fil rouge
            foreach (var rendu in m.GetComponentsInChildren<MeshRenderer>(true))
            {
                rendu.sharedMaterial = rendu.name switch
                {
                    "Manche" => bois,
                    "Poignee" or "Dragonne" => poignee,
                    "Pommeau" or "Bague" => laiton,
                    "Ligature" => ligature,
                    _ => metal, // Crochet, Rivet : acier
                };
                rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // petit objet : pas d'ombre (Quest)
            }

            // ---------- Repères du jeu ----------
            pointe.localPosition = Local("Repere_Pointe");
            Vector3 bout = Local("Repere_Bout");
            float zPoignee = Local("Repere_Prise").z;
            prise.localPosition = new Vector3(0f, 0f, zPoignee);
            // Repère de PoseMain : Z = axe de la poignée, Y = dos de la main ; le crochet (-Y) est du côté des doigts.
            prise.localRotation = Quaternion.LookRotation(Vector3.forward, Vector3.right);

            // ---------- Colliders en boîtes (une boîte ne roule pas) ----------
            const float FinPoignee = 0.18f;
            var colliderPrise = Boite("CollisionPoignee", t, new Vector3(0f, 0f, FinPoignee * 0.5f), new Vector3(0.045f, 0.045f, FinPoignee));
            var colliderManche = Boite("CollisionManche", t, new Vector3(0f, 0f, (FinPoignee + bout.z) * 0.5f),
                new Vector3(0.035f, 0.035f, bout.z - FinPoignee));
            Bounds crochet = BornesLocales(t, m.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "Crochet"));
            var colliderCrochet = Boite("CollisionCrochet", t, crochet.center, Vector3.Max(crochet.size, new Vector3(0.02f, 0.02f, 0.02f)));

            var corps = racine.GetComponent<Rigidbody>();
            corps.mass = 0.5f;
            corps.interpolation = RigidbodyInterpolation.Interpolate;
            corps.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var grab = racine.GetComponent<XRGrabInteractable>();
            grab.attachTransform = prise;
            grab.colliders.Clear();
            grab.colliders.Add(colliderPrise); // on l'attrape par la poignée
            grab.farAttachMode = InteractableFarAttachMode.Near; // attrapé de loin : vient dans la main
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.attachEaseInTime = 0.12f;
            grab.throwVelocityScale = 1f;
            grab.throwSmoothingDuration = 0.1f;
            grab.throwAngularVelocityScale = 0.8f;
            grab.retainTransformParent = false;

            var pose = Composant<PoseMain>(racine);
            pose.pouce = 0.55f; pose.index = 0.8f; pose.majeur = 0.85f; pose.annulaire = 0.85f; pose.auriculaire = 0.85f;
            pose.inverserMainGauche = true; // le crochet pointe vers l'avant dans les deux mains

            // ---------- Aura bleue au survol ----------
            var surbrillance = Composant<Surbrillance>(racine);
            surbrillance.materiauAura = AssetDatabase.LoadAssetAtPath<Material>(CheminAura);
            surbrillance.cibles = m.GetComponentsInChildren<MeshRenderer>(true);

            // ---------- Physique de la canne quand on le lâche ----------
            var centre = Enfant("CentreDeMasse");
            if (centre == null) centre = new GameObject("CentreDeMasse").transform;
            centre.SetParent(t, false);
            centre.localPosition = new Vector3(0f, -0.01f, bout.z * 0.6f); // le crochet en métal tire vers le bout
            var physique = Composant<PhysiqueObjetLong>(racine);
            physique.collidersHorsMain = new Collider[] { colliderManche, colliderCrochet };
            physique.centreDeMasse = centre;

            Composant<RestePose>(racine);

            PrefabUtility.SaveAsPrefabAsset(racine, CheminPrefab);
            Debug.Log($"[Crochet] {CheminPrefab} : modèle Blender, prise dans la paume, aura, physique de la canne. " +
                      $"Pointe {pointe.localPosition}, bout du manche z = {bout.z:F3} m.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(racine);
        }
    }

    [MenuItem("Outils/Noah/Crochet court seul dans 01_Bateau (retire le grand)")]
    public static void CrochetCourtSeul()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(SceneBateau, OpenSceneMode.Single);
        var court = AssetDatabase.LoadAssetAtPath<GameObject>(CheminPrefab);
        var grand = AssetDatabase.LoadAssetAtPath<GameObject>(CheminGrand);

        GameObject Instance(GameObject prefab) => Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Select(o => o.gameObject).FirstOrDefault(o => PrefabUtility.IsAnyPrefabInstanceRoot(o) &&
                                                          PrefabUtility.GetCorrespondingObjectFromSource(o) == prefab);
        var instanceGrand = Instance(grand);
        var instanceCourt = Instance(court);
        if (instanceCourt == null)
        {
            instanceCourt = (GameObject)PrefabUtility.InstantiatePrefab(court, scene);
            instanceCourt.name = "Crochet";
        }
        if (instanceGrand != null)
        {
            // Le crochet court prend la place du grand (même parent, même position, même échelle).
            instanceCourt.transform.SetParent(instanceGrand.transform.parent, false);
            instanceCourt.transform.SetPositionAndRotation(instanceGrand.transform.position, instanceGrand.transform.rotation);
            instanceCourt.transform.localScale = instanceGrand.transform.localScale;
            Object.DestroyImmediate(instanceGrand);
            Debug.Log("[Crochet] Grand crochet retiré de 01_Bateau ; le crochet court est à sa place.");
        }
        else Debug.Log("[Crochet] Pas de grand crochet dans 01_Bateau.");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    /// Les deux menus à la suite (ligne de commande : -executeMethod AmeliorerCrochetNoah.Tout).
    public static void Tout()
    {
        Ameliorer();
        CrochetCourtSeul();
    }

    // Import du FBX : pas de matériaux importés (on met ceux du projet), pas d'animation.
    static GameObject PreparerModele()
    {
        if (AssetImporter.GetAtPath(CheminModele) is ModelImporter import &&
            (import.materialImportMode != ModelImporterMaterialImportMode.None || import.importAnimation))
        {
            import.materialImportMode = ModelImporterMaterialImportMode.None;
            import.importAnimation = false;
            import.importCameras = false;
            import.importLights = false;
            import.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<GameObject>(CheminModele);
    }

    // Crée le matériau URP s'il manque, puis lui (re)donne sa couleur.
    static Material Materiau(string chemin, string nom, Color couleur, float lissage, float metal)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = nom };
            AssetDatabase.CreateAsset(m, chemin);
        }
        m.SetColor("_BaseColor", couleur);
        m.SetFloat("_Smoothness", lissage);
        m.SetFloat("_Metallic", metal);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Bounds BornesLocales(Transform repere, Renderer rendu)
    {
        var filtre = rendu.GetComponent<MeshFilter>();
        var b = new Bounds(repere.InverseTransformPoint(rendu.transform.position), Vector3.zero);
        foreach (var v in filtre.sharedMesh.vertices)
            b.Encapsulate(repere.InverseTransformPoint(rendu.transform.TransformPoint(v)));
        return b;
    }

    // GetComponent peut rendre un « faux null » dans l'éditeur : pas de « ?? » avec les composants Unity.
    static T Composant<T>(GameObject go) where T : Component =>
        go.TryGetComponent(out T existant) ? existant : go.AddComponent<T>();

    static BoxCollider Boite(string nom, Transform parent, Vector3 centre, Vector3 taille)
    {
        var go = new GameObject(nom);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = centre;
        var c = go.AddComponent<BoxCollider>();
        c.size = taille;
        return c;
    }
}
