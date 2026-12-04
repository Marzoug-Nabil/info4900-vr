# Guide débutant : Unity + Git

Tout ce qu'il faut pour travailler sur le projet, sans rien connaître de Unity ni de Git.
Pour l'organisation des dossiers, voir [STRUCTURE.md](STRUCTURE.md).

---

## 1. Installation (une seule fois)

1. **Git**
   - Windows : installer [Git for Windows](https://git-scm.com/download/win). Ça installe aussi **Git Bash**, le terminal qu'on utilise.
   - Mac / Linux : Git est souvent déjà installé (`git --version` pour vérifier).
2. **Git LFS** (pour les gros fichiers : modèles 3D, textures, sons). Ouvrir Git Bash et taper :
   ```bash
   git lfs install
   ```
3. **Unity Hub**, puis dans *Installs → Install Editor* : la version **6000.3.25f1**, avec le module **Android Build Support** (cocher aussi OpenJDK et Android SDK & NDK).
4. **Récupérer le projet** :
   ```bash
   git clone https://github.com/Marzoug-Nabil/info4900-vr.git
   ```
5. **Ouvrir le projet** : Unity Hub → *Add → Add project from disk* → choisir le dossier `info4900-vr`.
   La première ouverture est longue (10 minutes et plus). C'est normal.

---

## 2. Chaque fois que tu travailles

> **Ouvrir un terminal dans le projet**
> Windows : clic droit dans le dossier `info4900-vr` → *Open Git Bash here*.
> Mac / Linux : ouvrir un terminal et faire `cd` jusqu'au dossier `info4900-vr`.

### Avant de commencer
```bash
git pull
```
Ça récupère le travail des autres. Fais-le **avant** d'ouvrir Unity, ou après avoir sauvegardé dans Unity.

### Pendant
- Ouvre **ta** scène de test dans `Assets/_Dev/<TonNom>/` (crée-la si elle n'existe pas : `<TonNom>_Test.unity`).
- Travaille seulement dans **ton** dossier et dans **tes** prefabs (voir le tableau dans STRUCTURE.md).
- Sauvegarde souvent dans Unity : **Ctrl+S**.

### À la fin (ou dès que quelque chose marche)
1. Dans Unity : **Ctrl+S**, puis **File → Save Project**.
2. Vérifie qu'il n'y a **aucune erreur rouge** dans la Console de Unity.
3. Dans le terminal :
   ```bash
   git status
   ```
   Regarde la liste. Si tu vois ces fichiers **sans avoir changé de réglage**, annule-les (Unity les modifie tout seul, surtout après un build) :
   ```bash
   git restore ProjectSettings/ProjectSettings.asset ProjectSettings/UnityConnectSettings.asset
   ```
4. Envoie ton travail :
   ```bash
   git add -A
   git commit -m "ce que j'ai fait"
   git pull
   git push
   ```
   Exemple de message : `"Poissons qui nagent + hitbox"`.

> `git add -A` ajoute tout, y compris les fichiers `.meta`. C'est voulu : **un fichier sans son `.meta` casse le projet chez les autres.**

---

## 3. Créer un objet pour le jeu

1. Construis ton objet dans ta scène de test.
2. Quand il marche, **glisse-le** de la *Hierarchy* vers `Assets/_Projet/Prefabs/<ta catégorie>/`. Ça crée un **prefab**.
3. Tes scripts vont dans `Assets/_Projet/Scripts/`.
4. Dis à Aaron que ton prefab est prêt : c'est lui qui le place dans les vraies scènes.

---

## 4. Ajouter un asset de l'Asset Store

1. Sur le site de l'Asset Store, clique sur **Add to My Assets**.
2. Dans Unity : **Window → Package Manager → My Assets** → choisis le pack → **Download**, puis **Import**.
3. Dans la fenêtre d'import, **décoche ce dont tu n'as pas besoin** (scènes de démo, autres modèles). Garde quand même les `.fbx` (modèles) et les textures de ce que tu utilises.
4. Si l'objet est **rose** : *Window → Rendering → Render Pipeline Converter → Material Upgrade*.
5. Ajoute une ligne dans [CREDITS.md](../CREDITS.md) : nom, lien, auteur, licence, dossier.
6. Envoie le tout (section 2) : le pack, ses `.meta` et CREDITS.md.

> **Ne déplace ou renomme jamais un fichier en dehors de Unity** (explorateur de fichiers, Finder). Fais-le dans la fenêtre *Project* de Unity, sinon les liens cassent.

---

## 5. Tester dans le casque

1. Branche le Quest en USB-C (mode développeur activé), mets-le et accepte « Autoriser le débogage USB ».
2. **File → Build Profiles** → *Add Build Profile* → **Android** → renomme-le à ton nom.
3. Dans ton profil : coche **Override Global Scenes** et ajoute ta scène de test.
4. **Build And Run**. Enregistre l'APK dans un dossier `Builds/`, en dehors de `Assets/`.

Pour tester sans casque : importe le sample **XR Device Simulator** (Package Manager → XR Interaction Toolkit → Samples) et glisse son prefab dans ta scène.

---

## 6. Les 5 règles d'or

1. `git pull` **avant** de travailler.
2. Travaille seulement dans **ton** dossier `_Dev/<TonNom>/` et **tes** prefabs.
3. Envoie seulement du travail **sans erreur rouge** dans la Console.
4. Déplace et renomme les fichiers **seulement dans Unity**.
5. En cas de doute : **demande avant de forcer quoi que ce soit**.

---

## 7. Problèmes fréquents

| Problème | Cause | Solution |
|---|---|---|
| Objet **rose** | Matériau incompatible avec URP | *Window → Rendering → Render Pipeline Converter → Material Upgrade* |
| Modèle invisible ou erreur « not a valid FBX » | Git LFS n'était pas installé au moment du pull | `git lfs install` puis `git lfs pull` |
| « The referenced script is missing » | Un fichier n'a pas encore été envoyé par quelqu'un | `git pull`. Si ça persiste, préviens le groupe |
| Objet en **rouge** dans la Hierarchy (Missing Prefab) | Prefab manquant | Même chose : `git pull`, puis préviens le groupe |
| Erreurs rouges dans la Console après un pull | Quelqu'un a envoyé du code qui ne compile pas | Préviens le groupe. N'envoie rien tant que ce n'est pas réglé |
| `git pull` refuse : « Your local changes would be overwritten » | Tu as du travail pas encore envoyé | Fais d'abord `git add -A` et `git commit -m "..."`, puis `git pull` |

### Conflit

Si `git pull` affiche **« CONFLICT »**, c'est que quelqu'un a modifié les mêmes fichiers que toi.
1. Tape `git merge --abort`. Ton travail (déjà commité) est en sécurité sur ton ordi.
2. Demande à Noah (intégration) de t'aider à régler le conflit.

Ça arrive rarement si chacun reste dans son dossier.
