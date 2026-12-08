# Acceptance scenarios and verification record

Automated verification used `dotnet test ListLink.Tests/ListLink.Tests.csproj` with a SQLite in-memory database that persists across independent EF contexts. The scenarios below are based on the instructor's testing guide and the cashier scope candidate. The app is a classroom prototype seeded with fictional data.

| # | Scenario | Expected result | Automated result |
|---|---|---|---|
| 1 | Receive cash greater than listing total | Apply only the amount owed, show excess as change, status Paid; a second payment is rejected | Pass: full tender caps payment and duplicate payment rejects |
| 2 | Receive partial cash for a listing after any earlier buyer debt has been cleared | Payment is recorded; remaining amount/status is On credit | Pass: partial payment leaves computed balance |
| 3 | Collect customer credit when multiple listings are owed | Allocate to oldest listing first; one reference spans allocation rows; remaining credit is accurate | Pass: two oldest-first allocations and remaining balance asserted |
| 4 | Inject a database error while saving a later allocation | Earlier allocation is rolled back too; all balances and payment rows unchanged | Pass: SQLite trigger forces failure; rollback asserted |
| 5 | Restart logical read with a fresh database context | Payment and computed balance remain correct | Pass: fresh context reads persisted rows |
| 6 | Submit negative cash, unknown receipt, or collection for buyer with no debt | Reject clearly; no payment rows are written | Pass: rule errors and empty payment table asserted |
| 7 | Send a valid mobile listing with UUID idempotency key | One sale/item is created and appears in desktop listing queue; retry returns same receipt | Passed using the Android emulator, including a lost confirmation and process restart. Physical Wi-Fi verification remains pending. |
| 8 | Launch self-contained Windows x64 release on clean Windows profile | App starts, migration/seed run, payment remains after restart | Release launch verified on this workstation; clean-profile restart persistence check pending |

## Evidence / limits

Automated test suite result at authoring: 7 passed, 0 failed. Tests are service/database tests; they do not prove network reachability from a phone, release startup, printer operation, production security, or equivalence with the terminal's live database. Complete scenarios 7 and 8 on the presentation machine and record actual observations before class. Do not report a pending manual scenario as passed.

December 9 regression run: 13 desktop cases passed. The emulator recovered a receipt after an interrupted confirmation. An approved correction persisted after restarting the mobile app. Both OS print dialogs opened. Physical printer output and presentation Wi-Fi remain unverified.
