# Structure du projet et façon de travailler

## Arborescence

```
Assets/
├── _Projet/                         ← le jeu final
│   ├── Scenes/
│   │   ├── 01_Bateau.unity          ← scène 1 : pêche sur le bateau
│   │   └── 02_SousLeau.unity        ← scène 2 : sous l'eau
│   ├── Prefabs/
│   │   ├── Eau/                     ← Issa
│   │   ├── Bateau/                  ← Aaron
│   │   ├── Objets/                  ← Noah
│   │   ├── Poissons/                ← Nabil
│   │   └── Decor/                   ← Ayoube
│   ├── Scripts/                     ← scripts partagés
│   ├── Materials/
│   ├── Models/
│   └── Audio/
│
├── _Dev/                            ← zone de test perso (pas dans le jeu final)
│   ├── Issa/     Issa_Test.unity
│   ├── Aaron/    Aaron_Test.unity
│   ├── Noah/     Noah_Test.unity
│   ├── Nabil/    Nabil_Test.unity
│   └── Ayoube/   Ayoube_Test.unity
│
└── ThirdParty/                      ← assets externes (Asset Store, modèles téléchargés)
```

Les autres dossiers (`Samples`, `VRTemplateAssets`, `XR`, `XRI`, `TextMesh Pro`, `Settings`) viennent du template VR. **On n'y touche pas.**

## Principe

1. Chacun travaille dans **sa scène de test** (`_Dev/<nom>/`).
2. Ce qui est prêt devient un **prefab** dans `_Projet/Prefabs/<catégorie>/`.
3. **Aaron** place les prefabs dans les vraies scènes (`01_Bateau`, `02_SousLeau`).

> Seul Aaron modifie les vraies scènes. Pour y changer quelque chose, modifiez le prefab ou demandez-lui.

## Qui fait quoi (Jalon 2)

| Membre | Livre | Dossier |
|---|---|---|
| Issa | Système d'eau | `Prefabs/Eau/` |
| Aaron | Bateau + points clés (spawn, dépôt, arrivée du bateau, saut) + intégration des scènes | `Prefabs/Bateau/`, `Scenes/` |
| Noah | Objets du joueur : canne, arc, filet, harpon | `Prefabs/Objets/` |
| Nabil | Poissons : modèles, comportement, hitbox | `Prefabs/Poissons/` |
| Ayoube | Décor (ciel, arrière-plan) + effets sonores | `Prefabs/Decor/`, `Audio/` |

## Règles Git

On travaille tous sur `main`. Étapes détaillées pour envoyer son travail : [guide débutant](GUIDE_DEBUTANT.md#2-chaque-fois-que-tu-travailles).

1. **`git pull`** avant de commencer.
2. On pousse **seulement du code qui compile** (aucune erreur rouge dans la console Unity).
3. On touche seulement à **son dossier** `_Dev/<nom>/` et à **ses prefabs**.
4. Si vous modifiez **ProjectSettings** (tags, layers, physique) ou ajoutez un **package**, prévenez le groupe.
5. Une branche seulement pour un changement risqué ou long (ex. gros changement dans un script partagé).
6. Ne jamais committer `Library/`, `Temp/`, `Logs/` ou les builds (`.apk`).

## Noms

- Scènes de test : `<Nom>_Test.unity`
- Prefabs et scripts : en PascalCase, ex. `CanneAPeche.prefab`, `PoissonComportement.cs`
- Assets téléchargés : dans `ThirdParty/` + ajouter la source dans [CREDITS.md](../CREDITS.md)

## Configuration (une fois par membre)

```bash
git lfs install
git config merge.unityyamlmerge.driver "<chemin Unity>/Editor/Data/Tools/UnityYAMLMerge merge -p %O %B %A %A"
```

`<chemin Unity>` = dossier d'installation de Unity 6000.3.25f1 (voir Unity Hub → Installs → icône engrenage → Show in folder).
