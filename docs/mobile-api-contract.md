# Mobile API contract — ListLink DAD demo

This is a development bridge used by the companion MAD Flutter app, not a production service. The cashier enables its loopback endpoint by default. It shares the pairing key in `%LOCALAPPDATA%\ListLinkDAD\android-pairing-5097.json` with the MAD launcher. Mobile requests send `X-ListLink-Api-Key`. Set `LISTLINK_ENABLE_MOBILE_API=false` to disable the API. A LAN endpoint requires an explicitly configured `LISTLINK_MOBILE_API_KEY`. The desktop and API use the same `LISTLINK_DB_PATH` (or the default LocalAppData SQLite file).

## Endpoints

- `GET /health` — readiness, explicitly reports `productionConnected: false`.
- `GET /api/v1/mobile/buyers?query=...` — buyer choices.
- `GET /api/v1/mobile/fish-items` — item choices and displayed default prices.
- `POST /api/v1/mobile/listings` — create listing.

## POST payload

```json
{
  "client_transaction_id": "ad393895-28e1-456c-88c6-a59657a2a606",
  "buyer_id": "BUY-1042",
  "lister_id": "STAFF-L01",
  "payment_plan": "partial_credit",
  "planned_cash": 1000,
  "sale_type": "mixed",
  "items": [
    { "fish_item_id": "FISH-012", "quantity": 2, "unit": "tub", "unit_price": 1900 },
    { "fish_item_id": "FISH-018", "quantity": 1, "unit": "banyera", "unit_price": 850 },
    { "fish_item_id": "FISH-021", "quantity": 3, "unit": "kg", "unit_price": 120 }
  ]
}
```

Each transaction can include one or more fish lines. Every line has its own quantity, unit (`kg`, `tub`, or `banyera`), and unit price; no unit conversions are assumed. The older single-item top-level fields remain accepted for compatibility. The server rejects unknown buyers, listers, or fish, invalid UUIDs, and non-positive quantities or prices. Repeating the same item list with the same UUID returns the original receipt; reusing the UUID with changed details returns conflict. The response retains legacy summary fields, with the total amount covering all items. Each line rounds independently to cents before summing. The optional `payment_plan` is `cash`, `credit`, or `partial_credit`. Send `planned_cash` only for partial credit. These fields record the buyer’s request. The cashier records actual cash or approves full credit separately.

## Flutter-side mapping and launch

The MAD app loads buyer and fish IDs from the endpoints above. It sends `client_transaction_id`, `buyer_id`, `lister_id`, `sale_type`, `fish_item_id`, `quantity`, `unit`, `unit_price`, `seller_source`, and `byahedor_id`. It keeps the same UUID for a retry with unchanged fields and only shows a receipt after a confirmed response. Run MAD with `--dart-define=LISTLINK_API_BASE_URL=http://<PC-LAN-IP>:5097 --dart-define=LISTLINK_API_KEY=<same-demo-key>`. On a physical phone use the PC's LAN IP, not `localhost`; put both devices on the same trusted test network and configure the firewall accordingly. Verify with instructor that the `lister_id` and enum/unit conventions match approved requirements.

## Safety boundary

This service uses one shared demo key over plain HTTP and has no production identity, TLS, rate limiting, or audited authorization. Bind it only to an isolated trusted classroom LAN with a nontrivial temporary key; stop the app after demo. Never expose it publicly or send real customer records.

## Listing history and corrections

`GET /api/v1/mobile/listings?lister=STAFF-L01` returns that lister's confirmed mobile receipts, newest first, including buyer, fish, quantity, unit, price, seller source, save time, buyer payment plan, cashier payment status, and stable item IDs. MAD loads them at startup and when opening Records. The existing shared classroom key is required for both history and correction requests.

`POST /api/v1/mobile/corrections` accepts a proposed change to one field on a mobile receipt. Valid fields are `quantity`, `unit_price`, `buyer_id`, and `fish_item_id`. Buyer and fish replacements must be existing catalog IDs. For fish, quantity, or price corrections on a multi-line receipt, pass the history row’s `item_id` as `transactionItemId`. A successful response contains the request ID and `Pending` status.

```json
{"receipt":"CF-example","lister":"STAFF-L01","field":"quantity","replacement":"3","reason":"Recounted three tubs"}
```

The cashier's **Review → Listing corrections** window records approval or rejection. SQLite keeps the original and proposed values, reason, lister, reviewer's Windows username, timestamps, and decision. Approval updates the sale and audit record in one transaction. A changed original value or an existing payment prevents approval.
