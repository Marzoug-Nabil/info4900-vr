using System;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

internal static class IntegrerSceneBateauAaron
{
    private const string CheminScene = "Assets/_Projet/Scenes/01_Bateau.unity";
    private const string NomZones = "ZonesTeleportationBateau";

    [MenuItem("Outils/Aaron/Configurer la locomotion du bateau")]
    public static void Configurer()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != CheminScene || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Ouvrir 01_Bateau en mode édition.");

        GameObject[] racines = scene.GetRootGameObjects();
        GameObject bateau = racines.Single(objet => objet.name == "Bateau");
        XROrigin rig = racines.SelectMany(objet => objet.GetComponentsInChildren<XROrigin>(true)).Single();
        TeleportationProvider teleportation = rig.GetComponentsInChildren<TeleportationProvider>(true).Single();
        SnapTurnProvider rotation = rig.GetComponentsInChildren<SnapTurnProvider>(true).Single();
        Transform spawn = ConfigurerBateauAaron.Trouver(bateau, "PlayerSpawnPoint");
        BoxCollider arriere = Surface(bateau, "MainDeck_Aft");
        BoxCollider milieu = Surface(bateau, "ClosedDeckCollision");
        BoxCollider avant = Surface(bateau, "MainDeck_Forward");
        TeleportationArea plane = racines.Single(objet => objet.name == "Plane").GetComponent<TeleportationArea>();
        if (plane == null)
            throw new InvalidOperationException("La zone de téléportation du Plane est introuvable.");

        Undo.IncrementCurrentGroup();
        int groupe = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Configurer la locomotion du bateau");
        try
        {
            Undo.RecordObjects(new UnityEngine.Object[] { rig, rig.transform }, "Aligner le XR Origin");
            rig.transform.SetPositionAndRotation(spawn.position, Quaternion.Euler(0f, spawn.eulerAngles.y, 0f));
            rig.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            rig.CameraYOffset = 1.65f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(rig);
            PrefabUtility.RecordPrefabInstancePropertyModifications(rig.transform);

            Activer(teleportation, true);
            Activer(rotation, true);
            foreach (Behaviour composant in rig.GetComponentsInChildren<Behaviour>(true))
            {
                if (composant is ContinuousMoveProvider || composant is ContinuousTurnProvider || composant is JumpProvider)
                    Activer(composant, false);
            }
            foreach (var manager in rig.GetComponentsInChildren<ControllerInputActionManager>(true))
            {
                Undo.RecordObject(manager, "Activer la téléportation sur les manettes");
                manager.smoothMotionEnabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(manager);
            }
            Activer(plane, false);

            GameObject zones = bateau.transform.Find(NomZones)?.gameObject;
            if (zones == null)
            {
                zones = new GameObject(NomZones);
                Undo.RegisterCreatedObjectUndo(zones, "Créer les zones du pont");
                Undo.SetTransformParent(zones.transform, bateau.transform, "Rattacher les zones au bateau");
            }
            ConfigurerZone(zones.transform, "PontArriere", arriere, teleportation, plane, new Vector2(-0.7f, 0f), new Vector2(3.2f, 2.5f));
            ConfigurerZone(zones.transform, "PontCentral", milieu, teleportation, plane, new Vector2(1.4f, 0f), Vector2.one);
            ConfigurerZone(zones.transform, "PontAvantBabord", avant, teleportation, plane, new Vector2(-1.8f, 0f), new Vector2(1.2f, 1.6f));

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("Locomotion du bateau configurée. Trois surfaces du pont sont autorisées.");
        }
        catch
        {
            Undo.RevertAllDownToGroup(groupe);
            throw;
        }
        finally
        {
            Undo.CollapseUndoOperations(groupe);
        }
    }

    private static BoxCollider Surface(GameObject bateau, string nom)
    {
        return ConfigurerBateauAaron.Trouver(bateau, nom).GetComponent<BoxCollider>();
    }

    private static void Activer(Behaviour composant, bool actif)
    {
        Undo.RecordObject(composant, "Configurer les composants XR");
        composant.enabled = actif;
        PrefabUtility.RecordPrefabInstancePropertyModifications(composant);
    }

    private static void ConfigurerZone(Transform parent, string nom, BoxCollider pont,
        TeleportationProvider provider, TeleportationArea modele, Vector2 decalage, Vector2 taille)
    {
        Transform zone = parent.Find(nom);
        if (zone == null)
        {
            var objet = new GameObject(nom);
            Undo.RegisterCreatedObjectUndo(objet, "Créer une zone de téléportation");
            zone = objet.transform;
            Undo.SetTransformParent(zone, parent, "Organiser les zones du pont");
        }

        const float epaisseur = 0.01f;
        Vector3 centre = pont.center + new Vector3(decalage.x, (pont.size.y + epaisseur) / 2f, decalage.y);
        Undo.RecordObject(zone, "Positionner une zone sur le pont");
        zone.SetPositionAndRotation(pont.transform.TransformPoint(centre), pont.transform.rotation);
        var collider = zone.GetComponent<BoxCollider>();
        if (collider == null)
            collider = Undo.AddComponent<BoxCollider>(zone.gameObject);
        Undo.RecordObject(collider, "Dimensionner la zone du pont");
        collider.size = new Vector3(taille.x, epaisseur, taille.y);
        var area = zone.GetComponent<TeleportationArea>();
        if (area == null)
            area = Undo.AddComponent<TeleportationArea>(zone.gameObject);
        Undo.RecordObject(area, "Configurer la destination du pont");
        area.teleportationProvider = provider;
        area.interactionLayers = modele.interactionLayers;
        area.teleportTrigger = modele.teleportTrigger;
        area.colliders.Clear();
        area.colliders.Add(collider);
        area.filterSelectionByHitNormal = true;
        area.upNormalToleranceDegrees = 15f;
    }
}
