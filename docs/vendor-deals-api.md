# Vendor deals

| Route | Use |
|---|---|
| `GET /api/deals` | Browse live offers for the selected mall. Optional `vendorId`, `page`, `pageSize`. |
| `GET /api/deals/{id}` | Read a live offer. |
| `GET/POST /api/vendor-portal/deals` | List a vendor's offers or create one. |
| `GET/PUT/DELETE /api/vendor-portal/deals/{id}` | Read, replace or unpublish an owned offer. |

Use the vendor owner token on management routes. The body takes `title`, `startsAt`, `endsAt`, optional `description`, HTTPS `imageUrl`, `productIds`, `serviceIds`, and `published` (defaults to false). Supply timestamps with an explicit offset or UTC. Optional links must be active listings belonging to that vendor. Public offers appear from `startsAt` inclusive to `endsAt` exclusive for active verified vendors. Public results omit links that have since become inactive. A deal is a promotion listing. Use the discount API for automatic price reductions.
