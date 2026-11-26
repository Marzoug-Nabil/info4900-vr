using System;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

internal static class AjouterEchelleAaron
{
    private const string SceneTest = "Assets/_Dev/Aaron/Aaron_Test.unity";
    private const string Dossier = IntegrerBateauOfficielAaron.DossierAmenagement;

    [MenuItem("Outils/Aaron/Ajouter l’échelle de remontée")]
    public static void Ajouter()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != SceneTest || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Ouvrir Aaron_Test en mode édition.");

        Ajouter(scene);
    }

    internal static void Ajouter(Scene scene)
    {
        GameObject[] racines = scene.GetRootGameObjects();
        GameObject bateau = racines.Single(objet => objet.name == "Bateau");
        if (bateau.transform.Find("EchelleBabord") != null)
            return;

        XROrigin rig = racines.SelectMany(objet => objet.GetComponentsInChildren<XROrigin>(true)).Single();
        TeleportationProvider teleportation = rig.GetComponentsInChildren<TeleportationProvider>(true).Single();
        Bounds coque = ConfigurerBateauAaron.Trouver(bateau, "StylShip_Body").GetComponent<Renderer>().bounds;
        BoxCollider pont = ConfigurerBateauAaron.Trouver(bateau, "ClosedDeckCollision").GetComponent<BoxCollider>();
        float eau = racines.Single(objet => objet.name == "EauJour").transform.position.y;
        float z = pont.bounds.max.z - 0.29f;
        var arrivee = new Vector3(pont.bounds.min.x + 0.55f, pont.bounds.max.y + 0.015f, z);
        VerifierArrivee(arrivee, pont);

        Material metal = Materiau("MetalEchelle", new Color(0.65f, 0.55f, 0.35f), 0.32f);
        Material prise = Materiau("PriseEchelle", new Color(0.035f, 0.66f, 0.56f), 0.12f);
        var ancrage = new Vector3(coque.min.x - 0.23f, eau, z);
        Transform echelle = CreerRepere("EchelleBabord", bateau.transform, ancrage);
        Undo.RegisterCreatedObjectUndo(echelle.gameObject, "Ajouter l’échelle de remontée");
        Transform palier = CreerRepere("ArriveePont", echelle, arrivee);
        Transform acces = CreerRepere("PriseRemontee", echelle, ancrage);

        float haut = pont.bounds.max.y + 1.23f;
        float bas = eau - 0.40f;
        const float demiLargeur = 0.285f;
        foreach (float cote in new[] { -1f, 1f })
        {
            Vector3 milieu = new Vector3(ancrage.x, (haut + bas) / 2f, z + cote * demiLargeur);
            CreerPiece("Montant", echelle, milieu, new Vector3(0.065f, haut - bas, 0.065f), metal);
            foreach (float hauteur in new[] { eau + 0.95f, pont.bounds.max.y + 0.82f })
            {
                var fixation = new Vector3(ancrage.x + 0.17f, hauteur, milieu.z);
                CreerPiece("Fixation", echelle, fixation, new Vector3(0.41f, 0.085f, 0.10f), metal);
            }
        }

        const int nombreBarreaux = 13;
        var selection = acces.gameObject.AddComponent<RetourParEchelle>();
        var reglages = new SerializedObject(selection);
        reglages.FindProperty("joueur").objectReferenceValue = rig;
        reglages.FindProperty("teleportation").objectReferenceValue = teleportation;
        reglages.FindProperty("arrivee").objectReferenceValue = palier;
        reglages.ApplyModifiedPropertiesWithoutUndo();
        for (int i = 0; i < nombreBarreaux; i++)
        {
            var milieu = new Vector3(ancrage.x, eau - 0.30f + i * 0.30f, z);
            bool accessible = i <= 2;
            GameObject barreau = CreerPiece($"Barreau{i + 1:00}", accessible ? acces : echelle, milieu,
                new Vector3(0.085f, 0.055f, 0.57f), accessible ? prise : metal, accessible);
            if (accessible)
                selection.colliders.Add(barreau.GetComponent<BoxCollider>());
        }
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static void VerifierArrivee(Vector3 arrivee, BoxCollider pont)
    {
        Vector3 bas = arrivee + Vector3.up * 0.30f;
        Vector3 haut = arrivee + Vector3.up * 1.48f;
        if (!pont.Raycast(new Ray(arrivee + Vector3.up * 0.30f, Vector3.down), out _, 0.4f) ||
            Physics.CheckCapsule(bas, haut, 0.26f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            throw new InvalidOperationException("Le point de remontée ne dispose pas d’un passage dégagé sur le pont.");
    }

    private static Transform CreerRepere(string nom, Transform parent, Vector3 position)
    {
        var repere = new GameObject(nom).transform;
        repere.SetParent(parent, false);
        repere.position = position;
        return repere;
    }

    private static GameObject CreerPiece(string nom, Transform parent, Vector3 position, Vector3 taille,
        Material materiau, bool garderCollider = false)
    {
        GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
        piece.name = nom;
        piece.transform.SetParent(parent, false);
        piece.transform.position = position;
        Vector3 echelle = parent.lossyScale;
        piece.transform.localScale = new Vector3(taille.x / echelle.x, taille.y / echelle.y, taille.z / echelle.z);
        piece.GetComponent<MeshRenderer>().sharedMaterial = materiau;
        if (!garderCollider)
            UnityEngine.Object.DestroyImmediate(piece.GetComponent<BoxCollider>());
        return piece;
    }

    private static Material Materiau(string nom, Color couleur, float metal)
    {
        string chemin = Dossier + nom + ".mat";
        Material materiau = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (materiau != null)
            return materiau;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            throw new InvalidOperationException("Le shader URP Lit est introuvable.");
        materiau = new Material(shader) { name = nom, color = couleur };
        materiau.SetFloat("_Metallic", metal);
        materiau.SetFloat("_Smoothness", 0.28f);
        AssetDatabase.CreateAsset(materiau, chemin);
        return materiau;
    }
}
