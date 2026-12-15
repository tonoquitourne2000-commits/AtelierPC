# Documentation technique

## Vue d'ensemble

| Élément | Choix |
|---|---|
| Langage / interface | C# 14, .NET 10, WPF |
| Livrable | `AtelierPC.exe` unique, autonome (self-contained, single-file, compressé), Windows x64 |
| Droits | Manifeste `requireAdministrator` : une invite UAC au lancement |
| Dépendances externes | Cœur sans NuGet. Interface : **LibreHardwareMonitorLib 0.9.6** (capteurs, MPL-2.0), **Vortice.Direct3D11 / D3DCompiler 3.8.3** (test de la carte graphique, MIT), **PDFsharp 6.2.2** (rapports PDF, MIT), **ZXing.Net 0.16.11** (QR codes de la boîte à outils, Apache-2.0), **System.Management** (luminosité des écrans). Outils Windows intégrés (dism, sfc, diskpart, fsutil, powercfg, reg, bcdedit, manage-bde, net, sc, robocopy, defrag) et Windows PowerShell 5.1 pour les scripts. **smartctl 7.5** (GPL v2) livré à côté de l'exécutable dans `Outils\smartmontools\`, lancé comme un programme séparé |
| Compilation | GitHub Actions (`.github/workflows/build.yml`), runner Windows |

```
AtelierPC.sln
├─ src/AtelierPC.Core/        logique métier, sans WPF (compilable et testable partout)
│  ├─ Model/                  fiche d'action, résultat, niveaux de risque
│  ├─ Execution/              lancement des processus, contexte d'action, exécuteur, scripts, codes de sortie
│  ├─ Logging/                journal fichier, masquage des secrets, relecture de l'historique
│  ├─ Config/                 chemins de la clé, settings.json, preferences.json
│  ├─ State/                  sauvegarde / restauration des états (mode labo, performances)
│  ├─ Parsing/                analyse des sorties Windows (indépendante de la langue), protocole des scripts
│  ├─ Info/                   fiche du poste, disques, clés BitLocker (modèles JSON)
│  ├─ Actions/                catalogue des actions, par page (dont UpgradeActions, OptimizationActions)
│  ├─ Disks/                  SMART (analyse JSON de smartctl, évaluation), analyse de surface, actions disques et sauvetage
│  ├─ Bench/                  tests processeur, mémoire, disque ; résultats par PC
│  ├─ Diagnostics/            diagnostic complet, points de contrôle, note du PC, programmes au démarrage
│  ├─ Reports/                rapports HTML autonomes ; TestReport (rapport complet / par composant), SessionReport (synthèse d'intervention)
│  └─ Scripts/*.ps1           scripts PowerShell embarqués dans l'exécutable
├─ src/AtelierPC/             interface WPF (MVVM)
│  ├─ Themes/                 Dark.xaml, Light.xaml (couleurs), Controls.xaml (styles), Templates.xaml (cartes)
│  ├─ Views/                  pages
│  ├─ Dialogs/                confirmation, Office, technicien, clés BitLocker
│  ├─ ViewModels/             MainViewModel (navigation, exécution), modèles de pages, cartes
│  └─ Services/               services partagés, thème, capteurs (SensorService), test DirectX (GpuBenchmark),
│                             tests de stabilité (StressRunner, VerifiedGpu), PDF (ReportPdf), contrôle des rapports (ReportSelfTest)
├─ tests/AtelierPC.Core.Tests/  tests de la logique (exécuteur intégré, sans NuGet)
└─ package/                   fichiers copiés sur la clé (LISEZMOI, settings.json par défaut, Outils\ : smartctl, PawnIO)
```

## Le principe : une fiche par action

Toutes les actions sont des `ActionDefinition` (fichier `Model/ActionModel.cs`) déclarées dans `Actions/*Actions.cs` :

