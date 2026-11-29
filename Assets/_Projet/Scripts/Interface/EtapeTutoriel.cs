using System;
using UnityEngine;

// Une étape du tutoriel : ce qu'on affiche, et ce que le joueur doit faire pour passer à la suivante.
[Serializable]
public class EtapeTutoriel
{
    // (Ne pas changer l'ordre : les valeurs sont enregistrées dans le prefab. Ajouter à la fin.)
    public enum Condition
    {
        CannePrise,      // le joueur tient la canne
        LigneALEau,      // l'appât (flotteur) est dans l'eau
        Morsure,         // un poisson mord
        Ferre,           // le poisson est ferré
        Epuise,          // le poisson est épuisé
        Ramene,          // le poisson est sorti de l'eau
        Livre,           // le poisson est déposé (glacière) et compté
        Suivant,         // le joueur appuie sur le bouton « Suivant »
        Deplacement,     // le joueur s'est déplacé (joystick, téléportation ou marche réelle)
        Rotation,        // le joueur a tourné (joystick droit)
        ObjetPris,       // le joueur tient un objet (n'importe lequel)
        ArcPris,         // le joueur tient l'arc
        Page             // page d'instructions à lire (boutons Suivant / Précédent)
    }

    [Tooltip("Titre de la partie, affiché en haut (ex. « Se déplacer »)")]
    public string chapitre;
    public string titre;
    [TextArea(2, 5)] public string texte;
    public Condition condition;
    [Tooltip("Image affichée à droite du texte (facultatif)")]
    public Sprite image;

    public EtapeTutoriel(string chapitre, string titre, string texte, Condition condition)
    {
        this.chapitre = chapitre;
        this.titre = titre;
        this.texte = texte;
        this.condition = condition;
    }
}
