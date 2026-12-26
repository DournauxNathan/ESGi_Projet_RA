# Prototype AR — Puissance 3 (4×4)

Ce prototype permet de tester la mécanique de **Puissance 3** (grille 4×4 avec gravité, alignement de 3) à la webcam avec **Vuforia Engine** :
- **Marqueur plateau (`ImageTarget` — `Astronaut`)** : supporte le plateau 3D généré automatiquement.
- **Interface tangible (`MultiTarget` — `MarsBox`)** : sert à cibler une colonne puis à **incliner la boîte pour « verser » un jeton**.

---

## Architecture des scripts (`Assets/Projet/Puissance3/Scripts/`)

1. **`Puissance3Game.cs`** : logique pure du jeu (grille `4×4`, gravité, alternance des tours, détection de victoire en 3 alignés, match nul). Indépendante de Vuforia pour faciliter l'intégration future du Reinforcement Learning (`rl_ffi`).
2. **`Puissance3BoardView.cs`** : construit automatiquement la grille 3D à l'échelle de la carte `Astronaut` (~7 cm), gère le jeton de prévisualisation au-dessus de la colonne ciblée et anime la chute des jetons.
3. **`Puissance3ARController.cs`** : suit la position et l'inclinaison de la boîte `MarsBox` par rapport au plateau, déclenche le dépôt d'un jeton au-delà de l'angle seuil (avec réarmement lorsqu'on redresse la boîte), et affiche un panneau `OnGUI` de diagnostic + boutons de test manuel.

---

## Configuration rapide de la scène dans Unity (5 étapes)

1. **Créer une nouvelle scène** : `File > New Scene (Basic URP)` et l'enregistrer dans `Assets/Projet/Puissance3/Scene_Puissance3_AR.unity`. Supprimer la `Main Camera` par défaut.
2. **Ajouter la caméra Vuforia** : clic droit dans la Hiérarchie → `Vuforia Engine > AR Camera`.
3. **Ajouter le marqueur du plateau (`Astronaut`)** :
   - Clic droit → `Vuforia Engine > Image Target`.
   - Dans l'Inspecteur : `Type = From Database`, `Database = VuforiaMars_Images`, `Image Target = Astronaut`.
   - Créer un objet enfant vide nommé **`Puissance3_Board`** sous cet `ImageTarget` et lui ajouter le composant **`Puissance3BoardView`**.
4. **Ajouter l'interface tangible (`MarsBox`)** :
   - Clic droit → `Vuforia Engine > Multi Target`.
   - Dans l'Inspecteur : `Database = VuforiaMars_Images`, `Multi Target = MarsBox`.
   - *(Optionnel)* Créer un petit objet enfant vide **`PourPoint`** sur le bord supérieur de la boîte pour affiner le point de versement.
5. **Ajouter le contrôleur de jeu** :
   - Créer un objet vide **`Puissance3_Manager`** à la racine de la scène et lui ajouter le composant **`Puissance3ARController`**.
   - Glisser **`Puissance3_Board`** dans le champ `Board View`.
   - Glisser **`MultiTarget` (MarsBox)** *(ou son enfant `PourPoint`)* dans le champ `Mars Box Transform`.

---

## Tester le prototype

- **Avec la webcam :** lancer *Play*, présenter la carte **`Astronaut`** à plat, puis approcher la boîte **`MarsBox`** au-dessus du plateau. Un jeton fantôme apparaît au-dessus de la colonne visée. **Incliner la boîte (> 35°)** pendant un quart de seconde pour verser le jeton, puis **redresser la boîte (< 20°)** avant le coup suivant.
- **Sans la boîte (test rapide) :** utiliser les boutons **`Col 1` à `Col 4`** et **`Rejouer`** dans le panneau en haut à gauche, ou décocher **`Require Vuforia Tracking`** sur `Puissance3ARController` pour déplacer `MarsBox` à la souris dans la vue *Scene*.
