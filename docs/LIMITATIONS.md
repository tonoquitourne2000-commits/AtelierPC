# Limites connues

## Liées à l'environnement de développement

- **Version 3 : l'application compile, ses tests passent et les rapports HTML/PDF sont générés automatiquement sous Windows
  (données d'essai), mais les nouvelles pages (catalogue, tests par composant, rapports, réglages de confort) n'ont pas encore
  été utilisées sur un vrai poste.** La 2.5.0 reçue sans ses sources a été reconstruite à partir de l'exécutable puis fusionnée
  avec les sources commentées de la version 2. Les capteurs (LibreHardwareMonitor), le test de la carte graphique (DirectX 11), la lecture SMART
  (smartctl) et les analyses de surface dépendent du matériel : à valider avec la liste de [TESTS.md](TESTS.md), section 3.
- La compilation de l'exécutable a lieu sur GitHub (runner Windows) ; une erreur éventuelle apparaît dans l'onglet **Actions**.

## Fonctionnelles

- **Pas de mode hors-ligne** (choix validé) : winget, Windows Update, Defender et Office demandent Internet.
- **winget absent** sur certains Windows 10 anciens ou fraîchement installés : utiliser « Installer winget » (Microsoft Store),
  puis relancer AtelierPC.
- **Compte administrateur différent de la session** (élévation avec un autre compte) : les réglages de personnalisation
  « compte en cours » (clic droit, barre des tâches) s'appliqueraient au compte administrateur. AtelierPC le détecte et l'affiche.
- **Plan « Performances élevées »** absent sur certains portables récents (veille moderne) : l'action le signale en avertissement.
- **Mode labo** : ces réglages ne remplacent pas un bloqueur d'écriture matériel. Un disque déjà en ligne avant l'activation
  n'est pas mis hors ligne automatiquement (utiliser « Hors ligne » sur la ligne du disque).
- **Politique SAN** : lue dans `HKLM\SYSTEM\CurrentControlSet\Services\partmgr\Parameters\SanPolicy`. Absente = OnlineAll
  (valeur par défaut des Windows clients). À vérifier lors du premier test sur VM (le tableau doit afficher OfflineAll en mode labo).
- **Clés BitLocker** : seules les clés présentes sur le poste sont lisibles. Sinon : compte Microsoft du client, Entra ID / Active Directory, sauvegarde papier.
- **Office** : Microsoft 365 et les éditions 2024 « achat unique » s'activent par le compte Microsoft du client, dans Word,
  après l'installation : AtelierPC ne peut pas faire cette connexion à la place du client. Pour les éditions en volume,
  la clé doit correspondre au produit choisi (clé MAK/KMS).
- **Stratégie d'exécution PowerShell imposée par GPO** (AllSigned sur des postes d'entreprise) : les scripts internes peuvent être bloqués.
- **Windows 10** n'est plus pris en charge par Microsoft depuis octobre 2025 ; AtelierPC fonctionne dessus, mais Windows Update
  n'y propose plus que les mises à jour couvertes par une éventuelle extension (ESU).

## Version 2

- **Mise à niveau de Windows** : la version cible est fixée par la stratégie officielle de Windows Update. Selon les
  déploiements de Microsoft, la mise à niveau peut n'apparaître qu'après quelques minutes ou un second « Rechercher des mises à jour »
  dans la page Windows Update (ouverte automatiquement). Un PC non compatible Windows 11 est refusé : aucune exigence n'est contournée.
  La cible reste en place jusqu'au bouton **Retirer la cible** (rappel affiché à l'accueil).
