/// <summary>
/// Une ligne du menu pause : un titre et quelques choix (un seul actif à la fois).
/// Tout composant de la scène qui implémente cette interface apparaît tout seul dans MenuPause.
/// </summary>
public interface IOptionMenu
{
    string Titre { get; }
    string[] Choix { get; }
    int ChoixActuel { get; }
    /// Ordre d'affichage (petit = en haut).
    int Ordre { get; }
    void Choisir(int index);
}
