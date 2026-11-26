using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Petit texte qui monte et s'efface dans le monde (ex. « +12 $ »). Les objets sont réutilisés.
/// Exemple : TexteFlottant.Afficher("+12 $", position, Color.yellow);
/// </summary>
public class TexteFlottant : MonoBehaviour
{
    static readonly Stack<TexteFlottant> libres = new Stack<TexteFlottant>();

    TextMeshPro texte;
    Vector3 depart;
    Color couleur;
    float debut, duree;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reinitialiser() => libres.Clear();

    public static void Afficher(string contenu, Vector3 position, Color couleur, float taille = 0.5f, float duree = 1.4f)
    {
        TexteFlottant t = null;
        while (t == null && libres.Count > 0) t = libres.Pop(); // ignore ceux détruits au changement de scène
        if (t == null)
        {
            var go = new GameObject("TexteFlottant");
            t = go.AddComponent<TexteFlottant>();
            t.texte = go.AddComponent<TextMeshPro>();
            t.texte.alignment = TextAlignmentOptions.Center;
            t.texte.fontStyle = FontStyles.Bold;
            t.texte.textWrappingMode = TextWrappingModes.NoWrap;
            t.texte.rectTransform.sizeDelta = new Vector2(4f, 1f);
        }

        t.texte.text = contenu;
        t.texte.fontSize = taille;
        t.couleur = couleur;
        t.texte.color = couleur;
        t.depart = position;
        t.debut = Time.time;
        t.duree = duree;
        t.transform.position = position;
        t.gameObject.SetActive(true);
    }

    void Update()
    {
        float k = (Time.time - debut) / duree;
        if (k >= 1f)
        {
            gameObject.SetActive(false);
            libres.Push(this);
            return;
        }

        transform.position = depart + Vector3.up * (0.4f * k);
        var c = couleur;
        c.a = 1f - k * k;
        texte.color = c;

        var cam = Camera.main;
        if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
    }
}
