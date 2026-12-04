# Présentation du projet (15 minutes)

**11 diapos en 10 minutes, puis 5 minutes de vidéo démo.** Chaque membre parle environ 2 minutes, surtout de ce qu'il a fait.
Si les 15 minutes incluent les questions, raccourcir la démo à 3 minutes.

---

## 1. Diapos (10 min)

| # | Diapo | Contenu | Clips | Qui | Durée |
|---|---|---|---|---|---|
| 1 | **Fishing for Treasure** | Titre, équipe, Quest 3 | A (fond) | Noah | 0:15 |
| 2 | **Pêcher, vendre, s'équiper, plonger** | But du jeu : trouver le trésor au fond du trou bleu, à 84 m | Schéma de la boucle | Noah | 0:45 |
| 3 | **Locomotion** | Sur le bateau : téléportation ou marche, rotation par paliers, échelle. Dans l'eau : bras et propulseur. Confort : vignette | B, C, D | Aaron | 1:15 |
| 4 | **La mer et la plongée** | Vagues, flottaison, apnée, fond à 9, 20, 42 et 110 m | E, F | Issa | 1:00 |
| 5 | **Canne et arc** | Tout se fait par le geste : lancer, ferrer, mouliner, tirer, rappeler la flèche | G, H | Noah | 1:15 |
| 6 | **Équipement** | Arc 35 $, crochet 100 $, bouteille (avec montre et lampe) 200 $, clé 2 000 $ ; filet gratuit | I | Issa | 0:45 |
| 7 | **Poissons** | 50 espèces, bancs, morsure, versions rares, plus chers en profondeur | J, K | Nabil | 1:15 |
| 8 | **Vente, interface et sons** | Seau, prix, tutoriel, sons et vibrations | L, M | Ayoube | 1:00 |
| 9 | **Architecture** | Schéma ci-dessous, Unity 6, OpenXR, XRI | Aucun | Nabil | 1:00 |
| 10 | **Problèmes et solutions** | Les 4 problèmes ci-dessous | N | Ayoube | 1:00 |
| 11 | **Qui a fait quoi** | Une ligne par membre, puis lancer la démo | Aucun | Aaron | 0:30 |

### Diapo 9 : architecture

```
Joueur (XR Origin, mains) → Objets (canne, arc, crochet) → Poissons → Argent → Équipement → Trésor
```

Tout se passe dans une seule scène (`01_Bateau`), de la surface au fond, sans chargement.

### Diapo 10 : problèmes et solutions

| Problème | Solution |
|---|---|
| La mer s'affichait toute blanche | Activer les textures de profondeur et de couleur de la caméra |
| Nager donnait l'impression de pousser un mur | Les mains créent une force, et le corps garde son élan |
| Environ 2 580 poissons, trop pour le Quest | Mettre en pause ceux à plus de 40 m |
| Les crabes entraient dans les rochers | Détecter le vrai sol sous leurs pattes |

### Diapo 11 : contributions (d'après git et `ROLES.md`)

| Membre | Résumé |
|---|---|
| **Noah** | Canne, arc, mains, nage fluide, propulseur, fond marin, trésor, intégration |
| **Issa** | Mer, flottaison, première nage, apnée, bouteille, montre, filet, achat des armes |
| **Aaron** | Bateau, téléportation, échelle, râtelier, îles, premier fond marin |
| **Nabil** | Projet Unity de départ, poissons, prix, versions rares, règles du crochet |
| **Ayoube** | Sons, vente, tableau des prix, ciel, panneaux du tutoriel |

Ne pas afficher le nombre de commits : leur taille varie trop pour comparer.

---

## 2. Clips à capturer (5 à 10 s, sans son)

| Clip | À filmer | Diapo |
|---|---|---|
| A | Vue du bateau et de la mer | 1 |
| B | Téléportation vers un cercle bleu | 3 |
| C | Nage avec les bras | 3 |
| D | Propulseur | 3 |
| E | Saut du bateau dans l'eau | 4 |
| F | Descente dans le trou bleu, lampe allumée | 4 |
| G | Canne : lancer, ferrage, moulinet | 5 |
| H | Arc : tir, poisson harponné, retour de la flèche | 5 |
| I | Achat du crochet, puis prise d'un poisson | 6 |
| J | Banc de poissons | 7 |
| K | Baudroie ou crabe doré | 7 |
| L | Vente dans le seau, avec le « +$ » | 8 |
| M | Panneau du tutoriel | 8 |
| N | Crabe qui suit la pente | 10 |

Filmer dans le casque, puis insérer des **MP4 muets en boucle** plutôt que des GIF : ils sont plus nets et plus légers.

---

## 3. Vidéo démo (5 min)

| Temps | Scène |
|---|---|
| 0:00 | Arrivée sur le bateau, tutoriel |
| 0:30 | Pêche à la canne, du lancer à la prise |
| 1:15 | Vente, puis achat de l'arc et tir |
| 2:00 | Achat du crochet et de la bouteille |
| 2:20 | Plongée, nage, prise au crochet, filet |
| 3:15 | Retour par l'échelle, vente, achat de la clé |
| 3:40 | Descente vers le trésor avec la montre (accélérée) |
| 4:30 | Ouverture du coffre, écran de victoire |

**Argent pour le tournage :** tout acheter coûte 2 335 $. Dans le menu pause (bouton ☰ de la manette gauche), le bouton de test **+250 $** en donne à chaque appui : 10 appuis suffisent. Couper ces passages au montage.

**Conseils :**
- Filmer la démo en premier : la plupart des clips peuvent en être extraits.
- Garder une copie locale de la vidéo le jour de la présentation.
