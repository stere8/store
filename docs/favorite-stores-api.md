# Favorite stores

Send a Clerk customer Bearer token and the mall's `X-Tenant-Id`. The user must have a linked profile through the existing `POST /api/customers` flow. The backend derives the customer ID from that session.

| Route | Use |
|---|---|
| `GET /api/me/favorite-stores` | Read saved, currently visible stores. Optional `page` and `pageSize`. Each item has `savedAt` and a `store` matching the public directory. |
| `PUT /api/me/favorite-stores/{storeId}` | Save a visible store. No body. Returns 204 on a successful save or retry. |
| `DELETE /api/me/favorite-stores/{storeId}` | Remove a saved store. Returns 204 even if already removed. |

Use the store ID from `GET /api/stores`. A hidden store drops out of results and becomes visible again if it is reactivated and still saved. Customers can remove a hidden store by its ID.
