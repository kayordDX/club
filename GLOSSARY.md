# Club

Shared language for facility bookings and their management.

## Language

**Booking**:
An order for one or more players and extras at booked slots. It tracks its booking owner (or guest contact details), status (`Pending`, `Confirmed`, `Cancelled`, `Expired`), money totals, and hold expiry; its lines are slot-contract bookings and extra bookings.

**Booking owner**:
The customer to whom a booking belongs, including when an admin creates it on their behalf.
_Avoid_: Creating admin (when referring to ownership)

**Guest booking**:
A booking created by an acting admin for a booking owner without a customer account. The booking stores the guest's name and optional contact details, has no user relationship, and uses public rates. Admins manage the booking and receive payment in the club; guests have no authenticated self-service access.

**Acting admin**:
The administrator performing a booking action on behalf of a customer, distinct from the booking owner.

**Outlet**:
A storefront under a Business with a unique slug, customer-facing details, and grouped facilities and extras.

**Facility**:
A bookable venue within an Outlet (for example a golf course) that owns resources, slots, extras, contract scoping, and payment provider configuration.

**Resource**:
A physical unit within a Facility (for example a court or tee) that owns slots.

**Slot**:
A pre-materialised bookable time window for a Facility/Resource with start and end times and a maximum booking capacity; its offers are priced by SlotContracts.

**SlotContract**:
A bookable offer tying a Slot to a Contract at a price (for example 9 or 18 holes), with optional validation and pay-later settings. It carries price and terms rather than being a pure join.

**Contract**:
A sellable product (membership or guest pass) scoped to facilities, with a price, frequency, start/end dates, and active/public flags. A user's assigned membership is a `UserContract`.

**Extra**:
An add-on item sold by a facility (for example a golf cart or food) with a price, availability, and online flags; extras can be booked on a booking and targeted by vouchers.

**Voucher**:
A catalog definition of a redeemable benefit with `IsExtra` selecting extras versus rounds and a `RedemptionKind` of `Entitlement` (whole items), `Credit` (R-value), or `Discount` (line-price reduction). Contracts or admins grant voucher value into a user's wallet as `WalletVoucherGrant` rows with remaining amounts and expiry.

**Wallet**:
A per-user container holding two independent value tracks: ZAR money (cached `WalletBalance` plus append-only `WalletTransaction` ledger) and voucher grants (`WalletVoucherGrant`).

**Payment**:
One provider transaction with an amount, type, status, provider name/reference, and optional persisted provider handoff fields; it can be allocated across bookings via `PaymentBooking`. Payment statuses include `Pending`, `Completed`, `Failed`, `Refunded`, and `Partial`; payment types include `PayOnArrival`, `CreditCard`, `EFT`, and `Voucher`.
