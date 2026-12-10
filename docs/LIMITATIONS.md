# Limites connues

## Liées à l'environnement de développement

- **Version 2 : l'application compile et ses tests passent sous Windows, mais les nouvelles pages n'ont pas encore été
  lancées sur un vrai poste.** Les capteurs (LibreHardwareMonitor), le test de la carte graphique (DirectX 11), la lecture SMART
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
- Rapport d'intervention client (écarté lors de la conception) : le rapport HTML du diagnostic complet peut toutefois être remis au client.
- Réparation de surface, déplacement de dossiers par jonctions et récupération de fichiers supprimés (SSD Sentinel) :
  volontairement non repris (écriture sur le disque du client).
