using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

internal static class ConfigurerBateauAaron
{
    internal const string CheminBateau = "Assets/_Projet/Prefabs/Bateau/Bateau.prefab";
    private const string CheminCanne = "Assets/_Projet/Prefabs/Objets/CanneAPeche.prefab";
    private const string CheminArc = "Assets/_Projet/Prefabs/Objets/Arc.prefab";
    private const string CheminFleche = "Assets/_Projet/Prefabs/Objets/Fleche.prefab";

    [MenuItem("Outils/Aaron/Configurer le bateau")]
    public static void Configurer()
    {
        GameObject bateau = PrefabUtility.LoadPrefabContents(CheminBateau);
        try
        {
            ConfigurerDepot(bateau);
            ConfigurerPlongeon(bateau);
            ConfigurerEquipement(bateau);
            PrefabUtility.SaveAsPrefabAsset(bateau, CheminBateau, out bool sauvegarde);
            if (!sauvegarde)
                throw new InvalidOperationException($"Impossible d'enregistrer {CheminBateau}.");

            Debug.Log("Bateau configuré. Le râtelier est prêt pour l'ajout des outils.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(bateau);
        }
    }

    private static void ConfigurerDepot(GameObject bateau)
    {
        Transform caisse = Trouver(bateau, "BoatFishCrate");
        BoxCollider[] parois = caisse.GetComponents<BoxCollider>()
            .Where(collider => !collider.isTrigger).ToArray();
        BoxCollider fond = parois.OrderBy(collider => collider.size.y).First();
        float haut = parois.Max(collider => collider.center.y + collider.size.y / 2f);
        float bas = fond.center.y + fond.size.y / 2f;
        float gauche = parois.Where(collider => collider.center.x < fond.center.x)
            .Max(collider => collider.center.x + collider.size.x / 2f);
        float droite = parois.Where(collider => collider.center.x > fond.center.x)
            .Min(collider => collider.center.x - collider.size.x / 2f);
        float arriere = parois.Where(collider => collider.center.z < fond.center.z)
            .Max(collider => collider.center.z + collider.size.z / 2f);
        float avant = parois.Where(collider => collider.center.z > fond.center.z)
            .Min(collider => collider.center.z - collider.size.z / 2f);

        Transform depot = Trouver(bateau, "FishDropPoint");
        depot.SetParent(caisse, false);
        depot.localPosition = new Vector3((gauche + droite) / 2f, haut, (arriere + avant) / 2f);
        depot.localRotation = Quaternion.identity;
        depot.localScale = Vector3.one;

        BoxCollider zone = depot.GetComponent<BoxCollider>();
        if (zone == null)
            zone = depot.gameObject.AddComponent<BoxCollider>();

        zone.isTrigger = true;
        zone.size = new Vector3(droite - gauche, haut - bas, avant - arriere);
        zone.center = Vector3.down * (zone.size.y / 2f);
        if (depot.GetComponent<ZoneDepotPoissons>() == null)
            depot.gameObject.AddComponent<ZoneDepotPoissons>();
    }

    private static void ConfigurerPlongeon(GameObject bateau)
    {
        Transform rampe = Trouver(bateau, "PortJumpRamp");
        BoxCollider plateforme = rampe.Find("Launch_Collider").GetComponent<BoxCollider>();
        Transform sortie = Trouver(bateau, "DiveExitPoint");
        Vector3 bord = plateforme.center + new Vector3(0f, plateforme.size.y / 2f, plateforme.size.z / 2f);
        sortie.SetPositionAndRotation(plateforme.transform.TransformPoint(bord), plateforme.transform.rotation);
    }

    private static void ConfigurerEquipement(GameObject bateau)
    {
        Transform ratelier = Trouver(bateau, "FishingToolRack");
        Trouver(bateau, "EquipmentPoint").SetPositionAndRotation(ratelier.position, ratelier.rotation);
    }

    [MenuItem("Outils/Aaron/Placer la canne sur le râtelier")]
    public static void PlacerCanne()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CheminCanne);
        if (prefab == null)
            throw new InvalidOperationException($"Prefab introuvable : {CheminCanne}");

