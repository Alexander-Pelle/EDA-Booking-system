CREATE TABLE IF NOT EXISTS "Bookings" (
    "Id" uuid NOT NULL PRIMARY KEY,
    "ResourceId" uuid NOT NULL,
    "CustomerName" character varying(200) NOT NULL,
    "CustomerEmail" character varying(100),
    "StartAt" timestamp with time zone NOT NULL,
    "EndAt" timestamp with time zone NOT NULL,
    "Status" integer NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL
);

CREATE INDEX IF NOT EXISTS "IX_Bookings_ResourceId" ON "Bookings" ("ResourceId");

CREATE TABLE IF NOT EXISTS "BookingEvents" (
    "Id" uuid NOT NULL PRIMARY KEY,
    "BookingId" uuid NOT NULL,
    "Type" character varying(100) NOT NULL,
    "PayloadJson" text NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    FOREIGN KEY ("BookingId") REFERENCES "Bookings" ("Id") ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS "IX_BookingEvents_BookingId" ON "BookingEvents" ("BookingId");

CREATE TABLE IF NOT EXISTS "Outbox" (
    "Id" uuid NOT NULL PRIMARY KEY,
    "AggregateType" text NOT NULL,
    "AggregateId" uuid NOT NULL,
    "EventType" text NOT NULL,
    "PayloadJson" text NOT NULL,
    "Status" integer NOT NULL,
    "RetryCount" integer NOT NULL,
    "Attempts" integer NOT NULL,
    "LastError" text,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL
);

CREATE INDEX IF NOT EXISTS "IX_Outbox_Status_CreatedAt" ON "Outbox" ("Status", "CreatedAt");

CREATE TABLE IF NOT EXISTS "IdempotencyKeys" (
    "Key" character varying(200) NOT NULL PRIMARY KEY,
    "Route" text NOT NULL,
    "Response" text NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL
);

CREATE INDEX IF NOT EXISTS "IX_IdempotencyKeys_Route_Key" ON "IdempotencyKeys" ("Route", "Key");

