CREATE TABLE IF NOT EXISTS "FavoriteStores" (
    "TenantId" varchar(80) NOT NULL,
    "CustomerId" uuid NOT NULL REFERENCES "Customers" ("Id") ON DELETE CASCADE,
    "StoreId" uuid NOT NULL,
    "SavedAt" timestamp with time zone NOT NULL,
    PRIMARY KEY ("TenantId", "CustomerId", "StoreId")
);
CREATE INDEX IF NOT EXISTS "IX_FavoriteStores_CustomerId" ON "FavoriteStores" ("CustomerId");
CREATE INDEX IF NOT EXISTS "IX_FavoriteStores_TenantId_CustomerId_SavedAt"
    ON "FavoriteStores" ("TenantId", "CustomerId", "SavedAt");
