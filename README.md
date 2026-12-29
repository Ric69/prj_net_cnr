# Projet1 — Référentiel KB Centreon (ASP.NET Core Razor Pages)

Solution Visual Studio : `Projet1.slnx`
Projet : `Projet1/Projet1.csproj` (net9.0)

## 1. Ce que contient le projet

| Élément | Rôle |
|---|---|
| `Data/CentreonHermesDbContext.cs` | DbContext EF Core, mapping de `dbo.CENTREON_REFERENTIEL_KB` |
| `Models/CentreonReferentielKb.cs` | Entité (colonnes SQL Server) |
| `Controllers/ReferentielKbController.cs` | API REST `/api/referentiel-kb/*` |
| `Controllers/KbDtos.cs` | DTO `KbRowDto` / `KbUpdateDto` |
| `Pages/ReferentielKbQuery.cshtml` | Page des 4 listes déroulantes + tableau Tabulator + édition + export |
| `wwwroot/js/tabulator/` | Tabulator 6.3.0 (js + css, servi localement) |

## 2. Endpoints API

| Méthode | URL | Usage |
|---|---|---|
| GET | `/api/referentiel-kb/options?hostId=&serviceId=&hostName=` | Alimente les 4 listes en cascade |
| GET | `/api/referentiel-kb/data?page=&size=&sortField=&sortDir=&hostId=&serviceId=&hostName=&hostAlias=` | Données du tableau (pagination + tri serveur) |
| GET | `/api/referentiel-kb/row/{id}` | Charge une ligne pour l'édition |
| PUT | `/api/referentiel-kb/{id}` | Enregistre une ligne (contrôle de concurrence `RowVersion`) |
| GET | `/api/referentiel-kb/export?...` | CSV (séparateur `;`) de toutes les lignes filtrées |

## 3. Chaîne de filtrage

`host_id` → `service_id` → `host_name` → `host_alias`

Chaque sélection recharge les listes aval via `/options` : le serveur ne renvoie que les valeurs
qui existent encore dans le sous-ensemble filtré par les sélections amont.

## 4. Configuration

`appsettings.json` → `ConnectionStrings:CentreonHermes`.
La valeur livrée pointe sur `localhost` avec authentification Windows : remplacez-la par votre
chaîne SQL Server réelle (celle de votre projet existant, section `EditeurSQLServer` ou équivalent).

```json
"ConnectionStrings": {
  "CentreonHermes": "Data Source=SERVEUR\\INSTANCE;Initial Catalog=PILOTAGE_REPORTING;Integrated Security=True;TrustServerCertificate=True"
}
```

## 5. Lancer

```
cd Projet1
dotnet run
```
Puis `https://localhost:7231/referentiels-kb-query` (ou le port affiché par `dotnet run`).
