# Note au groupe — 2026-11-21

Salut tout le monde. J'ai vérifié la scène `01_Bateau` système par système (avec Claude Code, en lançant Unity en
ligne de commande pour tester en mode Play) et j'ai monté une scène démo jouable dans ma scène de test.
Voici ce qui a changé, ce qui vous concerne, et les tâches de chacun.

Détails techniques complets : [`docs/VERIFICATION_BATEAU.md`](VERIFICATION_BATEAU.md).

---

## 1. Ce que j'ai changé et qui touche vos systèmes

**Je n'ai modifié aucun fichier qui vous appartient** (ni vos scripts, ni vos prefabs, ni `01_Bateau`).
Les changements sont dans mes fichiers. Ceux de la scène démo sont des propositions que vous pouvez reprendre.

### Changements déjà actifs pour tout le monde (après `git pull`)

| Fichier (Noah) | Changement | Qui est touché |
|---|---|---|
| `Prefabs/Objets/CanneAPeche.prefab` | Ajout du composant **`LiaisonCannePoissons`** (script de Nabil). Avant, il était ajouté seulement en mode Play par le menu *Nabil → 6*, donc dans `01_Bateau` le flotteur coulait et aucun poisson ne mordait. Il est maintenant toujours là, y compris sur la canne du râtelier du prefab `Bateau`. | Nabil, Aaron |
| `Scripts/Objets/CanneAPeche.cs` | Quand le flotteur est dans l'eau, une ligne tendue le **fait glisser sur l'eau** au lieu de le soulever. Avant, un tour de moulinet ou le bateau qui monte sortait le flotteur de l'eau, et les poissons qui arrivaient s'enfuyaient (règle « appât hors de l'eau » de `PoissonMordeur`). | Nabil |
| `Scripts/Joueur/HauteurCamera.cs` (nouveau) | Script optionnel à mettre sur le XR Origin pour monter la caméra (`hauteurEnPlus`). Utilisé seulement dans la démo. | — |
| `_Dev/Noah/Editor/…` | Outils : **Outils → Noah → Vérifier la scène 01_Bateau** (rapport et captures dans `Logs/`), **Créer la scène démo**, **Brancher la canne aux poissons (prefab existant)**. | — |

⚠️ **Aaron :** ne lancez pas *Outils → Noah → Tout recréer* ni *Créer canne à pêche*. Ces menus regénèrent la canne, ce qui change
ses identifiants internes : le support `RodStorage` du râtelier du prefab `Bateau` perdrait sa canne. Pour ajouter un
composant à la canne, utilisez *Brancher la canne aux poissons (prefab existant)* ou demandez-moi.

### Ce que la scène démo (`_Dev/Noah/Noah_Test.unity`) fait autrement que `01_Bateau`

La démo est une copie de `01_Bateau`, regénérée par *Outils → Noah → Créer la scène démo*. Ces réglages existent
**seulement dans la démo**. Si vous les voulez dans les vraies scènes, c'est à vous de les reprendre (je peux aider) :

| Sujet | Dans la démo | À qui |
|---|---|---|
| **Eau blanche** | La caméra du joueur active *Depth Texture* et *Opaque Texture*. Le shader d'eau en a besoin, mais les deux assets URP les ont décochés. Sans ça, la mer est un plan blanc. | Issa / groupe |
| **Eau d'Issa et eau lointaine qui se mélangent** | `EauHorizonJour` passait 12 cm sous `EauJour` et les deux shaders transparents se mélangeaient. Dans la démo, l'eau lointaine a un trou de 200 × 200 m à la place de l'eau d'Issa (maillage généré par le menu). | Issa |
| **Taille du bateau** | Échelle 0,5 : bateau de 21,6 × 5,7 m, pont à 2,5 m de l'eau au lieu de 6,1 m, bastingage vers 1 m. La canne, l'arc et la flèche gardent leur taille. | Aaron |
| **Le bateau flotte** | `_Dev/Noah/FlottementDemo.cs` remplace `FlottementBateau` : houle d'environ 26 cm, inclinaison jusqu'à 1,4°. Le joueur suit le pont, mais sa caméra ne penche pas. | Aaron |
| **Poissons autour du bateau** | Zone de nage tout autour de la coque (12 m de marge, 20 poissons). `_Dev/Noah/PoissonsHorsCoque.cs` empêche les poissons de traverser la coque, car ils n'évitent pas les obstacles. | Nabil |
| **Marche au joystick** | Joystick gauche = marcher, droit = téléportation et rotation. | Aaron |
| **Mains** | Matériau de peau opaque, au lieu du bleu translucide du sample XR Hands. | — |

---

## 2. Problèmes trouvés dans vos systèmes

- **Ayoube — fichiers `.meta` absents de Git (urgent).** Le commit des sons contient les `.wav` et les scripts, mais
  **aucun `.meta`**, ni `Audio/Resources/BanqueSons.asset`, ni `Prefabs/Decor/AmbianceSonore.prefab`. Chez chacun, Unity
  invente d'autres identifiants, et les références vers les sons cassent. Fais `git add -A` de ton côté (avec tes `.meta`),
  commit et push **avant que quelqu'un d'autre envoie les siens**. Aussi : la banque contient `ArcTir`, `CanneLancer`,
  `Moulinet`, `TouchePoisson`, `PoissonAttrape`…, mais aucun script du jeu ne les joue encore.
- **Issa — eau blanche.** Voir le tableau plus haut : soit on coche *Depth Texture* et *Opaque Texture* dans
  `Assets/Settings/Project Configuration/Performance URP Config.asset` (réglage partagé, ça coûte un peu de performance sur le Quest),
  soit on les active seulement sur la caméra du joueur. **À décider ensemble.** Aussi : le tag `Water Volume` utilisé par
  `FloatingObject` n'existe pas dans *Tags and Layers*.
- **Aaron — hauteur du pont.** Dans `01_Bateau`, le pont est à 6,1 m au-dessus de l'eau : on voit à peine l'eau et le
  fil casse vite quand on remonte un poisson. Il y avait aussi chez moi une modification **non commitée** de
  `_Dev/Aaron/Editor/IntegrerSceneBateauAaron.cs` (désactive `smoothMotionEnabled` sur les manettes). Je ne l'ai pas envoyée :
  regarde si c'est la tienne.
- **Nabil — ferrage difficile.** Deux règles font souvent rater : ferrer pendant les petites touches fait fuir le
  poisson pendant 10 s, et après la vraie morsure on n'a que **1 s** pour ferrer (`fenetreFerrage` dans `Appat`).

---

## 3. Tâches

### Aaron
- Ajouter une échelle
- Mettre un fond
- Mesures du bateau (voir la taille proposée dans la démo)
- Ajouter des cercles de téléportation
- Scène, skybox

### Issa
- Faire que le personnage flotte
- Système de nage
- Oxygène
- Réparer les vagues, les pixels

### Nabil
- Réparer l'accrochage des poissons à la canne
- Système de vente
- Tutoriel : tableau / panneau
- Ajouter plus de poissons
- Attraper les poissons avec la main / un crochet

### Ayoube
- Système d'argent et valeur par poisson
- Effets sonores de la canne à pêche
- Tableau de prix
- Seau pour déposer les poissons (pour les vendre)
- Marqueur / son pour indiquer qu'on a vendu ou attrapé un poisson
- Montant d'argent qui flotte au-dessus de la boîte

### Noah
- Mécanisme pour retirer la canne à pêche avec force
- Bouton de réinitialisation (reset)
- Ajouter une corde à la flèche
- Faire couler les flèches
- La canne à pêche lance trop loin
- Mode d'accessibilité (téléportation et marche)
- Que faire de la canne quand elle tombe à l'eau (au minimum, qu'elle flotte)
- Viseur / trajectoire sur la surface

---

## 4. Rappels

- `git pull` avant de commencer. Avant de pousser : `git status`, et annulez `ProjectSettings.asset` /
  `UnityConnectSettings.asset` si vous n'avez changé aucun réglage (voir `AGENTS.md`).
- Toujours envoyer les `.meta` avec les fichiers.
- Seul Aaron modifie `01_Bateau` et `02_SousLeau`.