- **Compatibilité Windows 11** : le processeur n'est pas comparé à la liste de Microsoft ; AtelierPC s'appuie sur l'évaluation
  que Windows enregistre lui-même (absente si Windows ne l'a pas encore faite).
- **SMART** : certains boîtiers USB et contrôleurs RAID ne transmettent pas les données SMART ; l'état est alors « Inconnu ».
  L'association d'un disque SMART à un numéro de disque Windows se fait par n° de série, puis par nom de périphérique, puis par
  modèle et capacité.
- **Analyse de surface** : elle lit le disque sans jamais écrire, mais un disque très abîmé peut se dégrader davantage à la lecture :
  sur un disque qui fait du bruit ou qui a déjà des secteurs en attente, cloner d'abord avec un outil dédié.
- **Températures du processeur** : nécessitent le pilote PawnIO, jamais installé sans confirmation. Sans lui, la note du PC
  ne compte pas la température. La température est relevée au moment du diagnostic (PC au repos), pas en charge.
- **Tests de performances** : les points du processeur sont propres à AtelierPC (calibrés pour ≈ 1 000 sur un cœur d'un PC de bureau
  récent de milieu de gamme) ; ils servent à comparer des PC entre eux, pas à comparer avec d'autres logiciels.
  Le test du disque porte sur le lecteur système (fichier temporaire de 1 Go dans le dossier temporaire de Windows).
- **Test de la carte graphique** : demande une carte compatible DirectX 11 (toutes depuis 2010). Il mesure la puissance de calcul,
  pas les performances en jeu.
- **smartctl** est un logiciel libre sous licence GPL v2 livré sans modification dans `Outils\smartmontools\`, avec sa licence
  et l'offre de code source (`SOURCE_OFFER.txt`).

## Version 3

- **Catalogue** : les logiciels viennent du dépôt officiel WinGet (Microsoft), qui ne contient que les identifiants publiés par
  les éditeurs ou la communauté ; un identifiant peut changer ou disparaître (message « aucun paquet trouvé » sur la ligne).
  Les pastilles sont des initiales, pas les logos des marques. WinRAR et TeamViewer demandent une licence pour un usage
  professionnel. « Détecter les logiciels installés » ne voit pas les logiciels installés hors WinGet.
- **Tests de stabilité** : ils trouvent les erreurs qui se produisent pendant le test, dans la mémoire allouée au test
  (sous Windows, la mémoire déjà utilisée par le système n'est pas testée : utiliser le Diagnostic de la mémoire Windows au
  redémarrage pour toute la mémoire). Une absence d'erreur sur une courte durée n'est pas une garantie. Ils ne diagnostiquent pas
  une alimentation. Ils ne démarrent pas sans température lisible (pilote PawnIO pour le processeur).
- **Carte graphique** : l'utilisation et la mémoire vidéo dépendent des capteurs publiés par le pilote ; sur une carte intégrée
  sans capteur propre, la température lue est celle du boîtier du processeur (même puce), et c'est indiqué pendant le test.
- **Test du disque sur un autre lecteur** : il écrit un fichier temporaire de 1 Go ; il est refusé sur un disque en mauvais état,
  protégé en écriture, hors ligne, ou (hors disque Windows) à surveiller. Ne pas l'utiliser sur un disque dont on doit récupérer les données.
- **Rapports** : ils reprennent les derniers résultats enregistrés sur la clé pour ce PC (un test par type) et le dernier relevé
  SMART ; un test jamais fait apparaît « Non testé ». Le PDF utilise la police Segoe UI de Windows (Arial en secours).
- **Boîte à outils** : ses réglages Windows en lot (audit et profils) recoupent en partie les réglages de confort de la page
  Personnalisation ; chacun garde sa propre sauvegarde. Préférer la page Personnalisation pour l'icône Ce PC, les extensions, etc.

## Langue des installateurs

- Les logiciels sont installés en français quand c'est possible : AtelierPC demande l'installateur français à winget et utilise
  le paquet français de Firefox (`Mozilla.Firefox.fr`). Un paquet qui ne propose qu'un installateur unique s'installe dans la
  langue de Windows (VLC, 7-Zip…) ; un logiciel publié uniquement en anglais reste en anglais.
- Office s'installe en français (`fr-fr` dans `settings.json`) ; les mises à niveau de Windows gardent la langue installée.
- L'installateur du pilote PawnIO n'existe qu'en anglais (fenêtre de quelques secondes).
- Les noms des capteurs sont traduits ; un capteur rare non traduit garde son nom d'origine. Quelques messages d'erreur
  techniques renvoyés par Windows ou .NET peuvent apparaître en anglais dans le journal.

## Sécurité et distribution

- **Exécutable non signé** : Windows SmartScreen affiche « éditeur inconnu » au premier lancement. Un certificat de signature
  de code supprimerait cet avertissement et limiterait les faux positifs d'antivirus.
- Une chaîne .NET ne peut pas être effacée de force de la mémoire : la clé Office y reste le temps de l'activation
  (même limite que l'ancien kit). Elle n'est jamais écrite sur disque ni journalisée.
- La taille de l'exécutable (moteur .NET inclus) est d'environ 60 Mo.

## Non réalisé

- Signature de code de l'exécutable.
- Réparation de surface, déplacement de dossiers par jonctions et récupération de fichiers supprimés (SSD Sentinel) :
  volontairement non repris (écriture sur le disque du client).
