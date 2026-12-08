# Mobile API contract — ListLink DAD demo

This is a development bridge matching the Flutter repository's draft listing payload, not a production service. Enable only for a controlled class demo. API is disabled unless `LISTLINK_ENABLE_MOBILE_API=true`; configure `LISTLINK_MOBILE_API_KEY` and have the mobile client send header `X-ListLink-Api-Key`. The desktop and API must point to the same `LISTLINK_DB_PATH` (or the default LocalAppData SQLite file).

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
  "sale_type": "retail",
  "fish_item_id": "FISH-012",
  "quantity": 10,
  "unit": "kg",
  "unit_price": 190,
  "seller_source": "terminal",
  "byahedor_id": null
}
```

Wholesale requires `tub`; retail requires `kg`. The server rejects unknown buyer/lister/item, invalid UUID, non-positive quantity or price, and malformed source fields. It does not silently convert units. The first accepted request creates one sale and one item. Repeating an identical payload with the same UUID returns the original receipt; reusing the UUID with different details returns conflict. Response includes `transaction_id`, `receipt_number`, `client_transaction_id`, buyer, type/item, quantity/unit/price/total, lister, saved time, and status.

## Flutter-side mapping

The mobile prototype's `client_transaction_id`, `buyer_id`, `sale_type`, `fish_item_id`, `quantity`, `unit`, `unit_price`, `seller_source`, and `byahedor_id` map directly. Ensure the app includes `lister_id` and uses the buyer/item endpoints. The Flutter repo currently uses demo/in-memory behavior and needs client networking and error/retry UI before it can send real requests. Verify with instructor that the `lister_id` and enum/unit conventions match approved requirements.

## Safety boundary

This service uses one shared demo key over plain HTTP and has no production identity, TLS, rate limiting, or audited authorization. Bind it only to an isolated trusted classroom LAN with a nontrivial temporary key; stop the app after demo. Never expose it publicly or send real customer records.
