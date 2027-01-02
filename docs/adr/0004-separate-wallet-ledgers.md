# 0004 Separate money and voucher ledgers in the wallet

- Status: Accepted

## Context

A user's wallet holds two independent kinds of value: a ZAR money balance and contract- or admin-issued voucher benefits. They have different accounting units, lifecycles, and redemption rules, so mixing them into one balance would obscure provenance and make expiry and idempotency harder to enforce.

## Decision

- **Money** uses `Wallet` (one per user, active flag, default ZAR), a `WalletBalance` cache, and an append-only `WalletTransaction` ledger with `Credit`/`Debit` type and `Pending`/`Completed`/`Failed`/`Refunded` status. The ledger is the source of truth; the balance equals completed credits minus completed debits and is updated in the same database transaction as ledger writes. Operations must be idempotent and concurrency-safe.
- **Vouchers** are catalog definitions (`Voucher`) with an `IsExtra` target and a `RedemptionKind` of `Entitlement`, `Credit`, or `Discount` (optionally `DiscountMode`, `DiscountValue`, and `MaxDiscountAmount`). Contract allowances (`ContractVoucher`) define what a contract grants; issued values are held as `WalletVoucherGrant` rows with granted/remaining amounts, expiry, and `WalletVoucherGrantAudit` provenance. Redemption draws down grant balances and is recorded for audit.
- Money movements stay on `WalletTransaction`; voucher movements stay on the grant ledger. They never mix. Voucher settlement of a booking is represented as a payment (`PaymentTypeEnum.Voucher`), with payment status including `Partial` for split settlement as described in `docs/backend-voucher-payments.md`.

## Consequences

- Wallet money and voucher benefits can be reasoned about and audited independently while sharing the same `Wallet` owner.
- Redemption, expiry, gifting, and refunds must update the relevant ledger atomically and idempotently.
