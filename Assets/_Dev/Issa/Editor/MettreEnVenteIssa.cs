using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Outils > Issa > Mettre en vente l'arc et le crochet : dans la scène ouverte (01_Bateau), ajoute ObjetAVendre
// et un prix au-dessus de l'arc (vendu avec la flèche, 35 $) et du crochet court (100 $), sans les déplacer.
// La canne reste gratuite. Relançable sans doublon (à relancer si les objets sont regénérés).
static class MettreEnVenteIssa
{
    [MenuItem("Outils/Issa/Mettre en vente l'arc et le crochet")]
    static void MettreEnVente()
    {
        var arc = Trouver("Bateau/StylShip_Unity/FishingToolRack/Arc");
        var fleche = Trouver("Bateau/StylShip_Unity/FishingToolRack/Fleche");
        var crochet = Trouver("Bateau/Crochet");
        if (arc == null || fleche == null || crochet == null) return;

        Vendre(arc, "Arc", 35, new[] { arc, fleche });
        Vendre(crochet, "Crochet", 100, new[] { crochet });

        var scene = arc.gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Arc + flèche (35 $) et crochet (100 $) mis en vente dans " + scene.name);
    }

    static XRGrabInteractable Trouver(string chemin)
    {
        var go = GameObject.Find(chemin);
        var grab = go != null ? go.GetComponent<XRGrabInteractable>() : null;
        if (grab == null) Debug.LogError("Mettre en vente : objet introuvable : " + chemin);
        return grab;
    }

    static void Vendre(XRGrabInteractable principal, string nom, int prix, XRGrabInteractable[] lot)
    {
        var vente = principal.GetComponent<ObjetAVendre>();
        if (vente == null) vente = Undo.AddComponent<ObjetAVendre>(principal.gameObject);

        // Prix 15 cm au-dessus du haut du lot, au centre (enfant de l'objet principal, caché une fois acheté).
        Bounds b = new Bounds(principal.transform.position, Vector3.zero);
        foreach (var g in lot)
            foreach (var r in g.GetComponentsInChildren<Renderer>())
                if (!(r is LineRenderer)) b.Encapsulate(r.bounds);

        var ancien = principal.transform.Find("Prix");
        if (ancien != null) Undo.DestroyObjectImmediate(ancien.gameObject);
        var go = new GameObject("Prix");
        Undo.RegisterCreatedObjectUndo(go, "Prix");
        go.transform.SetParent(principal.transform, false);
        go.transform.position = new Vector3(b.center.x, b.max.y + 0.15f, b.center.z);
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = prix + " $";
        tmp.fontSize = 0.8f; // même texte que le prix de la bouteille
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(1.5f, 0.4f);

        var so = new SerializedObject(vente);
        so.FindProperty("nom").stringValue = nom;
        so.FindProperty("prix").intValue = prix;
        so.FindProperty("texte").objectReferenceValue = tmp;
        var objets = so.FindProperty("objets");
        objets.arraySize = lot.Length;
        for (int i = 0; i < lot.Length; i++) objets.GetArrayElementAtIndex(i).objectReferenceValue = lot[i];
        so.ApplyModifiedProperties();
    }
}