        GameObject bateau = PrefabUtility.LoadPrefabContents(CheminBateau);
        try
        {
            Transform ratelier = Trouver(bateau, "FishingToolRack");
            XRSocketInteractor support = ratelier.Find("RodStorage").GetComponent<XRSocketInteractor>();
            GameObject canne = support.startingSelectedInteractable?.gameObject;
            if (canne != null && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(canne) != CheminCanne)
                return;

            if (canne == null)
                canne = (GameObject)PrefabUtility.InstantiatePrefab(prefab, ratelier);

            XRGrabInteractable prise = canne.GetComponent<XRGrabInteractable>();
            Transform cible = support.GetAttachTransform(prise);
            Transform poignee = prise.GetAttachTransform(support);
            Transform bout = Trouver(canne, "Anneau_Bout");
            Quaternion redressement = Quaternion.FromToRotation(bout.position - poignee.position, ratelier.up);
            canne.transform.rotation = redressement * canne.transform.rotation;
            canne.transform.position += cible.position - poignee.position;
            cible.rotation = poignee.rotation;
            support.socketActive = true;
            support.startingSelectedInteractable = prise;

            PrefabUtility.SaveAsPrefabAsset(bateau, CheminBateau, out bool sauvegarde);
            if (!sauvegarde)
                throw new InvalidOperationException($"Impossible d'enregistrer {CheminBateau}.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(bateau);
        }
    }

    [MenuItem("Outils/Aaron/Retirer la canne du prefab bateau")]
    public static void RetirerCanne()
    {
        GameObject bateau = PrefabUtility.LoadPrefabContents(CheminBateau);
        try
        {
            Transform ratelier = Trouver(bateau, "FishingToolRack");
            XRSocketInteractor support = ratelier.Find("RodStorage").GetComponent<XRSocketInteractor>();
            var prise = support.startingSelectedInteractable;
            if (prise == null || prise.transform.parent != ratelier ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(prise.gameObject) != CheminCanne)
                return;

            support.startingSelectedInteractable = null;
            UnityEngine.Object.DestroyImmediate(prise.gameObject);
            PrefabUtility.SaveAsPrefabAsset(bateau, CheminBateau, out bool sauvegarde);
            if (!sauvegarde)
                throw new InvalidOperationException($"Impossible d'enregistrer {CheminBateau}.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(bateau);
        }
    }

    [MenuItem("Outils/Aaron/Placer l'arc et la flèche sur le râtelier")]
    public static void PlacerArcEtFleche()
    {
        GameObject prefabArc = AssetDatabase.LoadAssetAtPath<GameObject>(CheminArc);
        GameObject prefabFleche = AssetDatabase.LoadAssetAtPath<GameObject>(CheminFleche);
        if (prefabArc == null || prefabFleche == null)
            throw new InvalidOperationException("Les prefabs Arc et Fleche doivent être disponibles.");

        GameObject bateau = PrefabUtility.LoadPrefabContents(CheminBateau);
        try
        {
            Transform ratelier = Trouver(bateau, "FishingToolRack");
            Transform emplacement = ratelier.Find("BowStorage");
            if (emplacement == null)
                emplacement = ratelier.Find("HarpoonStorage");

            XRSocketInteractor support = emplacement.GetComponent<XRSocketInteractor>();
            var objetEnPlace = support.startingSelectedInteractable;
            if (objetEnPlace != null &&
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(objetEnPlace.gameObject) != CheminArc)
                throw new InvalidOperationException("Le support de l'arc est déjà occupé.");

            emplacement.name = "BowStorage";
            GameObject arc = objetEnPlace != null
                ? objetEnPlace.gameObject
                : (GameObject)PrefabUtility.InstantiatePrefab(prefabArc, ratelier);
            XRGrabInteractable prise = arc.GetComponent<XRGrabInteractable>();
            Transform cible = support.GetAttachTransform(prise);
            Transform poignee = prise.GetAttachTransform(support);
            arc.transform.localRotation = Quaternion.identity;
            arc.transform.position += cible.position - poignee.position;
            cible.rotation = poignee.rotation;
            support.socketActive = true;
            support.startingSelectedInteractable = prise;

            Transform fleche = ratelier.Find("Fleche");
            if (fleche == null)
                fleche = ((GameObject)PrefabUtility.InstantiatePrefab(prefabFleche, ratelier)).transform;

            Transform queue = Trouver(fleche.gameObject, "Queue");
            fleche.localRotation = Quaternion.LookRotation(Vector3.up, -Vector3.right);
            fleche.position += ratelier.TransformPoint(new Vector3(-0.48f, 0.48f, -0.12f)) - queue.position;

            PrefabUtility.SaveAsPrefabAsset(bateau, CheminBateau, out bool sauvegarde);
            if (!sauvegarde)
                throw new InvalidOperationException($"Impossible d'enregistrer {CheminBateau}.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(bateau);
        }
    }

    internal static Transform Trouver(GameObject bateau, string nom)
    {
        return bateau.GetComponentsInChildren<Transform>(true).Single(element => element.name == nom);
    }
}
