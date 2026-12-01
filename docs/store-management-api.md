# Store management API

A vendor's primary store uses the vendor ID and profile. Additional stores have their own IDs and map placement. Products, pickup reservations and service calendars belong to the vendor.

| Route | Use |
|---|---|
| `GET /api/stores` | Public directory. Optional `vendorId`, `locationId`, `page`, `pageSize`. |
| `GET /api/stores/{id}` | Public detail. |
| `GET/POST /api/vendor-portal/stores` | Owner lists stores or adds one. |
| `PUT/DELETE /api/vendor-portal/stores/{storeId}` | Owner edits or deactivates an additional store. |
| `GET/POST /api/admin/vendors/{vendorId}/stores` | Admin lists or adds stores. |
| `PUT/DELETE /api/admin/vendors/{vendorId}/stores/{storeId}` | Admin edits or deactivates an additional store. |

Send the mall's `X-Tenant-Id` and the existing owner or admin token on private routes. The write body accepts `name`, `description`, `locationId`, `floor`, `unit`, `logoUrl`, and `active`. Use a location from `GET /api/locations`. The map can use the location ID plus floor and unit to place a pin. Public visibility requires an approved, active vendor and an enabled store. `enabled` is the store's own toggle. `active` reflects its effective visibility. A store without a location is visible in the directory.

Edit primary information through `PUT /api/vendors/{id}`. An omitted logo preserves its current value and an empty string restores fallback to the vendor logo. Deactivation preserves the store ID.

## Staff accounts

The vendor owner manages staff with `GET/POST /api/vendor-portal/stores/{storeId}/staff` and `PUT/DELETE /api/vendor-portal/stores/{storeId}/staff/{staffId}`. Use the vendor token. Creation takes `name`, `email`, `password` (12–128 characters), and optional `canEditProfile`. Updates take `name`, `active`, `canEditProfile` and optional replacement `password`. Updates and deactivation revoke the staff member's existing sessions.

Staff sign in with `POST /api/store-staff/login` and `{ "email": "...", "password": "..." }`. Send the returned token as Bearer for `GET /api/store-staff/me` and, with editing permission, `PATCH /api/store-staff/store/profile`. The patch accepts `description` and `logoUrl`, and an empty string clears the field. The store comes from the session. Staff tokens have access only to these staff routes. Vendor-wide inventory, bookings, chat and owner settings continue to require owner access.
