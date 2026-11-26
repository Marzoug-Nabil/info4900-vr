using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

internal static class AjouterDestinationsAaron
{
    private const string SceneTest = "Assets/_Dev/Aaron/Aaron_Test.unity";
    private const string Dossier = IntegrerBateauOfficielAaron.DossierAmenagement;

    [MenuItem("Outils/Aaron/Ajouter les repères de téléportation")]
    public static void Ajouter()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != SceneTest || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Ouvrir Aaron_Test en mode édition.");

        Ajouter(scene);
    }

    internal static void Ajouter(Scene scene)
    {
        GameObject bateau = scene.GetRootGameObjects().Single(objet => objet.name == "Bateau");
        Transform zones = bateau.transform.Find("ZonesTeleportationBateau");
        var modele = zones.Find("PontCentral").GetComponent<TeleportationArea>();
        DegagerViseeRampe(bateau, modele.transform);
        if (zones.Find("DestinationPeche") != null)
            return;

        Bounds rampe = Surface(bateau, "Launch_Collider").bounds;
        Transform canne = ConfigurerBateauAaron.Trouver(bateau, "RodStorage");
        Transform arc = ConfigurerBateauAaron.Trouver(bateau, "BowStorage");
        Bounds tribord = Surface(bateau, "MainDeck_Starboard").bounds;
        Bounds caisse = Surface(bateau, "FishDropPoint").bounds;
        float pont = tribord.max.y;
        var peche = new Vector3(rampe.center.x, rampe.max.y, rampe.center.z);
        var outils = new Vector3(canne.position.x - 0.585f, pont, (canne.position.z + arc.position.z) * 0.5f);
        var depot = new Vector3(caisse.center.x, pont, caisse.min.z - 0.42f);
        VerifierSol(bateau, peche, "Pêche");
        VerifierSol(bateau, outils, "Outils");
        VerifierSol(bateau, depot, "Dépôt");

        Material[] materiaux =
        {
            CreerMateriau("RepereFond", new Color(0.035f, 0.085f, 0.095f)),
            CreerMateriau("RepereTurquoise", new Color(0.17f, 0.88f, 0.77f)),
            CreerMateriau("RepereVise", new Color(0.92f, 1f, 0.70f))
        };
        TMP_FontAsset police = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        if (police == null)
            throw new InvalidOperationException("La police des repères est introuvable.");

        AjouterAncre(zones, modele, "DestinationPeche", "Pêche", peche, Vector3.left, new Vector2(0.62f, 0.60f), materiaux, police);
        AjouterAncre(zones, modele, "DestinationOutils", "Outils", outils, Vector3.right, new Vector2(0.60f, 0.44f), materiaux, police);
        AjouterAncre(zones, modele, "DestinationDepot", "Dépôt", depot, Vector3.forward, new Vector2(0.62f, 0.59f), materiaux, police);

        AjouterRepere(zones.Find("PontAvantBabord").GetComponent<TeleportationArea>(), "Pont", new Vector2(0.63f, 0.63f), materiaux, police);
        AjouterRepere(modele, "Centre", new Vector2(0.63f, 0.63f), materiaux, police);
        AjouterRepere(zones.Find("PontArriere").GetComponent<TeleportationArea>(), "Arrière", new Vector2(0.68f, 0.68f), materiaux, police);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static BoxCollider Surface(GameObject bateau, string nom) =>
        ConfigurerBateauAaron.Trouver(bateau, nom).GetComponent<BoxCollider>();

    private static void DegagerViseeRampe(GameObject bateau, Transform centre)
    {
        Bounds pont = Surface(bateau, "ClosedDeckCollision").bounds;
        Vector3 position = centre.position;
        float positionZ = pont.center.z - 0.25f;
        if (Mathf.Approximately(position.z, positionZ))
            return;

        // En retrait du mât, le rayon courbe peut atteindre la rampe.
        Undo.RecordObject(centre, "Dégager la visée vers la rampe");
        position.z = positionZ;
        centre.position = position;
        EditorSceneManager.MarkSceneDirty(centre.gameObject.scene);
    }

    private static void VerifierSol(GameObject bateau, Vector3 sol, string nom)
    {
        bool support = Physics.Raycast(sol + Vector3.up * 0.12f, Vector3.down, out RaycastHit hit, 0.18f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.transform.IsChildOf(bateau.transform)
            && Vector3.Angle(hit.normal, Vector3.up) <= 15f;
        bool obstacle = Physics.CheckCapsule(sol + Vector3.up * 0.32f, sol + Vector3.up * 1.55f, 0.27f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (!support || obstacle)
            throw new InvalidOperationException($"L’arrivée « {nom} » doit être dégagée et sur un sol plat.");
    }

    private static void AjouterAncre(Transform zones, TeleportationArea modele, string nom, string texte,
        Vector3 sol, Vector3 orientation, Vector2 emprise, Material[] materiaux, TMP_FontAsset police)
    {
        var zone = new GameObject(nom);
        Undo.RegisterCreatedObjectUndo(zone, "Ajouter une destination");
        zone.transform.SetParent(zones, false);
        zone.transform.SetPositionAndRotation(sol + Vector3.up * 0.006f, Quaternion.LookRotation(orientation));
        Vector3 echelle = zone.transform.lossyScale;
        BoxCollider cible = zone.AddComponent<BoxCollider>();
        cible.size = new Vector3(emprise.x / echelle.x, 0.008f / echelle.y, emprise.y / echelle.z);

        var ancre = zone.AddComponent<TeleportationAnchor>();
        ancre.teleportAnchorTransform = zone.transform;
        ancre.teleportationProvider = modele.teleportationProvider;
        ancre.interactionLayers = modele.interactionLayers;
        ancre.teleportTrigger = modele.teleportTrigger;
        ancre.matchOrientation = MatchOrientation.TargetUpAndForward;
        ancre.matchDirectionalInput = false;
        ancre.filterSelectionByHitNormal = true;
        ancre.upNormalToleranceDegrees = modele.upNormalToleranceDegrees;
        ancre.colliders.Clear();
        ancre.colliders.Add(cible);
        AjouterRepere(ancre, texte, emprise, materiaux, police);
    }

    private static void AjouterRepere(BaseTeleportationInteractable cible, string texte, Vector2 taille,
        Material[] materiaux, TMP_FontAsset police)
    {
        var objet = new GameObject("RepereSol");
        Undo.RegisterCreatedObjectUndo(objet, "Ajouter un repère au sol");
        objet.transform.SetParent(cible.transform, false);
        Vector3 echelle = cible.transform.lossyScale;
        objet.transform.localPosition = Vector3.up * (0.012f / echelle.y);
        objet.transform.localScale = new Vector3(taille.x / echelle.x, 1f / echelle.y, taille.y / echelle.z);
        objet.AddComponent<MeshFilter>().sharedMesh = Maillage(texte);
        var rendu = objet.AddComponent<MeshRenderer>();
        rendu.sharedMaterials = new[] { materiaux[0], materiaux[1] };
        rendu.shadowCastingMode = ShadowCastingMode.Off;

        var etiquette = new GameObject("Libelle");
        etiquette.transform.SetParent(objet.transform, false);
        etiquette.transform.SetLocalPositionAndRotation(new Vector3(0f, 0.008f, -0.17f), Quaternion.Euler(90f, 0f, 0f));
        etiquette.transform.localScale = Vector3.one * 0.19f;
        var label = etiquette.AddComponent<TextMeshPro>();
        label.font = police;
        label.text = texte;
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        label.enableAutoSizing = true;
        label.fontSizeMin = 1.5f;
        label.fontSizeMax = 4.5f;
        label.rectTransform.sizeDelta = new Vector2(3.6f, 0.9f);
        label.color = new Color(0.93f, 1f, 0.98f);

        var etat = objet.AddComponent<RepereTeleportation>();
        var reglages = new SerializedObject(etat);
        reglages.FindProperty("cible").objectReferenceValue = cible;
        reglages.FindProperty("repere").objectReferenceValue = rendu;
        reglages.FindProperty("fond").objectReferenceValue = materiaux[0];
        reglages.FindProperty("normal").objectReferenceValue = materiaux[1];
        reglages.FindProperty("vise").objectReferenceValue = materiaux[2];
        reglages.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Mesh Maillage(string texte)
    {
        string chemin = Dossier + "Repere" + texte + ".asset";
        Mesh existant = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
        if (existant != null)
            return existant;

        var points = new List<Vector3>();
        var fond = new List<int>();
        var signe = new List<int>();
        const int segments = 48;
        for (int i = 0; i < segments; i++)
        {
            float a = i * 2f * Mathf.PI / segments;
            float b = (i + 1) * 2f * Mathf.PI / segments;
            Vector2 p = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 q = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
            Triangle(points, fond, Vector2.zero, p * 0.5f, q * 0.5f, 0f);
            Triangle(points, signe, p * 0.44f, p * 0.50f, q * 0.50f);
            Triangle(points, signe, p * 0.44f, q * 0.50f, q * 0.44f);
        }

        void Ligne(float x1, float y1, float x2, float y2, float largeur = 0.030f)
        {
            var a = new Vector2(x1, y1);
            var b = new Vector2(x2, y2);
            Vector2 cote = Vector2.Perpendicular(b - a).normalized * (largeur / 2f);
            Triangle(points, signe, a + cote, b + cote, b - cote);
            Triangle(points, signe, a + cote, b - cote, a - cote);
        }

        switch (texte)
        {
            case "Pêche":
                Ligne(-0.18f, 0f, 0.04f, 0.23f, 0.045f);
                Ligne(0.04f, 0.23f, 0.16f, 0.17f);
                Ligne(0.16f, 0.17f, 0.16f, 0.02f, 0.018f);
                Ligne(0.13f, 0.02f, 0.19f, 0.02f, 0.04f);
                break;
            case "Outils":
                Ligne(-0.16f, 0.01f, 0.10f, 0.18f, 0.06f);
                Ligne(0.10f, 0.18f, 0.06f, 0.27f);
                Ligne(0.10f, 0.18f, 0.21f, 0.18f);
                break;
            case "Dépôt":
                Ligne(-0.17f, 0.20f, 0.17f, 0.20f);
                Ligne(-0.17f, 0.20f, -0.13f, 0f);
                Ligne(0.17f, 0.20f, 0.13f, 0f);
                Ligne(-0.13f, 0f, 0.13f, 0f);
                Ligne(0f, 0.30f, 0f, 0.12f);
                break;
            default:
                Ligne(0f, 0.01f, 0f, 0.25f, 0.045f);
                Ligne(0f, 0.25f, -0.12f, 0.13f);
                Ligne(0f, 0.25f, 0.12f, 0.13f);
                break;
        }

        if (texte == "Pêche" || texte == "Outils" || texte == "Dépôt")
            Triangle(points, signe, new Vector2(-0.058f, 0.32f), new Vector2(0.058f, 0.32f), new Vector2(0f, 0.41f));

        var mesh = new Mesh { name = "Repère " + texte, subMeshCount = 2 };
        mesh.SetVertices(points);
        mesh.SetTriangles(fond, 0);
        mesh.SetTriangles(signe, 1);
        mesh.RecalculateNormals();
        AssetDatabase.CreateAsset(mesh, chemin);
        return mesh;
    }

    private static void Triangle(List<Vector3> points, List<int> indices, Vector2 a, Vector2 b, Vector2 c, float h = 0.001f)
    {
        int debut = points.Count;
        points.Add(new Vector3(a.x, h, a.y));
        points.Add(new Vector3(b.x, h, b.y));
        points.Add(new Vector3(c.x, h, c.y));
        bool direct = Vector3.Cross(points[debut + 1] - points[debut], points[debut + 2] - points[debut]).y > 0f;
        indices.Add(debut);
        indices.Add(debut + (direct ? 1 : 2));
        indices.Add(debut + (direct ? 2 : 1));
    }

    private static Material CreerMateriau(string nom, Color couleur)
    {
        string chemin = Dossier + nom + ".mat";
        Material existant = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (existant != null)
            return existant;
        var materiau = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = nom, color = couleur };
        AssetDatabase.CreateAsset(materiau, chemin);
        return materiau;
    }
}
