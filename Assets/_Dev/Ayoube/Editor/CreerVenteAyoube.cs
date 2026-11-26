using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menu Outils → Ayoube → Créer la vente : crée la table des prix, le seau de vente (avec le montant
/// d'argent au-dessus) et le panneau des prix, dans Prefabs/Decor/Vente/.
/// Relancer le menu regénère les prefabs (les prix déjà réglés dans la table sont gardés).
/// Pour changer le seau ou le panneau : modifier ce script, pas le prefab.
/// </summary>
public static class CreerVenteAyoube
{
    const string Dossier = "Assets/_Projet/Prefabs/Decor/Vente";
    const string DossierMateriaux = "Assets/_Projet/Materials/Vente";
    const string CheminTable = Dossier + "/Resources/TablePrix.asset";
    const string CheminSeau = Dossier + "/Seau.prefab";
    const string CheminTableau = Dossier + "/TableauPrix.prefab";

    // Prix au kg proposés au départ (modifiables ensuite dans TablePrix.asset).
    static readonly Dictionary<string, float> PrixDepart = new Dictionary<string, float>
    {
        { "Espece_Fish1", 4f }, { "Espece_Fish2", 6f }, { "Espece_Fish3", 8f },
        { "Espece_Mantaray", 15f }, { "Espece_Shark", 25f }, { "Espece_Dolphin", 30f },
        { "Espece_Fish2Dore", 40f }, { "Espece_Whale", 50f },
    };

    [MenuItem("Outils/Ayoube/Créer la vente (table des prix, seau, tableau)")]
    static void Creer()
    {
        Directory.CreateDirectory(Dossier + "/Resources");
        Directory.CreateDirectory(DossierMateriaux);

        MettreAJourTable();
        var bois = Materiau("Seau_Bois", new Color(0.45f, 0.28f, 0.14f), 0.1f);
        var metal = Materiau("Seau_Metal", new Color(0.55f, 0.57f, 0.6f), 0.7f);
        var panneau = Materiau("Tableau_Fond", new Color(0.08f, 0.1f, 0.14f), 0f);

        CreerSeau(bois, metal);
        CreerTableau(panneau, bois);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"Vente créée : {CheminTable}, {CheminSeau}, {CheminTableau}. " +
                  "Relancer aussi « Installer les sons » pour ajouter le son de vente à la banque.");
    }

    [MenuItem("Outils/Ayoube/Placer le seau et le tableau dans la scène ouverte")]
    static void Placer()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path.Contains("_Projet/Scenes") &&
            !EditorUtility.DisplayDialog("Vraie scène", "Cette scène appartient à Aaron. Continuer quand même ?", "Oui", "Annuler"))
            return;

        var seau = AssetDatabase.LoadAssetAtPath<GameObject>(CheminSeau);
        var tableau = AssetDatabase.LoadAssetAtPath<GameObject>(CheminTableau);
        if (seau == null || tableau == null)
        {
            Creer();
            seau = AssetDatabase.LoadAssetAtPath<GameObject>(CheminSeau);
            tableau = AssetDatabase.LoadAssetAtPath<GameObject>(CheminTableau);
        }

        foreach (var vieux in Object.FindObjectsByType<SeauVente>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(vieux.gameObject);
        foreach (var vieux in Object.FindObjectsByType<TableauPrix>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(vieux.gameObject);

        // Devant le joueur : le seau à droite, le tableau un peu plus loin à gauche.
        Vector3 origine = Vector3.zero;
        Vector3 avant = Vector3.forward;
        var xr = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        if (xr != null)
        {
            origine = xr.transform.position;
            avant = Vector3.ProjectOnPlane(xr.transform.forward, Vector3.up).normalized;
        }
        Vector3 droite = Vector3.Cross(Vector3.up, avant);

        var go = (GameObject)PrefabUtility.InstantiatePrefab(seau, scene);
        go.transform.position = AuSol(origine + avant * 0.9f + droite * 0.7f);
        Undo.RegisterCreatedObjectUndo(go, "Seau de vente");

        var panneau = (GameObject)PrefabUtility.InstantiatePrefab(tableau, scene);
        panneau.transform.position = AuSol(origine + avant * 1.6f - droite * 0.8f);
        panneau.transform.rotation = Quaternion.LookRotation(avant); // le texte se lit côté joueur
        Undo.RegisterCreatedObjectUndo(panneau, "Tableau des prix");

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = go;
    }

    static Vector3 AuSol(Vector3 p)
    {
        if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 6f)) return hit.point;
        return p;
    }

    // ---------- Table des prix ----------

    static void MettreAJourTable()
    {
        var table = AssetDatabase.LoadAssetAtPath<TablePrix>(CheminTable);
        if (table == null)
        {
            table = ScriptableObject.CreateInstance<TablePrix>();
            AssetDatabase.CreateAsset(table, CheminTable);
        }

        var lignes = new List<TablePrix.Ligne>(table.lignes ?? new TablePrix.Ligne[0]);
        foreach (var guid in AssetDatabase.FindAssets("t:EspecePoisson"))
        {
            var chemin = AssetDatabase.GUIDToAssetPath(guid);
            var espece = AssetDatabase.LoadAssetAtPath<EspecePoisson>(chemin);
            if (espece == null || lignes.Exists(l => l.espece == espece)) continue; // prix déjà réglé : on garde

            PrixDepart.TryGetValue(Path.GetFileNameWithoutExtension(chemin), out float prix);
            lignes.Add(new TablePrix.Ligne { espece = espece, prixParKg = prix > 0f ? prix : table.prixParKgDefaut });
        }
        table.lignes = lignes.ToArray();
        EditorUtility.SetDirty(table);
    }

    // ---------- Seau ----------

    static void CreerSeau(Material bois, Material metal)
    {
        var racine = new GameObject("Seau");

        const float rayon = 0.22f, hauteur = 0.34f, epaisseur = 0.025f;
        const int murs = 12;

        // Fond
        var fond = Cube("Fond", racine.transform, new Vector3(0f, epaisseur * 0.5f, 0f),
                        new Vector3(rayon * 2f, epaisseur, rayon * 2f), bois);

        // Parois : 12 planches en cercle, avec collider pour que les poissons tombent dedans.
        float largeur = 2f * Mathf.PI * rayon / murs * 1.08f;
        for (int i = 0; i < murs; i++)
        {
            float a = i * 360f / murs;
            var mur = Cube("Paroi" + i, racine.transform, Vector3.zero, new Vector3(largeur, hauteur, epaisseur), bois);
            mur.transform.localRotation = Quaternion.Euler(0f, a, 0f);
            mur.transform.localPosition = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, hauteur * 0.5f, rayon);
        }

        // Cerclage métallique (décor, sans collider)
        foreach (float y in new[] { 0.08f, hauteur - 0.05f })
            for (int i = 0; i < murs; i++)
            {
                float a = i * 360f / murs;
                var c = Cube("Cerclage", racine.transform, Vector3.zero, new Vector3(largeur, 0.02f, epaisseur + 0.008f), metal);
                Object.DestroyImmediate(c.GetComponent<Collider>());
                c.transform.localRotation = Quaternion.Euler(0f, a, 0f);
                c.transform.localPosition = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, y, rayon);
            }

        // Zone de vente : couvre l'ouverture, un peu plus haute que le bord.
        var zone = racine.AddComponent<BoxCollider>();
        zone.isTrigger = true;
        zone.center = new Vector3(0f, hauteur * 0.65f, 0f);
        zone.size = new Vector3(rayon * 1.7f, hauteur * 0.8f, rayon * 1.7f);

        var seau = racine.AddComponent<SeauVente>();
        var so = new SerializedObject(seau);
        var fondPoint = new GameObject("PointAspiration").transform;
        fondPoint.SetParent(racine.transform, false);
        fondPoint.localPosition = new Vector3(0f, 0.08f, 0f);
        so.FindProperty("pointAspiration").objectReferenceValue = fondPoint;
        so.FindProperty("compterDansCarnet").boolValue = true; // la vente compte pour le quota de la scène
        so.ApplyModifiedPropertiesWithoutUndo();

        // Montant d'argent au-dessus du seau
        var montant = new GameObject("Montant");
        montant.transform.SetParent(racine.transform, false);
        montant.transform.localPosition = new Vector3(0f, hauteur + 0.28f, 0f);
        var tmp = montant.AddComponent<TextMeshPro>();
        tmp.text = "0 $";
        tmp.fontSize = 0.8f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(1.5f, 0.4f);
        var affichage = montant.AddComponent<AffichageArgent>();
        var so2 = new SerializedObject(affichage);
        so2.FindProperty("texte").objectReferenceValue = tmp;
        so2.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(racine, CheminSeau);
        Object.DestroyImmediate(racine);
    }

    // ---------- Tableau des prix ----------

    static void CreerTableau(Material fond, Material bois)
    {
        var racine = new GameObject("TableauPrix");

        Cube("Poteau", racine.transform, new Vector3(0f, 0.5f, 0.04f), new Vector3(0.07f, 1f, 0.05f), bois);
        Cube("Cadre", racine.transform, new Vector3(0f, 1.35f, 0.02f), new Vector3(1.06f, 0.76f, 0.03f), bois);
        Cube("Panneau", racine.transform, new Vector3(0f, 1.35f, 0f), new Vector3(1f, 0.7f, 0.03f), fond);

        // Texte côté -Z (le joueur est du côté -Z du panneau, voir Placer).
        var t = new GameObject("Texte");
        t.transform.SetParent(racine.transform, false);
        t.transform.localPosition = new Vector3(0f, 1.35f, -0.02f);
        var tmp = t.AddComponent<TextMeshPro>();
        tmp.fontSize = 0.4f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(0.9f, 0.62f);
        tmp.text = "PRIX DES POISSONS";

        var tableau = racine.AddComponent<TableauPrix>();
        var so = new SerializedObject(tableau);
        so.FindProperty("texte").objectReferenceValue = tmp;
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(racine, CheminTableau);
        Object.DestroyImmediate(racine);
    }

    // ---------- Outils ----------

    static GameObject Cube(string nom, Transform parent, Vector3 position, Vector3 echelle, Material materiau)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nom;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = echelle;
        go.GetComponent<Renderer>().sharedMaterial = materiau;
        return go;
    }

    // Matériau URP/Lit (un matériau Standard serait rose).
    static Material Materiau(string nom, Color couleur, float metallique)
    {
        string chemin = $"{DossierMateriaux}/{nom}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, chemin);
        }
        m.SetColor("_BaseColor", couleur);
        m.SetFloat("_Metallic", metallique);
        m.SetFloat("_Smoothness", 0.3f);
        EditorUtility.SetDirty(m);
        return m;
    }
}