| Champ | Rôle |
|---|---|
| `Id`, `Title`, `Description`, `Page` | Identification et affichage |
| `Risk` | `SansRisque`, `ModifieLeSysteme`, `Sensible` (confirmation obligatoire, vérifié par un test) |
| `Run` | Exécution : `Func<ActionContext, Task<ActionResult>>` |
| `Undo`, `UndoLabel` | Annulation (rend l'action réversible) |
| `ReadState` | Lecture de l'état actuel affiché sur la carte (jamais journalisée) |
| `Confirmation`, `NeedsInternet`, `Cancellable`, `EstimatedDuration`, `Note` | Comportement de l'interface |
| `Input` | Saisie préalable demandée à l'interface (Office, choix de logiciels, disque) |

Les pages de l'interface sont **générées** à partir de ces fiches : ajouter une action ne demande aucun code d'interface.

### Ajouter une action

1. Ajouter un identifiant dans `Actions/ActionIds.cs`.
2. Déclarer la fiche dans le fichier de la page (`MaintenanceActions.cs`…).
3. Écrire le corps avec les outils du contexte : `ctx.Exec(...)` (commande qui modifie), `ctx.Read(...)` (lecture seule),
   `ctx.RunScript("X.ps1")`, `ctx.Step(...)` (progression), `WindowsOps.*` (registre, diskpart, alimentation, services).
4. Ajouter un test dans `tests/` avec `FakeProcessRunner` (voir `ActionTests.cs`).

Le mode simulation est automatique : `ctx.Exec` ne lance rien et journalise `[SIMULATION] …` ;
`ctx.Read` et les scripts `readOnly` s'exécutent toujours.

## Exécution d'une action

```
Carte (bouton) → MainViewModel.RunActionAsync
   1. saisies (Office, disque, logiciels)
   2. confirmation (actions sensibles)
   3. vérification réseau si nécessaire
   4. ActionRunner.RunAsync (une seule à la fois, thread de fond)
        journal DEBUT → Run(ctx) → journal FIN [Réussi|Avertissements|Échec|Annulé]
        exceptions → « Échec : erreur inattendue », annulation → « Annulé »
   5. bandeau de résultat, clés BitLocker à l'écran, proposition de redémarrage
   6. rafraîchissement des états, du bandeau labo, de l'historique
```

**Lancement des processus** (`Execution/ProcessRunner.cs`) : arguments passés un par un (`ArgumentList`, aucune
concaténation de ligne de commande), sortie lue par blocs et découpée sur `\r` et `\n` (barres de progression de DISM et SFC),
encodage par outil (OEM 850 pour dism/diskpart/fsutil…, UTF-16 pour sfc, UTF-8 pour winget et les scripts),
délai maximal, arrêt de l'arborescence de processus en cas d'annulation, secret éventuel transmis sur l'entrée standard.

**Codes de sortie** (`Execution/ExitCodes.cs`) : winget (`0x8A150061` déjà installé, `0x8A15002B` rien à mettre à jour,
`0x8A150109` redémarrage requis, `0x8A150014` paquet introuvable), 3010/1641 (redémarrage), DISM, SFC.

**Analyse des sorties** (`Parsing/WindowsOutputParsers.cs`) : uniquement des éléments indépendants de la langue
(valeurs hexadécimales du registre et de powercfg, GUID, mots-clés `RUNNING`/`STOPPED`, `DisableDeleteNotify = 0/1`).
Les états du mode labo sont lus dans le registre plutôt que dans la sortie traduite de diskpart.

## Scripts PowerShell

Les scripts (`src/AtelierPC.Core/Scripts`) sont embarqués dans l'exécutable, extraits au démarrage dans
`%TEMP%\AtelierPC_<aléatoire>` en UTF-8 **avec BOM** (indispensable pour les accents sous PowerShell 5.1),
lancés par `powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File …`, et supprimés à la fermeture.
Aucun script n'est passé en `-EncodedCommand` (motif typique des logiciels malveillants).

Ils dialoguent avec l'application par lignes préfixées :

| Ligne | Sens |
|---|---|
| `@@STEP\|texte` | Nouvelle étape |
| `@@PROGRESS\|42\|texte` | Progression |
| `@@WARN\|texte`, `@@ERROR\|texte` | Avertissement, erreur (journalisés) |
| `@@RESULT\|OK\|REBOOT\|texte` | Résultat final (OK, WARN, FAIL ; REBOOT ou NOREBOOT) |
| `@@JSON\|{…}` | Données (fiche du poste, disques, clés BitLocker) — **jamais journalisées** |

## Données sur la clé

| Fichier | Contenu |
|---|---|
| `config/settings.json` | Marque, catalogue de logiciels (`name`, `wingetId`, `default`), Office (`setupPath`, `architecture`, `language`, `products`). Valeurs validées au chargement : identifiants winget et valeurs ODT limités aux caractères sûrs (pas d'injection dans la ligne de commande ni dans le XML) |
| `config/preferences.json` | Thème, mode simulation, liste des techniciens, dernier technicien |
| `Journaux/AAAA-MM-JJ_PC.log` | `2026-12-04 14:32:05 \| Alex \| FIN    \| Réparer Windows \| [Réussi] …` |
| `Rapports/AAAA-MM-JJ_PC/` | Rapports de diagnostic, batterie, énergie, veille |
| `Etat/PC_labo.json`, `Etat/PC_performances.json` | États d'origine à restaurer |

Écritures JSON atomiques (fichier temporaire puis remplacement). Fichier absent ou abîmé : valeurs par défaut et avertissement à l'accueil.

## Sécurité

- **Clé Office** : saisie masquée ; normalisée ; transmise au script `OfficeActivate.ps1` par l'**entrée standard** ;
  installée par l'API `SoftwareLicensingService` (pas de `ospp.vbs`, pas d'argument visible) ;
  le fichier XML de l'ODT ne la contient jamais et est supprimé ; elle est enregistrée auprès du masqueur du journal.
- **Masquage du journal** (`Logging/Redactor`) : tout texte journalisé est filtré (secrets connus, avec et sans tirets,
  format de clé produit, format de mot de passe de récupération BitLocker). Filet de sécurité vérifié par les tests.
- **Clés BitLocker** : lues par `BitLockerKeys.ps1`, renvoyées en `@@JSON` (non journalisé), affichées dans une fenêtre dédiée ;
  presse-papiers vidé à la fermeture si la clé y a été copiée.
- **Disques** : le disque de Windows (IsSystem / IsBoot) est refusé, vérifié **au moment de l'action** et non à l'affichage.
- **Mode labo** : l'état d'origine est écrit sur la clé **avant** la moindre modification ; si l'écriture échoue, rien n'est modifié.
- **Aucun téléchargement** hors winget, Windows Update, Defender et l'ODT de Microsoft. Un test vérifie l'absence de `curl`,
  `Invoke-WebRequest`, `DownloadFile` et `-EncodedCommand` dans les sources.
- **Nettoyage** : ne suit jamais les liens (jonctions), exclut les dossiers d'AtelierPC et `%TEMP%\.net` (bibliothèques de l'exécutable).

