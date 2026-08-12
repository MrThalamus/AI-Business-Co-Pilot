CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE TABLE businesses (
        "Id" uuid NOT NULL,
        "OwnerName" character varying(200) NOT NULL,
        "Email" character varying(320) NOT NULL,
        "PasswordHash" character varying(500) NOT NULL,
        "BusinessName" character varying(200) NOT NULL,
        "PhoneNumber" character varying(32),
        "IsActive" boolean NOT NULL,
        "FacebookPageId" character varying(128),
        "FacebookPageName" character varying(200),
        "EncryptedPageAccessToken" character varying(2000),
        "PageTokenExpiresAtUtc" timestamp with time zone,
        "PageTokenIsValid" boolean NOT NULL,
        "InstagramAccountId" character varying(128),
        "WhatsAppPhoneNumberId" character varying(128),
        "NegotiationEnabled" boolean NOT NULL,
        "CommentAutoReplyEnabled" boolean NOT NULL,
        "DmAutoReplyEnabled" boolean NOT NULL,
        "StyleCalibratedAtUtc" timestamp with time zone,
        "CreatedAtUtc" timestamp with time zone NOT NULL,
        "UpdatedAtUtc" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_businesses" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE TABLE owner_style_samples (
        "Id" uuid NOT NULL,
        "BusinessId" uuid NOT NULL,
        "Source" integer NOT NULL,
        "Prompt" character varying(1000),
        "SampleText" character varying(4000) NOT NULL,
        "Language" character varying(16),
        "CapturedAtUtc" timestamp with time zone NOT NULL,
        "CreatedAtUtc" timestamp with time zone NOT NULL,
        "UpdatedAtUtc" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_owner_style_samples" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_owner_style_samples_businesses_BusinessId" FOREIGN KEY ("BusinessId") REFERENCES businesses ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE TABLE products (
        "Id" uuid NOT NULL,
        "BusinessId" uuid NOT NULL,
        "Name" character varying(200) NOT NULL,
        "Description" character varying(4000),
        "Sku" character varying(64),
        "PrimaryImageUrl" character varying(1000),
        "Price" numeric(18,2) NOT NULL,
        "PriceFloor" numeric(18,2),
        "MaxDiscountPercent" numeric(5,2),
        "NegotiationEnabled" boolean NOT NULL,
        "StockQuantity" integer NOT NULL,
        "StockStatus" integer NOT NULL,
        "LastRestockedAtUtc" timestamp with time zone,
        "CreatedAtUtc" timestamp with time zone NOT NULL,
        "UpdatedAtUtc" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_products" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_products_businesses_BusinessId" FOREIGN KEY ("BusinessId") REFERENCES businesses ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE TABLE conversations (
        "Id" uuid NOT NULL,
        "BusinessId" uuid NOT NULL,
        "Platform" integer NOT NULL,
        "ExternalThreadId" character varying(128) NOT NULL,
        "CustomerExternalId" character varying(128) NOT NULL,
        "CustomerName" character varying(200),
        "Status" integer NOT NULL,
        "RequiresOwnerAttention" boolean NOT NULL,
        "EscalationReason" character varying(500),
        "ProductId" uuid,
        "LastMessageAtUtc" timestamp with time zone,
        "CreatedAtUtc" timestamp with time zone NOT NULL,
        "UpdatedAtUtc" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_conversations" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_conversations_businesses_BusinessId" FOREIGN KEY ("BusinessId") REFERENCES businesses ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_conversations_products_ProductId" FOREIGN KEY ("ProductId") REFERENCES products ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE TABLE inquiry_contacts (
        "Id" uuid NOT NULL,
        "BusinessId" uuid NOT NULL,
        "ProductId" uuid NOT NULL,
        "Platform" integer NOT NULL,
        "CustomerExternalId" character varying(128) NOT NULL,
        "CustomerName" character varying(200),
        "SourceCommentId" uuid,
        "SourceConversationId" uuid,
        "InquiredAtUtc" timestamp with time zone NOT NULL,
        "WantsRestockAlert" boolean NOT NULL,
        "HasBeenNotified" boolean NOT NULL,
        "CreatedAtUtc" timestamp with time zone NOT NULL,
        "UpdatedAtUtc" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_inquiry_contacts" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_inquiry_contacts_products_ProductId" FOREIGN KEY ("ProductId") REFERENCES products ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE TABLE posts (
        "Id" uuid NOT NULL,
        "BusinessId" uuid NOT NULL,
        "ProductId" uuid,
        "RawImageUrl" character varying(1000) NOT NULL,
        "RefinedImageUrl" character varying(1000),
        "GeneratedCaption" character varying(4000),
        "FinalCaption" character varying(4000),
        "Status" integer NOT NULL,
        "Platform" integer NOT NULL,
        "ApprovedAtUtc" timestamp with time zone,
        "PublishedAtUtc" timestamp with time zone,
        "ExternalPostId" character varying(128),
        "FailureReason" character varying(1000),
        "CreatedAtUtc" timestamp with time zone NOT NULL,
        "UpdatedAtUtc" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_posts" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_posts_businesses_BusinessId" FOREIGN KEY ("BusinessId") REFERENCES businesses ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_posts_products_ProductId" FOREIGN KEY ("ProductId") REFERENCES products ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE TABLE product_engagement_stats (
        "Id" uuid NOT NULL,
        "BusinessId" uuid NOT NULL,
        "ProductId" uuid NOT NULL,
        "CommentInquiryCount" integer NOT NULL,
        "DmInquiryCount" integer NOT NULL,
        "NegotiationCount" integer NOT NULL,
        "SaleCount" integer NOT NULL,
        "InquiryToSaleRatio" numeric(6,4),
        "AverageDiscountPercent" numeric(5,2),
        "IsStale" boolean NOT NULL,
        "LastInquiryAtUtc" timestamp with time zone,
        "LastSaleAtUtc" timestamp with time zone,
        "LastCalculatedAtUtc" timestamp with time zone,
        "CreatedAtUtc" timestamp with time zone NOT NULL,
        "UpdatedAtUtc" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_product_engagement_stats" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_product_engagement_stats_products_ProductId" FOREIGN KEY ("ProductId") REFERENCES products ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE TABLE messages (
        "Id" uuid NOT NULL,
        "BusinessId" uuid NOT NULL,
        "ConversationId" uuid NOT NULL,
        "ExternalMessageId" character varying(128),
        "Direction" integer NOT NULL,
        "Author" integer NOT NULL,
        "Text" character varying(4000) NOT NULL,
        "IsAiGenerated" boolean NOT NULL,
        "OwnerApproved" boolean NOT NULL,
        "SentAtUtc" timestamp with time zone NOT NULL,
        "CreatedAtUtc" timestamp with time zone NOT NULL,
        "UpdatedAtUtc" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_messages" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_messages_conversations_ConversationId" FOREIGN KEY ("ConversationId") REFERENCES conversations ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE TABLE negotiations (
        "Id" uuid NOT NULL,
        "BusinessId" uuid NOT NULL,
        "ProductId" uuid NOT NULL,
        "ConversationId" uuid,
        "CustomerExternalId" character varying(128) NOT NULL,
        "ListedPrice" numeric(18,2) NOT NULL,
        "FloorPriceSnapshot" numeric(18,2),
        "MaxDiscountPercentSnapshot" numeric(5,2),
        "CustomerOfferPrice" numeric(18,2),
        "AiCounterOfferPrice" numeric(18,2),
        "AgreedPrice" numeric(18,2),
        "RoundCount" integer NOT NULL,
        "Status" integer NOT NULL,
        "EscalatedAtUtc" timestamp with time zone,
        "OwnerDecidedAtUtc" timestamp with time zone,
        "ClosedAtUtc" timestamp with time zone,
        "CreatedAtUtc" timestamp with time zone NOT NULL,
        "UpdatedAtUtc" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_negotiations" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_negotiations_conversations_ConversationId" FOREIGN KEY ("ConversationId") REFERENCES conversations ("Id") ON DELETE SET NULL,
        CONSTRAINT "FK_negotiations_products_ProductId" FOREIGN KEY ("ProductId") REFERENCES products ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE TABLE restock_notifications (
        "Id" uuid NOT NULL,
        "BusinessId" uuid NOT NULL,
        "ProductId" uuid NOT NULL,
        "InquiryContactId" uuid NOT NULL,
        "Platform" integer NOT NULL,
        "Status" integer NOT NULL,
        "MessageText" character varying(2000),
        "SentAtUtc" timestamp with time zone,
        "FailureReason" character varying(1000),
        "CreatedAtUtc" timestamp with time zone NOT NULL,
        "UpdatedAtUtc" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_restock_notifications" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_restock_notifications_inquiry_contacts_InquiryContactId" FOREIGN KEY ("InquiryContactId") REFERENCES inquiry_contacts ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_restock_notifications_products_ProductId" FOREIGN KEY ("ProductId") REFERENCES products ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE TABLE comments (
        "Id" uuid NOT NULL,
        "BusinessId" uuid NOT NULL,
        "PostId" uuid NOT NULL,
        "ProductId" uuid,
        "ExternalCommentId" character varying(128) NOT NULL,
        "AuthorExternalId" character varying(128) NOT NULL,
        "AuthorName" character varying(200),
        "Text" character varying(4000) NOT NULL,
        "ReceivedAtUtc" timestamp with time zone NOT NULL,
        "Intent" integer NOT NULL,
        "Status" integer NOT NULL,
        "IntentConfidence" double precision,
        "SuggestedReply" character varying(4000),
        "SentReply" character varying(4000),
        "WasAutoReplied" boolean NOT NULL,
        "RepliedAtUtc" timestamp with time zone,
        "CreatedAtUtc" timestamp with time zone NOT NULL,
        "UpdatedAtUtc" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_comments" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_comments_businesses_BusinessId" FOREIGN KEY ("BusinessId") REFERENCES businesses ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_comments_posts_PostId" FOREIGN KEY ("PostId") REFERENCES posts ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_comments_products_ProductId" FOREIGN KEY ("ProductId") REFERENCES products ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_businesses_Email" ON businesses ("Email");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_businesses_FacebookPageId" ON businesses ("FacebookPageId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_comments_BusinessId_ExternalCommentId" ON comments ("BusinessId", "ExternalCommentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_comments_BusinessId_Status" ON comments ("BusinessId", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_comments_PostId" ON comments ("PostId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_comments_ProductId" ON comments ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_conversations_BusinessId_Platform_ExternalThreadId" ON conversations ("BusinessId", "Platform", "ExternalThreadId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_conversations_BusinessId_RequiresOwnerAttention" ON conversations ("BusinessId", "RequiresOwnerAttention");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_conversations_ProductId" ON conversations ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_inquiry_contacts_BusinessId_HasBeenNotified" ON inquiry_contacts ("BusinessId", "HasBeenNotified");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_inquiry_contacts_BusinessId_ProductId_Platform_CustomerExte~" ON inquiry_contacts ("BusinessId", "ProductId", "Platform", "CustomerExternalId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_inquiry_contacts_ProductId" ON inquiry_contacts ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_messages_BusinessId_ExternalMessageId" ON messages ("BusinessId", "ExternalMessageId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_messages_ConversationId_SentAtUtc" ON messages ("ConversationId", "SentAtUtc");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_negotiations_BusinessId_ProductId" ON negotiations ("BusinessId", "ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_negotiations_BusinessId_Status" ON negotiations ("BusinessId", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_negotiations_ConversationId" ON negotiations ("ConversationId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_negotiations_ProductId" ON negotiations ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_owner_style_samples_BusinessId" ON owner_style_samples ("BusinessId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_posts_BusinessId_Status" ON posts ("BusinessId", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_posts_ExternalPostId" ON posts ("ExternalPostId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_posts_ProductId" ON posts ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_product_engagement_stats_BusinessId_IsStale" ON product_engagement_stats ("BusinessId", "IsStale");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_product_engagement_stats_ProductId" ON product_engagement_stats ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_products_BusinessId_Sku" ON products ("BusinessId", "Sku");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_products_BusinessId_StockStatus" ON products ("BusinessId", "StockStatus");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_restock_notifications_BusinessId_Status" ON restock_notifications ("BusinessId", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_restock_notifications_InquiryContactId" ON restock_notifications ("InquiryContactId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    CREATE INDEX "IX_restock_notifications_ProductId" ON restock_notifications ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260812174117_InitialCreate') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20260812174117_InitialCreate', '10.0.11');
    END IF;
END $EF$;
COMMIT;

