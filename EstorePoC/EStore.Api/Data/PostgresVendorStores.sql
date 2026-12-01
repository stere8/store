CREATE TABLE IF NOT EXISTS "VendorStores" (
    "Id" uuid PRIMARY KEY,
    "TenantId" varchar(80) NOT NULL,
    "VendorId" uuid NOT NULL REFERENCES "Vendors" ("Id") ON DELETE RESTRICT,
    "LocationId" uuid REFERENCES "Locations" ("Id") ON DELETE RESTRICT,
    "Name" varchar(160) NOT NULL,
    "Description" varchar(10000),
    "LogoUrl" varchar(2048),
    "Floor" varchar(80),
    "Unit" varchar(80),
    "Active" boolean NOT NULL
);
CREATE INDEX IF NOT EXISTS "IX_VendorStores_VendorId" ON "VendorStores" ("VendorId");
CREATE INDEX IF NOT EXISTS "IX_VendorStores_LocationId" ON "VendorStores" ("LocationId");
CREATE INDEX IF NOT EXISTS "IX_VendorStores_TenantId_VendorId_Active"
    ON "VendorStores" ("TenantId", "VendorId", "Active");
