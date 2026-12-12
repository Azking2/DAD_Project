# ITSD81 — Final Project Scope Reconciliation Sheet

**Version:** 1.3 — Proposed Sales Entry Focus — Instructor Review Candidate

**Approval status:** Proposed; instructor approval has not been documented. This revision narrows the candidate scope and does not claim approval or production integration.

**Implementation alignment note:** The current feature branch still contains the broader cashier payment-decision and credit-collection behavior. This scope draft does not imply that code has been removed or that the narrowed scope is approved. Reconcile implementation after the group confirms this proposal and obtains the instructor’s decision.

## A. Original Midterm Baseline

The entries below retain the baseline supplied by the group. Confirm them against the actual Midterm submission before assessment; this draft does not independently verify the source document.

| Item | Group entry |
|---|---|
| Project title / section | ListLink |
| Verified members | Cañarejo, John Paul — 2024300700; Dales, James A. — 2024300925; Pagasi-an, Phillip Jan — 2024300273 |
| Midterm source reference / location | Activity 3 (Chapter 1 Revision), as supplied by the group |
| Original problem / intended users | Listers write transactions, debts, and payments on paper, and encoders retype them later. Errors are hard to prove and buyers may see incorrect balances. The Midterm says only the cashier uses the desktop app; customers do not. |
| Original desktop application role and boundary | Cashier module inside the existing desktop system, matching its look. Midterm scope: find a synced listing by receipt number, check items, record cash payments, print a receipt, and keep unpaid balances as customer credit. The Midterm listed the old Sales Entry screen as a fallback, with handheld app, online payments, container, and stock management out of scope. |
| Original proposed workflow | Lister records a sale and prints/syncs a receipt outside ListLink → customer presents it → cashier finds the listing and checks items → cashier records cash → any unpaid portion remains credit. |
| Important technical decision / unresolved risk | Midterm proposed a shared backend API for handhelds and cashier module. Access to the actual terminal software, schema, permissions, external data, and hosting remains unconfirmed. Midterm units also differ (tubs in the old system versus kilograms in the paper). |

## B. Proposed Final Workflow 1 — Sales Entry

| Item | Proposed group entry |
|---|---|
| Workflow name / primary actor | **Enter and verify a lister-submitted sale.** Primary actor: cashier in the desktop Sales Entry screen. Contributing actor: lister submitting the sale in MAD. |
| Business purpose | Carry sale details into the terminal’s Sales Entry accurately, reduce retyping, and let the cashier verify the submitted values before saving. |
| Trigger / preconditions | Lister has a receipt/listing to submit; MAD can reach the configured DAD endpoint; cashier is signed in; buyer, lister, and fish references are available. Seeded demo references stand in for terminal data until access is confirmed. |
| Main success scenario | 1. Lister enters buyer, sale type, fish, quantity/unit, unit price, seller source, and a cash-or-credit payment request in MAD. 2. MAD reviews and submits the listing with a retry-safe request ID. 3. The desktop Sales Entry screen displays the incoming details. 4. Cashier checks buyer and sale details against the lister’s receipt. 5. Cashier accepts the sale and selects the final sale/payment classification supported by the existing Sales Entry. 6. The accepted sale is saved once and confirmation is shown. |
| Required inputs / existing information | Buyer and lister identities; fish/item reference; sale type; quantity and unit; unit price; seller source where used; lister’s payment request; cashier’s final Sales Entry choice. |
| Validation / business rules | Required references must exist; quantity and price must meet the existing Sales Entry rules; total must be calculated consistently; cash/credit from MAD is a request, not authority for the cashier’s final choice; retries must not create duplicate sales. Confirm exact units, rounding, edit/correction rules, and final classification against the actual terminal system. |
| Expected persisted information | One accepted sale and its item details in the existing Sales Entry data store, linked to buyer, lister, and cashier where supported. The prototype may use its local SQLite database as a stand-in. Do not add a new balance, payment allocation, or credit-collection model unless confirmed as part of the existing Sales Entry contract. |
| Alternatives / failure conditions | Invalid/missing reference or mismatched receipt: cashier rejects/returns the entry with a clear message; no sale is saved. Duplicate retry: return the existing result, no duplicate row. API/database unavailable: explain the failure and allow a safe retry; no partial or duplicate sale. |
| Observable successful outcome | Cashier sees the verified sale in Sales Entry; accepted sale remains after reopening the app and is visible to the existing terminal workflow wherever the real system normally exposes Sales Entry records. Unrelated tabs retain their existing behavior. |

