CREATE TABLE IF NOT EXISTS "VendorDiscounts" (
    "Id" uuid PRIMARY KEY,
    "TenantId" varchar(80) NOT NULL,
    "VendorId" uuid NOT NULL REFERENCES "Vendors" ("Id") ON DELETE RESTRICT,
    "TargetId" uuid NOT NULL,
    "Target" varchar(16) NOT NULL,
    "Type" varchar(16) NOT NULL,
    "Value" numeric(18, 2) NOT NULL,
    "StartsAt" timestamp with time zone NOT NULL,
    "EndsAt" timestamp with time zone NOT NULL,
    "Active" boolean NOT NULL
);
CREATE INDEX IF NOT EXISTS "IX_VendorDiscounts_VendorId" ON "VendorDiscounts" ("VendorId");
CREATE INDEX IF NOT EXISTS "IX_VendorDiscounts_TenantId_Target_TargetId_Active"
    ON "VendorDiscounts" ("TenantId", "Target", "TargetId", "Active");
CREATE INDEX IF NOT EXISTS "IX_VendorDiscounts_TenantId_VendorId_EndsAt"
    ON "VendorDiscounts" ("TenantId", "VendorId", "EndsAt");