## Interface

- MVVM sans bibliothèque : `ObservableObject`, `RelayCommand`, `AsyncCommand` (`ViewModels/Mvvm.cs`).
- Navigation par `DataTemplate` associant chaque modèle de page à sa vue (`MainWindow.xaml`).
- Thèmes : `Themes/Dark.xaml` et `Themes/Light.xaml` définissent les mêmes clés de couleurs ; `ThemeService` remplace le
  dictionnaire à chaud et applique la barre de titre sombre (DWM). Toutes les couleurs sont des `DynamicResource`.
- Icônes vectorielles maison (`Controls/IconView.cs`, grille 24 × 24) : rendu identique sous Windows 10 et 11.
- Cartes en grille adaptative (1 à 3 colonnes selon la largeur).
- Gestion des erreurs : exceptions non gérées journalisées et affichées sans fermer l'application ;
  erreur avant l'initialisation du journal : `AtelierPC_erreur_demarrage.log` à côté de l'exécutable.

## Tests

`dotnet run --project tests/AtelierPC.Core.Tests -c Release` (voir [TESTS.md](TESTS.md)).
Le projet de tests n'utilise aucun paquet NuGet : un petit exécuteur découvre les méthodes publiques statiques des classes `…Tests`.
Les actions sont testées avec un faux lanceur de processus (`FakeProcessRunner`) qui enregistre chaque commande
et renvoie des sorties réelles de Windows en français.

## Version 2 : points techniques

### SMART
`SmartService` lance `smartctl --scan-open -j` puis `smartctl -j -a -d <type> <disque>` pour chaque disque, toujours en
`ReadOnly` (jamais d'option `-s`, `-t`, `-o` : vérifié par un test). `SmartParser` lit le JSON (attributs ATA, journal NVMe,
code de sortie en masque de bits) ; `SmartEvaluator` applique des règles proches de CrystalDiskInfo. `DiskMatcher` associe chaque
disque au numéro Windows (n° de série, `/dev/sdX` = disque X, puis modèle et capacité). Le résumé est conservé dans `Etat\<PC>_disques.json`.

### Analyse de surface
`PhysicalDiskReader` ouvre `\\.\PhysicalDriveN` avec `FileAccess.Read` uniquement : le système refuse toute écriture par ce handle.
`SurfaceScanner` lit des blocs de 1 Mo alignés (plan rapide : 64 premiers et derniers Mo + 2 048 échantillons répartis ; plan complet :
toute la surface), chronomètre chaque bloc, note les erreurs sans relire, s'arrête après 64 erreurs. Le lecteur est une interface
(`IBlockReader`) : les tests utilisent un disque simulé en mémoire.

### Tests de performances
- Processeur : unité de travail mixte (fractale en flottants + xorshift en entiers), mesurée sur 1 fil puis sur tous les fils.
- Mémoire : copie de 128 Mo (débit) et parcours d'une permutation aléatoire de 64 Mo (latence, chaque lecture dépend de la précédente).
- Disque : fichier temporaire de 1 Go ouvert avec `FILE_FLAG_NO_BUFFERING` + `WriteThrough`, tampons alignés sur 4 Ko ;
  32 handles et 32 fils dédiés pour la lecture à 32 requêtes (un même handle synchrone sérialiserait les lectures).
