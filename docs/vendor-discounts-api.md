# Vendor discounts

Vendors use `GET/POST /api/vendor-portal/discounts` and `GET/PUT/DELETE /api/vendor-portal/discounts/{id}` with their owner token. A rule targets one owned, active listing. Send `target` (`Product` or `Service`), its `targetId`, `type` (`Percentage` or `FixedAmount`), `value`, and `startsAt` and `endsAt` with a UTC timestamp or an explicit offset. `active` defaults to true. DELETE turns the rule off. Percentages support up to two decimals and a maximum of 100. Fixed amounts use whole RWF.

The backend chooses the largest eligible per-unit reduction. Rules never stack, and the final price cannot go below zero. Percentage savings round to the nearest whole franc, with half francs rounded up. The time window includes the start and excludes the end.

Public product and service responses show the effective `price`. When a rule applies, `discount` contains `discountId`, `originalPrice`, `price`, `discountAmount`, and `endsAt`. Active cart item `unitPrice` and `lineTotal` reflect current pricing. The nested product record still carries its stored base price. The 1% buyer fee is calculated once on the discounted cart subtotal.

Product reservations and service bookings save the applicable price when created. A service discount applies based on when the booking is placed, even when the appointment is later. Later edits or expiry do not change a saved reservation or booking. Payments and coupon codes use separate flows.
