# Entity relationship sketch

```mermaid
erDiagram
  CUSTOMER ||--o{ SALE_TRANSACTION : buys
  EMPLOYEE ||--o{ SALE_TRANSACTION : lists
  SALE_TRANSACTION ||--|{ TRANSACTION_ITEM : contains
  FISH_ITEM ||--o{ TRANSACTION_ITEM : identifies
  SALE_TRANSACTION ||--o{ PAYMENT_RECORD : paid_by
  EMPLOYEE ||--o{ PAYMENT_RECORD : cashier

  CUSTOMER {
    string id PK
    string name
    string address
    string contact_number
    boolean credit_verified
  }
  EMPLOYEE {
    string id PK
    string name
    string role
    boolean active
  }
  FISH_ITEM {
    string id PK
    string name
    decimal default_price_per_kg
    decimal default_price_per_tub
  }
  SALE_TRANSACTION {
    long id PK
    string receipt_number UK
    string client_transaction_id UK
    string customer_id FK
    string lister_id FK
    string sale_type
    string seller_source
    string byahedor_id
    datetime transaction_date
    datetime handled_at
    string handled_by
  }
  TRANSACTION_ITEM {
    long id PK
    long transaction_id FK
    string fish_item_id FK
    decimal quantity
    string unit
    decimal unit_price
  }
  PAYMENT_RECORD {
    long id PK
    long transaction_id FK
    string cashier_id FK
    decimal amount
    datetime paid_at
    string payment_reference
  }
```

Transaction total = sum(item quantity × item unit price). Current balance = max(0, total − sum(payment rows)). Buyer AR = sum of current balances. One customer payment spanning multiple listings creates one payment row per allocation, all sharing the same payment reference and committed in one DB transaction.