- Carte graphique : shader de calcul HLSL compilé à l'exécution (`cs_5_0`), 8 multiplications-additions vectorielles par tour ;
  durée d'un passage calibrée à ~60 ms (bien sous le délai de 2 s de réinitialisation du pilote) ; synchronisation par lecture
  d'un petit tampon de transfert. Choix de la carte ayant le plus de mémoire dédiée.

### Note du PC
`PcScoreCalculator.Compute` (pur, testé) combine les données de `FullDiagnostic.ps1`, le résumé SMART, les derniers tests et la
température processeur. Barème : Performances 30, Stockage 20, Windows 20, Sécurité 15, Batterie et températures 15 ;
une catégorie non mesurable est retirée du total ; un disque en mauvais état plafonne la note à 45.

### Mise à niveau de Windows
Valeurs `ProductVersion`, `TargetReleaseVersion`, `TargetReleaseVersionInfo` sous `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate`
(stratégie documentée par Microsoft), sauvegardées avant modification dans `Etat\<PC>_windows_cible.json` et restaurées par
« Retirer la cible ». Aucune valeur de contournement (`AllowUpgradesWithUnsupportedTPMOrCPU`, `LabConfig`) n'est jamais écrite (vérifié par un test).

### Capteurs
`SensorService` ouvre `LibreHardwareMonitor.Hardware.Computer` (processeur, cartes graphiques, mémoire, carte mère, batterie ;
pas les disques, lus par smartctl), relevé toutes les secondes uniquement quand la page est affichée, et une fois avant le diagnostic
complet. L'accès bas niveau au processeur passe par le pilote PawnIO, détecté par sa clé de service ; jamais installé sans confirmation.

### Migration des réglages
`AppSettings.Version` (2). Au démarrage, un fichier 1.x est complété (`Migrate`) puis réenregistré : Microsoft 365 et les éditions
2024 sans clé sont ajoutés en tête, `windows.targetVersion` = 26H2. `OfficeProduct.RequiresKey` (facultatif) : sans valeur, une
édition dont l'identifiant finit par `Volume` demande une clé.


## Version 3

### Origine

La 2.5.0 a été fournie sans ses sources. Elle a été extraite de l'exécutable (format « single-file » de .NET) et décompilée
(ILSpy) ; les 165 fichiers identiques à la version 2 ont été repris depuis les sources commentées de la version 2, les ajouts de la
2.5 ont été nettoyés et réintégrés, puis la version 3 a été construite par-dessus.

### Catalogue de logiciels

- `Config/SoftwareCatalog.cs` : entrées `{ Name, WingetId, Category, Description }`, liste intégrée et `config\catalogue.json`
  (prioritaire, modifiable sans recompiler) ; fusion avec « Mes logiciels » (Paramètres), identifiants validés
  (premier caractère alphanumérique : jamais une option de winget). **Ajouter un logiciel** : une ligne dans `catalogue.json`.
- `ViewModels/CatalogueViewModel.cs` : sélection, résumé, file d'installation (un appel de l'action d'installation par logiciel,
  `RunActionAsync(..., confirmed: true)` renvoie le résultat réel de chacun), profils (`profils-fh.json`), préparation personnalisée.

### Tests du matériel

- `ViewModels/TestsViewModel.cs` : une carte par composant, réglages communs, test combiné, suivi en direct (`MainViewModel.StressLive`).
- `Services/StressRunner.cs` : moteur des tests de stabilité (charges vérifiées de `Bench/Stability.cs`, `VerifiedGpu`),
  surveillance des températures (`ThermalGuard`), événements WHEA et Display 4101, trace `Stabilite_*.txt`.
- `Bench/BenchActions.cs` : `BenchDrive` (lecteur choisi) pour le test du disque, avec contrôles de santé et de protection.

### Rapports

- `Reports/TestReport.cs` : un seul modèle (sections, lignes avec état, anomalies) construit à partir de `Etat\<PC>_tests.json`,
  du dernier relevé SMART et de la fiche du poste ; rendu HTML (`HtmlReport`) et PDF (`Services/ReportPdf.cs`, PDFsharp).
- Fichiers : `Rapports\<date>_<PC>\Rapport_<type>_<heure>.html|.pdf|.json`.
- `AtelierPC.exe --controle-rapports <dossier>` génère des rapports d'essai sans interface ; la compilation l'exécute et vérifie
  les 12 fichiers produits.

### Réglages de confort

- `Actions/ComfortTweaks.cs` : chaque réglage déclare ses valeurs de Registre (appliquée, défaut Windows) ; la valeur d'origine
  est sauvegardée une seule fois dans `Etat\<PC>_personnalisation.json`, puis restaurée exactement (ou supprimée si elle n'existait pas).
  L'Explorateur est prévenu (`Scripts/RefreshShell.ps1`) pour un effet immédiat.
