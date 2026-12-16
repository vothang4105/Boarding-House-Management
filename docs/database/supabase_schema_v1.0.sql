CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261119162827_InitialCreate') THEN
    CREATE TABLE buildings (
        id uuid NOT NULL,
        name character varying(200) NOT NULL,
        address character varying(500) NOT NULL,
        total_rooms integer NOT NULL DEFAULT 0,
        manager_id uuid,
        description character varying(1000),
        created_at timestamp with time zone NOT NULL,
        created_by uuid,
        updated_at timestamp with time zone,
        updated_by uuid,
        is_deleted boolean NOT NULL DEFAULT FALSE,
        deleted_at timestamp with time zone,
        deleted_by uuid,
        CONSTRAINT "PK_buildings" PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261119162827_InitialCreate') THEN
    CREATE INDEX "IX_buildings_is_deleted" ON buildings (is_deleted);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261119162827_InitialCreate') THEN
    CREATE INDEX "IX_buildings_manager_id" ON buildings (manager_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261119162827_InitialCreate') THEN
    CREATE INDEX "IX_buildings_name" ON buildings (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261119162827_InitialCreate') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261119162827_InitialCreate', '10.0.4');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    DELETE FROM buildings WHERE manager_id IS NULL OR updated_at IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE buildings DROP CONSTRAINT "PK_buildings";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    DROP INDEX "IX_buildings_is_deleted";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    DROP INDEX "IX_buildings_name";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE buildings DROP COLUMN description;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE buildings RENAME TO "Buildings";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" RENAME COLUMN name TO "Name";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" RENAME COLUMN address TO "Address";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" RENAME COLUMN id TO "Id";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" RENAME COLUMN updated_by TO "UpdatedBy";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" RENAME COLUMN updated_at TO "UpdatedAt";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" RENAME COLUMN total_rooms TO "TotalRooms";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" RENAME COLUMN manager_id TO "ManagerId";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" RENAME COLUMN is_deleted TO "IsDeleted";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" RENAME COLUMN deleted_by TO "DeletedBy";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" RENAME COLUMN deleted_at TO "DeletedAt";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" RENAME COLUMN created_by TO "CreatedBy";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" RENAME COLUMN created_at TO "CreatedAt";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER INDEX "IX_buildings_manager_id" RENAME TO "IX_Buildings_ManagerId";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" ALTER COLUMN "Name" TYPE character varying(100);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" ALTER COLUMN "Address" TYPE character varying(255);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" ALTER COLUMN "Id" SET DEFAULT (gen_random_uuid());
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    UPDATE "Buildings" SET "UpdatedAt" = now() WHERE "UpdatedAt" IS NULL;
    ALTER TABLE "Buildings" ALTER COLUMN "UpdatedAt" SET NOT NULL;
    ALTER TABLE "Buildings" ALTER COLUMN "UpdatedAt" SET DEFAULT (now());
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    UPDATE "Buildings" SET "ManagerId" = '00000000-0000-0000-0000-000000000000' WHERE "ManagerId" IS NULL;
    ALTER TABLE "Buildings" ALTER COLUMN "ManagerId" SET NOT NULL;
    ALTER TABLE "Buildings" ALTER COLUMN "ManagerId" SET DEFAULT '00000000-0000-0000-0000-000000000000';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" ALTER COLUMN "CreatedAt" SET DEFAULT (now());
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" ADD CONSTRAINT "PK_Buildings" PRIMARY KEY ("Id");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE TABLE "Rooms" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "BuildingId" uuid NOT NULL,
        "RoomNumber" character varying(20) NOT NULL,
        "AreaSquareMeters" numeric(5,2) NOT NULL,
        "BasePrice" numeric(12,0) NOT NULL,
        "RoomType" character varying(20) NOT NULL,
        "MaxOccupants" integer NOT NULL,
        "Status" character varying(20) NOT NULL DEFAULT 'EMPTY',
        "CreatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL DEFAULT FALSE,
        "DeletedAt" timestamp with time zone,
        "DeletedBy" uuid,
        CONSTRAINT "PK_Rooms" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Rooms_AreaSquareMeters" CHECK ("AreaSquareMeters" > 0),
        CONSTRAINT "CK_Rooms_BasePrice" CHECK ("BasePrice" >= 0),
        CONSTRAINT "CK_Rooms_MaxOccupants" CHECK ("MaxOccupants" IN (1, 2, 4)),
        CONSTRAINT "CK_Rooms_RoomType" CHECK ("RoomType" IN ('SINGLE', 'DOUBLE', 'FAMILY')),
        CONSTRAINT "CK_Rooms_Status" CHECK ("Status" IN ('EMPTY', 'OCCUPIED', 'DEPOSITED', 'MAINTENANCE')),
        CONSTRAINT "FK_Rooms_Buildings_BuildingId" FOREIGN KEY ("BuildingId") REFERENCES "Buildings" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE TABLE "Users" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "Email" character varying(255) NOT NULL,
        "PasswordHash" character varying(255) NOT NULL,
        "FullName" character varying(150) NOT NULL,
        "PhoneNumber" character varying(20) NOT NULL,
        "Role" character varying(20) NOT NULL,
        "ActivationToken" character varying(255),
        "ResetPasswordToken" character varying(255),
        "IsActive" boolean NOT NULL DEFAULT TRUE,
        "CreatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL DEFAULT FALSE,
        "DeletedAt" timestamp with time zone,
        "DeletedBy" uuid,
        CONSTRAINT "PK_Users" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Users_Role" CHECK ("Role" IN ('OWNER', 'MANAGER', 'TENANT'))
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE TABLE "RoomImages" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "RoomId" uuid NOT NULL,
        "ImageKey" character varying(500) NOT NULL,
        "IsPrimary" boolean NOT NULL DEFAULT FALSE,
        "DisplayOrder" integer NOT NULL DEFAULT 0,
        "CreatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT "PK_RoomImages" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_RoomImages_DisplayOrder" CHECK ("DisplayOrder" BETWEEN 0 AND 4),
        CONSTRAINT "FK_RoomImages_Rooms_RoomId" FOREIGN KEY ("RoomId") REFERENCES "Rooms" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE TABLE "ViewingRequests" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "RoomId" uuid NOT NULL,
        "GuestName" character varying(150) NOT NULL,
        "GuestPhoneNumber" character varying(20) NOT NULL,
        "GuestEmail" character varying(255),
        "PreferredTime" timestamp with time zone NOT NULL,
        "Status" character varying(20) NOT NULL DEFAULT 'PENDING',
        "CancelReason" text,
        "Note" text,
        "CreatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        "UpdatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT "PK_ViewingRequests" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_ViewingRequests_Status" CHECK ("Status" IN ('PENDING', 'CONFIRMED', 'COMPLETED', 'CANCELLED')),
        CONSTRAINT "FK_ViewingRequests_Rooms_RoomId" FOREIGN KEY ("RoomId") REFERENCES "Rooms" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE TABLE "AuditLogs" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "EntityName" character varying(100) NOT NULL,
        "EntityId" uuid NOT NULL,
        "Action" character varying(20) NOT NULL,
        "OldValues" jsonb,
        "NewValues" jsonb,
        "PerformedByUserId" uuid,
        "Timestamp" timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT "PK_AuditLogs" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_AuditLogs_Action" CHECK ("Action" IN ('INSERT', 'UPDATE', 'DELETE')),
        CONSTRAINT "FK_AuditLogs_Users_PerformedByUserId" FOREIGN KEY ("PerformedByUserId") REFERENCES "Users" ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE TABLE "ElectricityReadings" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "RoomId" uuid NOT NULL,
        "BillingMonth" character varying(7) NOT NULL,
        "OldIndex" integer NOT NULL,
        "NewIndex" integer NOT NULL,
        "UsageKwh" integer NOT NULL,
        "MeterPhotoKey" character varying(500),
        "IsAbnormal" boolean NOT NULL DEFAULT FALSE,
        "ClientSyncId" uuid NOT NULL,
        "RecordedByUserId" uuid NOT NULL,
        "RecordedAt" timestamp with time zone NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT "PK_ElectricityReadings" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_ElectricityReadings_NewIndex" CHECK ("NewIndex" >= "OldIndex"),
        CONSTRAINT "CK_ElectricityReadings_OldIndex" CHECK ("OldIndex" >= 0),
        CONSTRAINT "CK_ElectricityReadings_UsageKwh" CHECK ("UsageKwh" = "NewIndex" - "OldIndex"),
        CONSTRAINT "FK_ElectricityReadings_Rooms_RoomId" FOREIGN KEY ("RoomId") REFERENCES "Rooms" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_ElectricityReadings_Users_RecordedByUserId" FOREIGN KEY ("RecordedByUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE TABLE "Notifications" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "UserId" uuid NOT NULL,
        "Title" character varying(200) NOT NULL,
        "Content" text NOT NULL,
        "Type" character varying(50) NOT NULL,
        "IsRead" boolean NOT NULL DEFAULT FALSE,
        "CreatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT "PK_Notifications" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('INVOICE', 'TICKET', 'CONTRACT', 'SYSTEM')),
        CONSTRAINT "FK_Notifications_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE TABLE "Tenants" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "UserId" uuid,
        "FullName" character varying(150) NOT NULL,
        "PhoneNumber" character varying(20) NOT NULL,
        "Email" character varying(255),
        "DateOfBirth" date,
        "IdentityNumber" character varying(20) NOT NULL,
        "IdentityCardFrontKey" character varying(500),
        "IdentityCardBackKey" character varying(500),
        "PermanentAddress" character varying(255),
        "CreatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL DEFAULT FALSE,
        "DeletedAt" timestamp with time zone,
        "DeletedBy" uuid,
        CONSTRAINT "PK_Tenants" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Tenants_IdentityNumber" CHECK (length("IdentityNumber") = 12),
        CONSTRAINT "FK_Tenants_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE TABLE "Contracts" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "ContractCode" character varying(50) NOT NULL,
        "RoomId" uuid NOT NULL,
        "RepresentativeTenantId" uuid NOT NULL,
        "PreviousContractId" uuid,
        "StartDate" date NOT NULL,
        "EndDate" date NOT NULL,
        "ActualEndDate" date,
        "MonthlyRent" numeric(12,0) NOT NULL,
        "DepositAmount" numeric(12,0) NOT NULL,
        "VehicleCount" integer NOT NULL DEFAULT 0,
        "SignedPdfKey" character varying(500),
        "Status" character varying(20) NOT NULL DEFAULT 'DRAFT',
        "TerminationReason" text,
        "RefundedDepositAmount" numeric(12,0),
        "CreatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL DEFAULT FALSE,
        "DeletedAt" timestamp with time zone,
        "DeletedBy" uuid,
        CONSTRAINT "PK_Contracts" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Contracts_Dates" CHECK ("EndDate" > "StartDate"),
        CONSTRAINT "CK_Contracts_DepositAmount" CHECK ("DepositAmount" >= 0),
        CONSTRAINT "CK_Contracts_MonthlyRent" CHECK ("MonthlyRent" > 0),
        CONSTRAINT "CK_Contracts_RefundedDeposit" CHECK ("RefundedDepositAmount" IS NULL OR "RefundedDepositAmount" >= 0),
        CONSTRAINT "CK_Contracts_Status" CHECK ("Status" IN ('DRAFT', 'ACTIVE', 'EXPIRED', 'TERMINATED')),
        CONSTRAINT "CK_Contracts_VehicleCount" CHECK ("VehicleCount" >= 0),
        CONSTRAINT "FK_Contracts_Contracts_PreviousContractId" FOREIGN KEY ("PreviousContractId") REFERENCES "Contracts" ("Id") ON DELETE SET NULL,
        CONSTRAINT "FK_Contracts_Rooms_RoomId" FOREIGN KEY ("RoomId") REFERENCES "Rooms" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_Contracts_Tenants_RepresentativeTenantId" FOREIGN KEY ("RepresentativeTenantId") REFERENCES "Tenants" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE TABLE "Tickets" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "TicketCode" character varying(50) NOT NULL,
        "RoomId" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "Title" character varying(200) NOT NULL,
        "Description" text NOT NULL,
        "Severity" character varying(20) NOT NULL DEFAULT 'MEDIUM',
        "Status" character varying(20) NOT NULL DEFAULT 'NEW',
        "ImageKey1" character varying(500),
        "ImageKey2" character varying(500),
        "ImageKey3" character varying(500),
        "Rating" smallint,
        "RatingComment" text,
        "ResolvedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        "UpdatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT "PK_Tickets" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Tickets_Rating" CHECK ("Rating" IS NULL OR ("Rating" BETWEEN 1 AND 5)),
        CONSTRAINT "CK_Tickets_Severity" CHECK ("Severity" IN ('LOW', 'MEDIUM', 'HIGH', 'URGENT')),
        CONSTRAINT "CK_Tickets_Status" CHECK ("Status" IN ('NEW', 'IN_PROGRESS', 'RESOLVED', 'CLOSED')),
        CONSTRAINT "FK_Tickets_Rooms_RoomId" FOREIGN KEY ("RoomId") REFERENCES "Rooms" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_Tickets_Tenants_TenantId" FOREIGN KEY ("TenantId") REFERENCES "Tenants" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE TABLE "ContractMembers" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "ContractId" uuid NOT NULL,
        "TenantId" uuid,
        "FullName" character varying(150) NOT NULL,
        "IdentityNumber" character varying(20),
        "PhoneNumber" character varying(20),
        "Relationship" character varying(50),
        "JoinedAt" date NOT NULL DEFAULT (CURRENT_DATE),
        CONSTRAINT "PK_ContractMembers" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ContractMembers_Contracts_ContractId" FOREIGN KEY ("ContractId") REFERENCES "Contracts" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_ContractMembers_Tenants_TenantId" FOREIGN KEY ("TenantId") REFERENCES "Tenants" ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE TABLE "Invoices" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "InvoiceCode" character varying(50) NOT NULL,
        "ContractId" uuid NOT NULL,
        "RoomId" uuid NOT NULL,
        "BillingMonth" character varying(7) NOT NULL,
        "RoomPriceSnapshot" numeric(12,0) NOT NULL,
        "ElectricityUsageKwh" integer NOT NULL,
        "ElectricityPriceSnapshot" numeric(12,0) NOT NULL DEFAULT 3500.0,
        "ElectricityAmount" numeric(12,0) NOT NULL,
        "WaterOccupantsCount" integer NOT NULL,
        "WaterPriceSnapshot" numeric(12,0) NOT NULL DEFAULT 100000.0,
        "WaterAmount" numeric(12,0) NOT NULL,
        "InternetOccupantsCount" integer NOT NULL,
        "InternetPriceSnapshot" numeric(12,0) NOT NULL DEFAULT 50000.0,
        "InternetAmount" numeric(12,0) NOT NULL,
        "WastePriceSnapshot" numeric(12,0) NOT NULL DEFAULT 20000.0,
        "WasteAmount" numeric(12,0) NOT NULL,
        "VehicleCountSnapshot" integer NOT NULL DEFAULT 0,
        "ParkingPriceSnapshot" numeric(12,0) NOT NULL DEFAULT 100000.0,
        "ParkingAmount" numeric(12,0) NOT NULL,
        "ExtraFeesAmount" numeric(12,0) NOT NULL DEFAULT 0.0,
        "TotalAmount" numeric(12,0) NOT NULL,
        "Status" character varying(20) NOT NULL DEFAULT 'DRAFT',
        "DueDate" date NOT NULL,
        "PaymentMethod" character varying(20),
        "PaidAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL DEFAULT FALSE,
        "DeletedAt" timestamp with time zone,
        "DeletedBy" uuid,
        CONSTRAINT "PK_Invoices" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Invoices_PaymentMethod" CHECK ("PaymentMethod" IS NULL OR "PaymentMethod" IN ('SEPAY_VIETQR', 'CASH')),
        CONSTRAINT "CK_Invoices_Status" CHECK ("Status" IN ('DRAFT', 'SENT', 'PAID', 'OVERDUE', 'CANCELLED')),
        CONSTRAINT "CK_Invoices_TotalAmount" CHECK ("TotalAmount" >= 0),
        CONSTRAINT "FK_Invoices_Contracts_ContractId" FOREIGN KEY ("ContractId") REFERENCES "Contracts" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_Invoices_Rooms_RoomId" FOREIGN KEY ("RoomId") REFERENCES "Rooms" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE TABLE "TicketComments" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "TicketId" uuid NOT NULL,
        "UserId" uuid NOT NULL,
        "Content" text NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT "PK_TicketComments" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_TicketComments_Tickets_TicketId" FOREIGN KEY ("TicketId") REFERENCES "Tickets" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_TicketComments_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE TABLE "InvoiceExtraFees" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "InvoiceId" uuid NOT NULL,
        "FeeName" character varying(150) NOT NULL,
        "Amount" numeric(12,0) NOT NULL,
        "Description" text,
        "CreatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT "PK_InvoiceExtraFees" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_InvoiceExtraFees_Amount" CHECK ("Amount" <> 0),
        CONSTRAINT "FK_InvoiceExtraFees_Invoices_InvoiceId" FOREIGN KEY ("InvoiceId") REFERENCES "Invoices" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE TABLE "PaymentTransactions" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "InvoiceId" uuid NOT NULL,
        "ExternalTransactionId" character varying(100) NOT NULL,
        "Amount" numeric(12,0) NOT NULL,
        "PaymentMethod" character varying(20) NOT NULL,
        "TransactionDate" timestamp with time zone NOT NULL,
        "GatewayResponsePayload" jsonb,
        "CreatedAt" timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT "PK_PaymentTransactions" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_PaymentTransactions_Amount" CHECK ("Amount" > 0),
        CONSTRAINT "CK_PaymentTransactions_PaymentMethod" CHECK ("PaymentMethod" IN ('SEPAY_VIETQR', 'CASH')),
        CONSTRAINT "FK_PaymentTransactions_Invoices_InvoiceId" FOREIGN KEY ("InvoiceId") REFERENCES "Invoices" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" ADD CONSTRAINT "CK_Buildings_TotalRooms" CHECK ("TotalRooms" >= 0);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_AuditLogs_EntityName_EntityId" ON "AuditLogs" ("EntityName", "EntityId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_AuditLogs_PerformedByUserId" ON "AuditLogs" ("PerformedByUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_AuditLogs_Timestamp" ON "AuditLogs" ("Timestamp");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_ContractMembers_ContractId" ON "ContractMembers" ("ContractId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE UNIQUE INDEX "IX_ContractMembers_ContractId_TenantId" ON "ContractMembers" ("ContractId", "TenantId") WHERE "TenantId" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_ContractMembers_TenantId" ON "ContractMembers" ("TenantId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE UNIQUE INDEX "IX_Contracts_ContractCode" ON "Contracts" ("ContractCode");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE UNIQUE INDEX "IX_Contracts_PreviousContractId" ON "Contracts" ("PreviousContractId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Contracts_RepresentativeTenantId" ON "Contracts" ("RepresentativeTenantId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Contracts_RoomId" ON "Contracts" ("RoomId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Contracts_StartDate_EndDate" ON "Contracts" ("StartDate", "EndDate");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Contracts_Status" ON "Contracts" ("Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_ElectricityReadings_BillingMonth" ON "ElectricityReadings" ("BillingMonth");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE UNIQUE INDEX "IX_ElectricityReadings_ClientSyncId" ON "ElectricityReadings" ("ClientSyncId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_ElectricityReadings_RecordedByUserId" ON "ElectricityReadings" ("RecordedByUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE UNIQUE INDEX "IX_ElectricityReadings_RoomId_BillingMonth" ON "ElectricityReadings" ("RoomId", "BillingMonth");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_InvoiceExtraFees_InvoiceId" ON "InvoiceExtraFees" ("InvoiceId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Invoices_BillingMonth_Status" ON "Invoices" ("BillingMonth", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Invoices_ContractId" ON "Invoices" ("ContractId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Invoices_DueDate" ON "Invoices" ("DueDate");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE UNIQUE INDEX "IX_Invoices_InvoiceCode" ON "Invoices" ("InvoiceCode");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Invoices_RoomId" ON "Invoices" ("RoomId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Invoices_Status" ON "Invoices" ("Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Notifications_CreatedAt" ON "Notifications" ("CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Notifications_UserId_IsRead" ON "Notifications" ("UserId", "IsRead");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE UNIQUE INDEX "IX_PaymentTransactions_ExternalTransactionId" ON "PaymentTransactions" ("ExternalTransactionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_PaymentTransactions_InvoiceId" ON "PaymentTransactions" ("InvoiceId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_PaymentTransactions_TransactionDate" ON "PaymentTransactions" ("TransactionDate");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_RoomImages_RoomId" ON "RoomImages" ("RoomId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE UNIQUE INDEX "IX_Rooms_BuildingId_RoomNumber" ON "Rooms" ("BuildingId", "RoomNumber");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Rooms_BuildingId_Status" ON "Rooms" ("BuildingId", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Rooms_Status" ON "Rooms" ("Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE UNIQUE INDEX "IX_Tenants_IdentityNumber" ON "Tenants" ("IdentityNumber");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE UNIQUE INDEX "IX_Tenants_UserId" ON "Tenants" ("UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_TicketComments_TicketId" ON "TicketComments" ("TicketId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_TicketComments_UserId" ON "TicketComments" ("UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Tickets_RoomId" ON "Tickets" ("RoomId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Tickets_Severity" ON "Tickets" ("Severity");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Tickets_Status" ON "Tickets" ("Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Tickets_TenantId" ON "Tickets" ("TenantId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE UNIQUE INDEX "IX_Tickets_TicketCode" ON "Tickets" ("TicketCode");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE UNIQUE INDEX "IX_Users_Email" ON "Users" ("Email");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_Users_Role" ON "Users" ("Role");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_ViewingRequests_PreferredTime" ON "ViewingRequests" ("PreferredTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_ViewingRequests_RoomId" ON "ViewingRequests" ("RoomId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    CREATE INDEX "IX_ViewingRequests_Status" ON "ViewingRequests" ("Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    ALTER TABLE "Buildings" ADD CONSTRAINT "FK_Buildings_Users_ManagerId" FOREIGN KEY ("ManagerId") REFERENCES "Users" ("Id") ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205075708_AddFullDomainSchema') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261205075708_AddFullDomainSchema', '10.0.4');
    END IF;
END $EF$;
COMMIT;