## C. Workflow 2

**Not proposed in this narrowed scope.** The previous candidate’s separate “Collect Credit Payment” workflow is removed from the proposed project boundary. This is a material change from the supplied Version 1.2 candidate and requires documented instructor approval before it replaces that candidate.

## D. Relationship and Boundary

| Question | Proposed group entry |
|---|---|
| What information is shared, and where does it originate? | MAD submits lister-entered sale details and a nonbinding payment request. The cashier verifies them and records the accepted sale through Sales Entry. Buyer, staff, and fish references should come from the terminal authority; seeded records are demo-only. |
| Which workflow establishes or receives it? | One workflow: MAD supplies the draft; the cashier’s Sales Entry review establishes the accepted sale record. |
| How is the relationship preserved? | Use the existing Sales Entry API/repository/database contract if access is granted. The current classroom bridge uses an API and SQLite; this does not prove the production terminal has the same schema or endpoint. Use a retry-safe request ID to prevent duplicate submissions. |
| What could go wrong? | Incorrect buyer or sale details, unavailable references, duplicate retries, API outage, or a failed database save. Cashier review and clear rejection states should prevent an incorrect or duplicate sale from being accepted. |
| If not directly connected, justification and approval | Direct production integration is unverified. Until the terminal interface, schema, and access are confirmed, the connected DAD/MAD prototype is a demonstration using seeded data. Obtain instructor approval for that boundary or for a staging copy before assessment. |

**In scope:** MAD sale submission and the desktop Sales Entry review/save path needed to accept that sale.

**Out of scope:** changing or rebuilding unrelated terminal tabs; later credit collection and oldest-first allocation; payment reconciliation/reporting; inventory/containers; online payments; thermal printing; payroll/accounting/tax; multi-site deployment. Existing unrelated terminal behavior is left intact.

## E. Data Sources and Persistence

| Information | Source / authority | Entry or retrieval | Prototype persistence / guarantee |
|---|---|---|---|
| Lister sale draft and item details | Lister via MAD; actual receipt is the cashier’s comparison source | MAD form and API submission | Demo DAD SQLite stores the submitted sale/item. Retry ID prevents duplicate accepted submissions. Production target remains unconfirmed. |
| Buyer, lister, fish/item references | Existing terminal authority if integration access is confirmed; otherwise seeded demo values | Retrieved by MAD from DAD API and reviewed by cashier | Seed data is fictional and must not be presented as terminal production data. Foreign/reference integrity should be retained. |
| Cash/credit request | Buyer/lister request entered in MAD | Transmitted with the draft and shown in Sales Entry | Stored as a request only when supported by the integration contract; cashier makes the final Sales Entry choice. |
| Cashier review / final entry | Cashier | Sales Entry screen | Accepted sale and cashier identity/time where supported by the existing system. Exact production fields are unconfirmed. |
| Payments and outstanding balances | Existing terminal payment/credit functions, outside this proposed scope | Existing terminal behavior | No new collection/allocation logic or independently stored balance is proposed. |

Identify the terminal as the external authority for production reference and operational data only after access is confirmed. The local DAD SQLite database and seeded catalog are demonstration data.

## F. Architecture and Data Model

| Item | Proposed identification |
|---|---|
| Principal views / ViewModels | MAD New Listing form and review; desktop Sales Entry queue/detail and cashier accept/reject action. Preserve unrelated terminal views. |
| Application services | Mobile API adapter validates and receives a retry-safe draft; Sales Entry application service validates cashier acceptance and saves the sale. Keep business rules out of view code. |
| Persistence / provider | Prefer the existing terminal repository/API if available. Current demo uses DAD API, EF Core, and SQLite; this is a stand-in pending confirmation of production access and schema. |
| Major entities / relationships | Reuse the existing terminal customer, staff, sale/transaction, and sale-item concepts where available. Do not add tables or alter production schema before confirming the real model. |
| Relevant revisions to Midterm ERD | Proposed data-flow addition: MAD draft → Sales Entry review → accepted sale record. No new credit-allocation model or new payment tables proposed. Reconcile actual entity and unit names after schema access is granted. |

## G. Advanced Capability

