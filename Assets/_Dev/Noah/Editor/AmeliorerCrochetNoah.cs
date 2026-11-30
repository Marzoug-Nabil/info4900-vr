using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Menu Outils → Noah → Améliorer le crochet : modifie le prefab CrochetMain (créé par le menu 16 de Nabil).
/// - 15 % plus court (1,8 m → 1,53 m) : le crochet et sa pointe suivent le bout du manche.
/// - Tenu dans la paume comme la canne : point de prise orienté (PoseMain), doigts fermés sur le manche.
/// - Aura bleue quand une main le vise (Surbrillance).
/// - Même physique que la canne quand on le lâche (PhysiqueObjetLong) : colliders en boîtes, seule la poignée
///   reste active quand il est tenu, centre de masse vers le milieu, pas lancé plus loin que le geste.
/// Peut être relancé sans risque (les valeurs sont posées, pas ajoutées). Attention : relancer le menu 16 de Nabil
/// regénère le prefab d'origine ; il faut alors relancer ce menu.
/// </summary>
public static class AmeliorerCrochetNoah
{
    const string CheminPrefab = "Assets/_Projet/Prefabs/Objets/CrochetMain.prefab";
    const string CheminAura = "Assets/_Projet/Materials/Aura.mat";

    // Dimensions d'origine (Nabil) : manche de z = 0 à 1,8 m, crochet au bout.
    const float LongueurOrigine = 1.8f;
    const float Longueur = LongueurOrigine * 0.85f;   // 1,53 m
    const float Recul = LongueurOrigine - Longueur;   // le crochet recule d'autant
    const float Prise = 0.15f;                        // point de prise (z)
    const float LongueurPoignee = 0.55f;              // partie qu'on peut attraper, depuis le bas du manche

    [MenuItem("Outils/Noah/Améliorer le crochet (CrochetMain)")]
    public static void Ameliorer()
    {
        var racine = PrefabUtility.LoadPrefabContents(CheminPrefab);
        try
        {
            Transform t = racine.transform;
            Transform Enfant(string nom) => t.GetComponentsInChildren<Transform>(true).FirstOrDefault(o => o.name == nom);
            var manche = Enfant("Manche");
            var tige = Enfant("Tige");
            var retour = Enfant("Retour");
            var pointe = Enfant("Pointe");
            var prise = Enfant("PointDePrise");
            if (manche == null || pointe == null || prise == null)
            {
                Debug.LogError("[Crochet] Manche, Pointe ou PointDePrise introuvable : regénérer le crochet (Outils > Nabil > 16).");
                return;
            }

            // ---------- 15 % plus court ----------
            manche.localPosition = new Vector3(0f, 0f, Longueur * 0.5f);
            manche.localScale = new Vector3(0.035f, Longueur * 0.5f, 0.035f);
            if (tige != null) tige.localPosition = new Vector3(0f, -0.07f, 1.82f - Recul);
            if (retour != null) retour.localPosition = new Vector3(0f, -0.15f, 1.76f - Recul);
            pointe.localPosition = new Vector3(0f, -0.12f, 1.72f - Recul);

            // ---------- Colliders en boîtes (une boîte ne roule pas) ----------
            foreach (var c in manche.GetComponents<Collider>()) Object.DestroyImmediate(c);
            foreach (var vieux in t.Cast<Transform>().Where(o => o.name.StartsWith("Collision")).ToArray())
                Object.DestroyImmediate(vieux.gameObject);
            var colliderPrise = Boite("CollisionPoignee", t, new Vector3(0f, 0f, LongueurPoignee * 0.5f),
                new Vector3(0.045f, 0.045f, LongueurPoignee));
            float resteManche = Longueur - LongueurPoignee;
            var colliderManche = Boite("CollisionManche", t, new Vector3(0f, 0f, LongueurPoignee + resteManche * 0.5f),
                new Vector3(0.035f, 0.035f, resteManche));
            // Le crochet descend de 20 cm sous le manche, de 10 cm avant le bout à 5 cm après.
            var colliderCrochet = Boite("CollisionCrochet", t, new Vector3(0f, -0.1f, Longueur - 0.025f),
                new Vector3(0.025f, 0.2f, 0.16f));

            // ---------- Prise dans la paume, comme la canne ----------
            // Repère de PoseMain : Z = axe de la poignée (le manche pointe vers l'avant), Y = dos de la main ;
            // le crochet (-Y du manche) est du côté des doigts, sous la main, comme le moulinet de la canne.
            prise.localPosition = new Vector3(0f, 0f, Prise);
            prise.localRotation = Quaternion.LookRotation(Vector3.forward, Vector3.right);

            var corps = racine.GetComponent<Rigidbody>();
            corps.mass = 0.8f;
            corps.interpolation = RigidbodyInterpolation.Interpolate;
            corps.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var grab = racine.GetComponent<XRGrabInteractable>();
            grab.attachTransform = prise;
            grab.colliders.Clear();
            grab.colliders.Add(colliderPrise); // on l'attrape par le bas du manche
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
            var aura = AssetDatabase.LoadAssetAtPath<Material>(CheminAura);
            if (aura == null) Debug.LogWarning($"[Crochet] {CheminAura} introuvable : lancer d'abord Outils > Noah > Créer canne à pêche.");
            var surbrillance = Composant<Surbrillance>(racine);
            surbrillance.materiauAura = aura;

            // ---------- Physique de la canne quand on le lâche ----------
            var centre = Enfant("CentreDeMasse");
            if (centre == null) centre = new GameObject("CentreDeMasse").transform;
            centre.SetParent(t, false);
            centre.localPosition = new Vector3(0f, -0.02f, Longueur * 0.55f); // le crochet en métal tire vers le bout
            var physique = Composant<PhysiqueObjetLong>(racine);
            physique.collidersHorsMain = new Collider[] { colliderManche, colliderCrochet };
            physique.centreDeMasse = centre;

            Composant<RestePose>(racine);

            PrefabUtility.SaveAsPrefabAsset(racine, CheminPrefab);
            Debug.Log($"[Crochet] {CheminPrefab} amélioré : {Longueur:F2} m, prise dans la paume, aura, physique de la canne.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(racine);
        }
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
