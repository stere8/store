CREATE TABLE IF NOT EXISTS "StoreStaffAccounts" (
    "Id" uuid PRIMARY KEY,
    "TenantId" varchar(80) NOT NULL,
    "VendorId" uuid NOT NULL REFERENCES "Vendors" ("Id") ON DELETE RESTRICT,
    "StoreId" uuid NOT NULL,
    "Name" varchar(160) NOT NULL,
    "Email" varchar(160) NOT NULL,
    "PasswordHash" varchar(256) NOT NULL,
    "PasswordSalt" varchar(128) NOT NULL,
    "SessionVersion" uuid NOT NULL,
    "CanEditProfile" boolean NOT NULL,
    "Active" boolean NOT NULL
);
CREATE INDEX IF NOT EXISTS "IX_StoreStaffAccounts_VendorId" ON "StoreStaffAccounts" ("VendorId");
CREATE INDEX IF NOT EXISTS "IX_StoreStaffAccounts_TenantId_VendorId_StoreId"
    ON "StoreStaffAccounts" ("TenantId", "VendorId", "StoreId");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_StoreStaffAccounts_TenantId_Email"
    ON "StoreStaffAccounts" ("TenantId", "Email");