**Proposed option A — Transactional processing for an accepted Sales Entry.** This replaces the previous candidate rationale based on splitting a credit payment across listings.

| Item | Proposed group entry |
|---|---|
| Business need / supported workflow | An accepted sale and its item details must save together, or not at all. Supports the single Sales Entry workflow. |
| User action / trigger | Cashier accepts a reviewed MAD submission. |
| Relevant information / origin | Validated sale and item fields from MAD, terminal references, and cashier’s final entry choice. |
| Required processing | Validate references and business rules; recognize idempotent retries; persist the sale and its items atomically using the available data-store transaction. |
| Expected output | One accepted sale with its item details and confirmation; a retry does not create another sale. |
| Integrity / failure | A forced write failure leaves no partial sale/item records. Invalid input or unavailable dependency produces a clear error and safe retry. |
| Verification | xUnit/service or integration tests for validation, idempotency, persisted success, and rollback after a forced save failure. |

## H. Proposed Scope Classification

**Status: proposed, awaiting instructor approval.** This changes the supplied candidate’s two-workflow cashier scope to one Sales Entry workflow.

| Classification | Proposed features / boundaries |
|---|---|
| Mandatory | One MAD-to-Sales Entry workflow; cashier review and final acceptance; validation; retry-safe submission; persistence; layered design; six to eight acceptance scenarios; at least four meaningful automated xUnit tests. |
| Supporting | Buyer/fish reference loading; incoming/empty/error states; receipt/detail comparison; clear accepted/rejected confirmation; seeded demo records when production access is unavailable. |
| Deferred | Separate receive-payment and credit-collection modules; oldest-first allocation; payment receipt printing; stock/container management; reports and customer master changes; thermal printer; production authentication/deployment until requirements and access are confirmed. |
| Excluded from this project | Online payments, buyer app, inventory management, offline mode, payroll/accounting/tax, commission, multi-site deployment, and research-methods evaluation. |

## I. Proposed Acceptance Scenarios

The following replaces the previous candidate’s requirement to cover two workflows and their interaction. Obtain instructor approval for this change. Planned automation is indicated; actual results remain to be recorded after implementation is reconciled to the approved scope.

| ID | Requirement / scenario | Preconditions and controlled data | Action | Expected outcome | Verification / automation |
|---|---|---|---|---|---|
| 1 | Valid Sales Entry succeeds | Known buyer, active lister, fish, and valid sale details | Submit in MAD; cashier verifies and accepts in DAD | One sale and item persist; confirmation appears in Sales Entry | API/database integration; automate |
| 2 | Payment request is advisory | Draft requests credit; cashier selects the final option supported by Sales Entry | Review and accept | Screen shows the request; persisted final choice follows the cashier | ViewModel/service test; automate |
| 3 | Required field validation | Valid references with missing/invalid quantity or price | Submit draft | Rejected with a field-specific message; no sale persists | Unit/service test; automate |
| 4 | Unknown reference rejected | Buyer or fish ID absent from controlled catalog | Submit draft | Clear rejection; no sale persists | API integration test; automate |
| 5 | Duplicate retry is safe | One accepted draft and the same request ID | Retry after simulated lost response | Existing receipt/result returned; no duplicate sale or item | API/database integration test; automate |
| 6 | Persistence after reopening | Accepted controlled sample sale | Close and reopen DAD; perform a fresh read | Same accepted sale and item remain visible | Fresh-context test plus manual restart; automate + manual |
| 7 | Database write failure is safe | Test database configured to fail during sale/item save | Cashier accepts the draft | Transaction rolls back; no partial sale/item; clear error | Forced-failure integration test; automate |
| 8 | Unavailable API/dependency | API stopped or controlled connection failure | MAD submits a valid draft | No false receipt; user gets a retryable error; retry does not duplicate | Controlled dependency test or manual; automate where practical |

## J. Instructor Approval

**Decision:** Pending — instructor must select Approved / Approved with revisions / Requires rescoping.

**Required revisions:** Confirm the one-workflow Sales Entry boundary; whether MAD is in scope; cashier’s final sale/payment classification; existing terminal API/database access; and the staging/demo fallback.

**Approved scope version:** Pending.

**Approval date:** Pending.

**Instructor acknowledgment / documented approval reference:** Pending.

An equivalent documented instructor approval is sufficient; a handwritten signature is not required. This draft does not represent instructor approval.
