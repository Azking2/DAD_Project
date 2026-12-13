# ListLink DAD — Team Handoff and Project Guide

This README is the shared handoff for the ListLink Desktop Application Development (DAD) project. It captures the decisions made while building the classroom prototype so a teammate or a different AI account can understand the goal, run the app, and make changes without mistaking the prototype for the fish terminal's real software.

## 1. Project context and goal

Our Research Method (RM) capstone is **“Development and Evaluation of a Mobile-Integrated Transaction Management System for the City Fish Landing Terminal in Bagontaas, Valencia City, Bukidnon.”** The capstone's proposed solution is a mobile app for listers. The terminal already has its own desktop system. For the separate DAD subject, the instructor allowed us to create a desktop application related to the capstone, so our team chose to create a classroom-scale desktop cashier system that models the existing terminal process and receives listings from the MAD mobile app.

The intended demo relationship is:

- **DAD desktop:** a small, independent model of the existing terminal cashier workflow, using a local demo database.
- **MAD mobile app:** the lister-side ListLink prototype, which submits fish listings to the DAD development API.
- **RM capstone:** the research project describing and evaluating the mobile-integrated process. This DAD repository is a related subject project, not the full capstone system.

The DAD app does not copy or connect to the terminal's proprietary production software/database. It models a limited workflow based on the materials our team provided. The database uses fictional demo customers and transactions.

### Connected MAD–DAD architecture

The diagram shows how the MAD Android app and DAD desktop app exchange listings and related data through the classroom development API and shared SQLite database.

![Architecture diagram showing the MAD Android app communicating with the DAD desktop app through the development API and shared SQLite database](docs/architecture/listlink-mad-dad-architecture.png)

## 2. What materials informed the project

The team supplied these materials during the work:

- `Pagasi-an_Canarejo_Dales_Reconcilliation.pdf` — our team's draft workflow and scope reconciliation. Its instructor/adviser approval fields were blank. Treat it as **pending review**, not approved requirements.
- `ListLink.pptx` — our team's DAD presentation/planning deck. It describes the general ListLink/mobile integration plan.
- `ITSD81 Final Project Handout.pdf` and `ITSD81 Final Project Testing Guide.pdf` — instructor-provided DAD project/presentation and testing guidance. These are course instructions; follow them when preparing the class submission.
- Interview screenshots of the existing terminal screens — examples include sales transactions, customer central information, collection entry, AR/customer balance summary, Sales Summary, and a Factor(a) report. They informed the look and the limited screens, but the screenshots did not explain every rule behind the actual terminal system.
- The MAD sample repository: [Azking2/MAD_Project](https://github.com/Azking2/MAD_Project). Its original listing fields informed the DAD bridge. The Flutter app now loads the DAD catalogs and submits listings through that bridge.

**Important:** distinguish the instructor's instructions from the team's proposal. If a detail is unclear or unapproved, retain it as an assumption for instructor/team review; do not report that it was approved or observed as fact.

## 3. What was built

The desktop app is called **ListLink | Fish Landing Cashier**. It is built with Avalonia and C#/.NET 10, using MVVM, dependency injection, EF Core 10, and SQLite.

### Screens and workflows

- **Overview:** sales value, recorded payments, calculated outstanding credit, open listing count, and recent listings.
- **Lister Listings:** searchable/filterable list of lister/mobile-origin sales. Item quantities, units, and prices are read-only to the cashier.
- **Receive Payment:** find a listing by receipt number, inspect buyer/lister/item details, enter cash, apply at most the outstanding balance, show change, and leave any unpaid amount as credit. The cashier cannot change the listing's fish, quantity, or price. After saving, the cashier can preview the receipt and open the Windows system print dialog.
- **Customer Credit:** view buyers with open balances and collect cash across oldest unpaid listings first. Allocations share a single payment reference and are saved in one database transaction. If saving any allocation fails, all allocations roll back.
- **Sales Summary:** totals for listings, payments, and accounts receivable, with a listing table.
- **Customers:** add and edit the demo buyer master. DAD assigns stable buyer IDs; the cashier maintains the customer/business name, address/locality, contact number, and staff-verified credit eligibility. Current balances remain calculated from saved listings and payments, not manually editable.

### Familiarity-focused UI

After the team's feedback that the first UI looked too modern, the app was restyled to resemble the photographed desktop system: a traditional menu bar and toolbar, left module list, pale blue/gray workspace, compact rectangular panels, and blue-striped data grids. Keep this familiar desktop visual direction when updating it unless the team asks for a different design.

### Persistence and architecture

- SQLite file: `%LOCALAPPDATA%\ListLinkDAD\listlink.db` by default.
- `LISTLINK_DB_PATH` can override the database filename.
- EF Core migration is applied on startup; fictional demo data is inserted for an empty database.
- Sale totals and balances are calculated from transaction-item and payment rows. A stored balance is not maintained separately.
- Key entities: `Customer`, `Employee`, `FishItem`, `SaleTransaction`, `TransactionItem`, `PaymentRecord`.
- UI code is in `ListLink.Desktop/Views` and `ViewModels`; business rules are in `Services`; entities/schema/startup/migrations are in `Domain` and `Data`; the opt-in API is in `Api`.

## 4. Build status and where to find things

The repository includes a self-contained Windows x64 build at `builds/win-x64/ListLink.Desktop.exe`. After pulling, open this file to run the cashier without installing the .NET SDK. This build contains the desktop app from commit `799d2d3` and supports multi-fish mobile listings.

Files under `outputs/` are local publish results. See Section 6 to rebuild the executable after changing the desktop source.

Useful project files:

- `ListLinkDAD.sln` — solution.
- `ListLink.Desktop/` — desktop application source.
- `ListLink.Tests/` — xUnit tests.
- `ListLink.Desktop/Data/Migrations/` — initial EF Core migration and model snapshot.
- `docs/scope-reconciliation-draft.md` — what was retained, changed, deferred, and still needs instructor confirmation.
- `docs/acceptance-scenarios.md` — acceptance scenarios and verification record.
- `docs/mobile-api-contract.md` — mobile bridge API fields, endpoints, constraints, and safety boundary.
- `docs/er-diagram.md` — entity relationship diagram and balance calculations.

## 5. Run the desktop app on Windows

From the `DAD_Project` folder, double-click `builds\win-x64\ListLink.Desktop.exe` in File Explorer, or run it in PowerShell:

```powershell
.\builds\win-x64\ListLink.Desktop.exe
```

On first start the app creates the local database and loads fictional demo rows. Each Windows user has a separate database in their LocalAppData folder. It is not connected to the fish terminal's live database.

## 6. Development, tests, and republishing

A development machine needs the .NET 10 SDK. From Command Prompt at the project root:

```cmd
dotnet restore ListLinkDAD.sln
dotnet run --project ListLink.Desktop\ListLink.Desktop.csproj
```

Run the automated tests:

```cmd
dotnet test ListLink.Tests\ListLink.Tests.csproj
```

Create a fresh self-contained Windows x64 executable from the repository root in PowerShell:

```powershell
dotnet publish .\ListLink.Desktop\ListLink.Desktop.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o .\outputs\team-win-x64
Copy-Item .\outputs\team-win-x64\ListLink.Desktop.exe .\builds\win-x64\ListLink.Desktop.exe
```

Replace the tracked executable when distributing a new desktop build. Record the source commit in Section 4 so teammates know which version they are running.

The test suite currently has **13 passing tests**, including full and partial payment, overpayment/change, duplicate payment rejection, oldest-first collection, rollback after a database write failure, fresh-context persistence, invalid inputs, and the mobile API-to-SQLite listing flow. The tests use throwaway SQLite databases, not the workstation demo database.

## 7. Optional development API for the MAD demo

Start the cashier EXE, then start an Android emulator. From `MAD_Project` in PowerShell, pair and install Landing Ledger:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Start-ConnectedDemo.ps1
```

The cashier starts its API on `127.0.0.1:5097` with a per-user pairing key. After pairing, open the EXE and the installed Android app for everyday testing. For a rebuild, rerun the launcher or use the paired Flutter hot-reload command in the companion README. Plain `flutter run` leaves the API address and key out of the Android build. See [MAD setup instructions](https://github.com/Azking2/MAD_Project#run-the-connected-demo).

The current source accepts the buyer’s payment preference from MAD. In **Receive payment**, the cashier can record cash or choose **Approve full credit (₱0 cash)**. The **Customer Credit** screen collects approved balances and balances left after partial payments, oldest first. The checkout EXE in Section 4 is a snapshot; republish the desktop source to use these updates.

Set `LISTLINK_ENABLE_MOBILE_API=false` for desktop-only use. The API writes accepted mobile listings to the cashier's SQLite database.

From a Windows Command Prompt, set environment values in that command window before starting the development app:

```cmd
set LISTLINK_ENABLE_MOBILE_API=true
set LISTLINK_MOBILE_API_KEY=use-a-long-temporary-demo-key
set LISTLINK_API_URL=http://0.0.0.0:5097
dotnet run --project ListLink.Desktop\ListLink.Desktop.csproj
```

For the Wi-Fi setup, the phone uses the host computer's LAN IP address, for example `http://192.168.1.25:5097`, rather than `localhost`. Both devices need to reach each other on the same configured network. The mobile client must send `X-ListLink-Api-Key` on API calls. Windows Firewall may need a classroom-approved rule for the demo port.

The MAD app is wired to this API. From the `MAD_Project` folder, run `flutter pub get`, then launch it with the PC's real IP and the same temporary key:

```cmd
flutter run --dart-define=LISTLINK_API_BASE_URL=http://192.168.1.25:5097 --dart-define=LISTLINK_API_KEY=use-a-long-temporary-demo-key --dart-define=LISTLINK_LISTER_ID=STAFF-L01
```

Endpoints:

- `GET /health`
- `GET /api/v1/mobile/buyers?query=...`
- `GET /api/v1/mobile/fish-items`
- `POST /api/v1/mobile/listings`

The POST contract includes `client_transaction_id` (UUID/idempotency key), `buyer_id`, `lister_id`, `sale_type`, and one or more `items` entries with `fish_item_id`, `quantity`, `unit`, and `unit_price`. Units are chosen per fish line (`kg`, `tub`, or `banyera`) with no conversion assumed. Legacy single-item fields remain accepted. Duplicate identical UUID submissions return the existing receipt; changed details using the same UUID return conflict. See `docs/mobile-api-contract.md`.

The current Flutter MAD app loads buyers and fish from this API, maps the selected catalog IDs, and shows a receipt only after a confirmed save. A retry with identical listing details uses the same UUID. Confirm with the team/instructor that `lister_id`, source values, item units, and receipt rules are acceptable before treating the demo contract as final.

**Safety boundary:** this API is a classroom bridge using plain HTTP and a shared key, without production-grade identity, TLS, or authorization. Use fictional data on a trusted isolated classroom network only. Do not expose it to the public internet, connect it to the terminal production database, or use real customer information.

## 8. Scope boundaries and open decisions

The project intentionally focuses on two cashier workflows: **receive payment by listing** and **collect existing buyer credit**. It does not claim to rebuild the whole terminal system.

Not implemented because the materials did not establish reliable rules for them:

- Factora calculations: commissions, ticket/labor/hakot deductions, parking, ice, cash-out, and other expenses.
- Inventory/stock/container tracking and production tub conversions.
- Printer-specific commands and the exact terminal receipt format. The Windows and Android system print dialogs support configured print services.
- Production customer credit policy, account permissions, authentication, and audit controls.
- Production database/API connectivity, real migration of terminal records, or deployment to the terminal network.

The reconciliation document is explicitly a draft because its approval section was blank. The optional local mobile API is an extension requested for the class demonstration, even though the draft listed production API integration as deferred. Keep this distinction clear in presentations and future AI requests. See `docs/scope-reconciliation-draft.md`.

## 9. Suggested workflow for teammates and another AI

Before changing the app:

1. Read this README and the relevant `docs/` file.
2. Inspect the current code and tests rather than assuming this handoff describes every later edit.
3. Preserve the two cashier workflows and the calculated-balance model unless the team/instructor changes the approved scope.
4. Keep the terminal-style desktop appearance (menu bar, toolbar, left modules, pale blue/gray panels, dense grids) unless asked to redesign it.
5. Do not invent terminal rules from blurry screenshots. Call assumptions out and ask the team to confirm them.
6. Keep the demo data fictional and the development API isolated. Never connect this prototype to production records or claim it is production-ready.
7. Add or update tests when changing business rules, then run `dotnet test ListLink.Tests\ListLink.Tests.csproj`. If a workflow or payload changes, update the corresponding acceptance/API documentation too.
8. After changing the UI, build and inspect the affected screens. After changes for presentation, republish the self-contained `win-x64` app and verify that the output folder matches the source.

### Copy/paste context for an AI assistant

> You are helping our team modify the ListLink DAD project in this repository. Read `README.md` and the relevant files in `docs/` before editing. This is a classroom cashier-side desktop prototype related to our City Fish Landing Terminal mobile-integration capstone; it is not the terminal's production application. Current stack: C#/.NET 10, Avalonia, MVVM, EF Core 10, SQLite, xUnit. Preserve the two main workflows—receive payment for a listing and collect customer credit oldest-first—and keep balances derived from item totals minus payment records. Keep the familiar legacy desktop look based on our interview screenshots: menu bar, toolbar, left module navigation, pale-blue/gray panels, compact forms, and transaction grids. Use only fictional demo data. The reconciliation sheet has not been approved by our instructor; do not present assumptions as approved requirements. The optional mobile API is a development-only HTTP bridge documented in `docs/mobile-api-contract.md` and is wired to the companion MAD app. Before making changes, inspect the current source and tests; make the smallest coherent change, update docs/tests as needed, and explain any assumptions or scope changes.

## Searching during the cashier demonstration

In Lister listings, enter a receipt number, buyer name, buyer ID or fish name. Results update as you type. Press **Enter** or click the **Search** icon beside the field to apply the current search. A single result is selected automatically. Change the status dropdown to narrow results, or clear the search and choose **All** to see the full queue again. Receive payment, Customer credit and Customers support the same search controls for their respective lists. The toolbar **Refresh** reloads the database and keeps the active search.

## 10. Current handoff status

- Classic-style UI revision: built and visually checked on the development workstation.
- Windows x64 self-contained build: `builds/win-x64/ListLink.Desktop.exe`.
- Automated tests: 13 passed at last verification.
- The connected-demo verification below used the desktop source build launched by MAD.
- Clean Windows profile/restart check: still recommended before the final class demo.
- Instructor review of the draft reconciliation and uncertain business rules: still pending.

### December 8, 2026 integration changes

| Change | Why |
| --- | --- |
| `Api/MobileApiHost.cs` raises `ListingSaved` after SQLite commits a new listing. | The cashier refresh corresponds to a durable sale. Failed saves and retries returning an existing receipt do not announce a new listing. |
| `Views/MainWindow.axaml.cs` listens for that event, dispatches the existing refresh command on the Avalonia UI thread, and unsubscribes when the window closes. | The open cashier window can show an incoming receipt and updated totals without a manual refresh or reopening the screen. |
| `Views/MainWindow.axaml` now describes mobile submissions being saved to SQLite. | The previous dashboard message described the phone as an in-memory prototype even when a real receipt had arrived. |
| `App.axaml.cs` and `Program.cs` now stop the API once, after the desktop UI loop exits. | Closing a connected cashier could leave its process running and its executable locked. A clean exit releases the workstation for the next launch. |

The companion MAD launcher starts or reuses the authenticated cashier endpoint, supplies matching settings to Flutter, and forwards the device port through ADB for emulator or USB use. This addresses the blank buyer and fish selectors caused by missing connection settings. MAD now shows catalog loading and errors on the listing and account screens, gates review on catalog availability, identifies missing selections, checks finite positive quantities and prices, enforces two-decimal unit prices, and removes an inactive menu button. Section 7 covers launch options. The existing desktop SQLite database remains the persistent store for both apps.

### End-to-end verification

On December 8, 2026, a lister using the Pixel 5 emulator submitted two tubs of Bangus at ₱125 each for Demo Buyer 1042. MAD displayed receipt `CF-20261208-4BC7D5DA`. The open cashier window automatically showed the same receipt with ₱250.00 awaiting payment. The receipt was still visible after restarting the cashier, and closing the cashier released its process. This sale used a disposable SQLite database. The apps were then launched against the normal cashier database and MAD loaded its buyer and fish catalogs.

All eight desktop tests passed, the Dart API client smoke test passed, and `flutter analyze` reported no issues. The end-to-end test used an Android emulator. Testing a physical phone over the presentation Wi-Fi remains pending.

## December 9, 2026 cashier updates

- Changing the receipt number clears the previous payment target and cash entry. Look up the new receipt before saving.
- Cash entry accepts positive peso amounts such as `12.50` and `1,250.00`. An ambiguous entry such as `12,50` is rejected.
- Sales Summary and Overview use all listings. Searching the listing queue applies only to that queue.
- A saved payment or credit collection can be printed using the Windows system print dialog.
- The EF migration adds a SQLite corrections table to existing installations. A reviewer can approve changes to buyer, fish, quantity, or price on unpaid mobile receipts. Approval records the old and new values and the reviewer. Receipts with payments are protected from changes.

For administrator review, close any running cashier, then run these commands from the MAD folder in PowerShell. Use a separate review key known to the reviewer. The launcher supplies the mobile pairing key independently.

```powershell
$env:LISTLINK_ADMIN_KEY = [System.Net.NetworkCredential]::new('', (Read-Host 'Administrator review key' -AsSecureString)).Password
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Start-ConnectedDemo.ps1
```

On Android, open **Records**, select a receipt, and choose **Request a correction**. On Windows, open **Review → Listing corrections**, select the row, enter the review key, and approve or reject it. Reopen **Records** to see an approved change.
