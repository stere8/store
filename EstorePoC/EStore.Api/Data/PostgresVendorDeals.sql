CREATE TABLE IF NOT EXISTS "VendorDeals" (
    "Id" uuid PRIMARY KEY,
    "TenantId" varchar(80) NOT NULL,
    "VendorId" uuid NOT NULL REFERENCES "Vendors" ("Id") ON DELETE RESTRICT,
    "Title" varchar(160) NOT NULL,
    "Description" varchar(4000),
    "ImageUrl" varchar(2048),
    "ProductIdsJson" varchar(2000) NOT NULL,
    "ServiceIdsJson" varchar(2000) NOT NULL,
    "StartsAt" timestamp with time zone NOT NULL,
    "EndsAt" timestamp with time zone NOT NULL,
    "Published" boolean NOT NULL
);
CREATE INDEX IF NOT EXISTS "IX_VendorDeals_VendorId" ON "VendorDeals" ("VendorId");
CREATE INDEX IF NOT EXISTS "IX_VendorDeals_TenantId_VendorId_StartsAt"
    ON "VendorDeals" ("TenantId", "VendorId", "StartsAt");
CREATE INDEX IF NOT EXISTS "IX_VendorDeals_TenantId_Published_EndsAt"
    ON "VendorDeals" ("TenantId", "Published", "EndsAt");
