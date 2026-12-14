/* ============================================================================
   StockApp - SKRIP LENGKAP DATABASE (untuk membangun dari nol di komputer lain)

   Isi, berurutan:
     1. Database StockApp
     2. Tabel master, transaksi, stok, log (rancangan database)
     3. Employees, LoginLogs, UserAuth (login buatan sendiri, tanpa ASP.NET Identity)
     4. AppParameters + AppParameterValues (kode singkat, IsEditable, IsAddable)
     5. Data awal: 3 gudang, 4 karyawan, akun admin, 10 parameter
     6. Roles, Menus, Role User, Role Menu (scripts 16-19)
     6b. Audit Trail (script 20), forgot password: PasswordResetTokens + parameter RESETMIN (script 21), Email Log (script 22, PO: script 23)
   7. Code generators: usp_GenerateEntity, usp_GenerateDto, usp_GenerateController, usp_GenerateService, usp_GenerateServiceInterface

   First login:  username  admin   password  Admin123!   (change it after signing in)
   New employee accounts get the initial password from parameter PASS: P@ssw0rd (must be changed at first login).

   Cara pakai: buka di SSMS / Azure Data Studio, sambungkan ke SQL Server laptop
   (localhost atau localhost\SQLEXPRESS), lalu jalankan seluruh file (F5).
   Hanya untuk database BARU. Kalau database StockApp sudah berisi tabel, skrip berhenti
   sendiri dan tidak mengubah apa pun. Tidak memakai EF Migrations.

   Connection string di appsettings.json laptop, contoh:
     Server=localhost;Database=StockApp;Trusted_Connection=True;TrustServerCertificate=True
   ============================================================================ */

USE master;
GO

IF DB_ID(N'StockApp') IS NULL
    CREATE DATABASE StockApp;
GO

USE StockApp;
GO

SET NOCOUNT ON;
GO

-- Pengaman: kalau tabel sudah ada, lewati seluruh sisa skrip.
IF OBJECT_ID(N'dbo.Warehouses', N'U') IS NOT NULL
BEGIN
    PRINT N'DIHENTIKAN: database StockApp sudah berisi tabel. Skrip ini hanya untuk database baru.';
    SET NOEXEC ON;
END
GO

/* ============================================================================
   1. DATA MASTER
   ============================================================================ */

CREATE TABLE dbo.Warehouses (
    Id          INT IDENTITY(1,1) NOT NULL,
    Code        NVARCHAR(20)  NOT NULL,
    Name        NVARCHAR(100) NOT NULL,
    Address     NVARCHAR(300) NULL,
    IsActive    BIT           NOT NULL CONSTRAINT DF_Warehouses_IsActive  DEFAULT (1),
    CreatedAt   DATETIME2(7)  NOT NULL CONSTRAINT DF_Warehouses_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt   DATETIME2(7)  NULL,
    [RowVersion] ROWVERSION   NOT NULL,
    CONSTRAINT PK_Warehouses PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_Warehouses_Code UNIQUE (Code)
);
GO

CREATE TABLE dbo.Categories (
    Id          INT IDENTITY(1,1) NOT NULL,
    Name        NVARCHAR(100) NOT NULL,
    Description NVARCHAR(300) NULL,
    IsActive    BIT           NOT NULL CONSTRAINT DF_Categories_IsActive  DEFAULT (1),
    CreatedAt   DATETIME2(7)  NOT NULL CONSTRAINT DF_Categories_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt   DATETIME2(7)  NULL,
    [RowVersion] ROWVERSION   NOT NULL,
    CONSTRAINT PK_Categories PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_Categories_Name UNIQUE (Name)
);
GO

CREATE TABLE dbo.Units (
    Id          INT IDENTITY(1,1) NOT NULL,
    Code        NVARCHAR(20)  NOT NULL,
    Name        NVARCHAR(50)  NOT NULL,
    IsActive    BIT           NOT NULL CONSTRAINT DF_Units_IsActive  DEFAULT (1),
    CreatedAt   DATETIME2(7)  NOT NULL CONSTRAINT DF_Units_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt   DATETIME2(7)  NULL,
    [RowVersion] ROWVERSION   NOT NULL,
    CONSTRAINT PK_Units PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_Units_Code UNIQUE (Code)
);
GO

CREATE TABLE dbo.Suppliers (
    Id            INT IDENTITY(1,1) NOT NULL,
    Code          NVARCHAR(20)  NOT NULL,
    Name          NVARCHAR(150) NOT NULL,
    ContactPerson NVARCHAR(100) NULL,
    Phone         NVARCHAR(30)  NULL,
    Email         NVARCHAR(150) NULL,
    Address       NVARCHAR(300) NULL,
    IsActive      BIT           NOT NULL CONSTRAINT DF_Suppliers_IsActive  DEFAULT (1),
    CreatedAt     DATETIME2(7)  NOT NULL CONSTRAINT DF_Suppliers_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt     DATETIME2(7)  NULL,
    [RowVersion]  ROWVERSION    NOT NULL,
    CONSTRAINT PK_Suppliers PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_Suppliers_Code UNIQUE (Code)
);
GO

CREATE TABLE dbo.Items (
    Id          INT IDENTITY(1,1) NOT NULL,
    Code        NVARCHAR(30)  NOT NULL,
    Name        NVARCHAR(200) NOT NULL,
    CategoryId  INT           NOT NULL,
    UnitId      INT           NOT NULL,
    MinStock    DECIMAL(18,2) NOT NULL CONSTRAINT DF_Items_MinStock DEFAULT (0),
    Description NVARCHAR(500) NULL,
    IsActive    BIT           NOT NULL CONSTRAINT DF_Items_IsActive  DEFAULT (1),
    CreatedAt   DATETIME2(7)  NOT NULL CONSTRAINT DF_Items_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt   DATETIME2(7)  NULL,
    [RowVersion] ROWVERSION   NOT NULL,
    CONSTRAINT PK_Items PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_Items_Code UNIQUE (Code),
    CONSTRAINT CK_Items_MinStock CHECK (MinStock >= 0),
    CONSTRAINT FK_Items_Categories FOREIGN KEY (CategoryId) REFERENCES dbo.Categories (Id),
    CONSTRAINT FK_Items_Units      FOREIGN KEY (UnitId)     REFERENCES dbo.Units (Id)
);
GO
CREATE INDEX IX_Items_CategoryId ON dbo.Items (CategoryId);
CREATE INDEX IX_Items_UnitId     ON dbo.Items (UnitId);
GO

/* ============================================================================
   3. TABEL PENDUKUNG
   ============================================================================ */


CREATE TABLE dbo.DocumentCounters (
    Prefix     NVARCHAR(10) NOT NULL,   -- PO, GR, GI, SO
    [Year]     INT          NOT NULL,
    LastNumber INT          NOT NULL CONSTRAINT DF_DocumentCounters_LastNumber DEFAULT (0),
    CONSTRAINT PK_DocumentCounters PRIMARY KEY CLUSTERED (Prefix, [Year])
);
GO

/* Mengambil nomor dokumen berikutnya, mis. GR-2026-0012. Panggil dalam transaksi
   yang sama dengan pembuatan dokumen supaya tidak ada nomor ganda. */
CREATE PROCEDURE dbo.usp_NextDocumentNumber
    @Prefix NVARCHAR(10),
    @Year   INT,
    @Number NVARCHAR(30) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @n INT;

    UPDATE dbo.DocumentCounters WITH (UPDLOCK, HOLDLOCK)
       SET @n = LastNumber = LastNumber + 1
     WHERE Prefix = @Prefix AND [Year] = @Year;

    IF @@ROWCOUNT = 0
    BEGIN
        INSERT INTO dbo.DocumentCounters (Prefix, [Year], LastNumber) VALUES (@Prefix, @Year, 1);
        SET @n = 1;
    END

    SET @Number = CONCAT(@Prefix, N'-', @Year, N'-',
                         CASE WHEN @n > 9999 THEN CAST(@n AS NVARCHAR(10))
                              ELSE RIGHT(CONCAT(N'0000', @n), 4) END);
END
GO

/* ============================================================================
   4. PEMBELIAN
   ============================================================================ */

CREATE TABLE dbo.PurchaseOrders (
    Id           INT IDENTITY(1,1) NOT NULL,
    PoNumber     NVARCHAR(30)  NOT NULL,
    SupplierId   INT           NOT NULL,
    OrderDate    DATE          NOT NULL,
    ExpectedDate DATE          NULL,
    OrderType    NVARCHAR(10)  NOT NULL CONSTRAINT DF_PurchaseOrders_OrderType  DEFAULT (N'Goods'),
    IncludeVat   BIT           NOT NULL CONSTRAINT DF_PurchaseOrders_IncludeVat DEFAULT (0),
    VatPercent   DECIMAL(5,2)  NOT NULL CONSTRAINT DF_PurchaseOrders_VatPercent DEFAULT (0),
    Status       NVARCHAR(20)  NOT NULL CONSTRAINT DF_PurchaseOrders_Status DEFAULT (N'Draft'),
    Notes        NVARCHAR(500) NULL,
    ApprovedBy   NVARCHAR(450) NULL,
    ApprovedAt   DATETIME2(7)  NULL,
    CreatedBy    NVARCHAR(450) NULL,
    CreatedAt    DATETIME2(7)  NOT NULL CONSTRAINT DF_PurchaseOrders_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedBy    NVARCHAR(450) NULL,
    UpdatedAt    DATETIME2(7)  NULL,
    [RowVersion] ROWVERSION    NOT NULL,
    CONSTRAINT PK_PurchaseOrders PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_PurchaseOrders_PoNumber UNIQUE (PoNumber),
    CONSTRAINT CK_PurchaseOrders_Status CHECK (Status IN (N'Draft', N'Approved', N'Partially Received', N'Closed', N'Cancelled')),
    CONSTRAINT CK_PurchaseOrders_OrderType CHECK (OrderType IN (N'Goods', N'Service')),
    CONSTRAINT FK_PurchaseOrders_Suppliers FOREIGN KEY (SupplierId) REFERENCES dbo.Suppliers (Id)
);
GO
CREATE INDEX IX_PurchaseOrders_SupplierId ON dbo.PurchaseOrders (SupplierId);
CREATE INDEX IX_PurchaseOrders_OrderDate  ON dbo.PurchaseOrders (OrderDate);
GO

CREATE TABLE dbo.PurchaseOrderLines (
    Id              INT IDENTITY(1,1) NOT NULL,
    PurchaseOrderId INT           NOT NULL,
    ItemId          INT           NULL,       -- empty for a Service line
    Description     NVARCHAR(300) NULL,       -- used by Service lines
    Quantity        DECIMAL(18,2) NOT NULL,
    UnitPrice       DECIMAL(18,2) NOT NULL CONSTRAINT DF_PurchaseOrderLines_UnitPrice DEFAULT (0),
    CONSTRAINT PK_PurchaseOrderLines PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT CK_PurchaseOrderLines_ItemOrDescription CHECK (ItemId IS NOT NULL OR Description IS NOT NULL),
    CONSTRAINT CK_PurchaseOrderLines_Quantity  CHECK (Quantity > 0),
    CONSTRAINT CK_PurchaseOrderLines_UnitPrice CHECK (UnitPrice >= 0),
    CONSTRAINT FK_PurchaseOrderLines_PurchaseOrders FOREIGN KEY (PurchaseOrderId) REFERENCES dbo.PurchaseOrders (Id) ON DELETE CASCADE,
    CONSTRAINT FK_PurchaseOrderLines_Items          FOREIGN KEY (ItemId)          REFERENCES dbo.Items (Id)
);
GO
CREATE INDEX IX_PurchaseOrderLines_ItemId ON dbo.PurchaseOrderLines (ItemId);
-- One goods line per item in a PO (service lines have no item)
CREATE UNIQUE INDEX UX_PurchaseOrderLines_PO_Item ON dbo.PurchaseOrderLines (PurchaseOrderId, ItemId) WHERE ItemId IS NOT NULL;
GO

/* ============================================================================
   5. PENERIMAAN BARANG (GR)
   ============================================================================ */

CREATE TABLE dbo.GoodsReceipts (
    Id              INT IDENTITY(1,1) NOT NULL,
    GrNumber        NVARCHAR(30)  NOT NULL,
    PurchaseOrderId INT           NULL,       -- kosong bila barang masuk tanpa PO
    SupplierId      INT           NOT NULL,
    WarehouseId     INT           NOT NULL,
    ReceiptDate     DATE          NOT NULL,
    DeliveryNoteNo  NVARCHAR(50)  NULL,
    Status          NVARCHAR(20)  NOT NULL CONSTRAINT DF_GoodsReceipts_Status DEFAULT (N'Draft'),
    Notes           NVARCHAR(500) NULL,
    PostedBy        NVARCHAR(450) NULL,
    PostedAt        DATETIME2(7)  NULL,
    CreatedBy       NVARCHAR(450) NULL,
    CreatedAt       DATETIME2(7)  NOT NULL CONSTRAINT DF_GoodsReceipts_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedBy       NVARCHAR(450) NULL,
    UpdatedAt       DATETIME2(7)  NULL,
    [RowVersion]    ROWVERSION    NOT NULL,
    CONSTRAINT PK_GoodsReceipts PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_GoodsReceipts_GrNumber UNIQUE (GrNumber),
    CONSTRAINT CK_GoodsReceipts_Status CHECK (Status IN (N'Draft', N'Diposting', N'Dibatalkan')),
    CONSTRAINT FK_GoodsReceipts_PurchaseOrders FOREIGN KEY (PurchaseOrderId) REFERENCES dbo.PurchaseOrders (Id),
    CONSTRAINT FK_GoodsReceipts_Suppliers      FOREIGN KEY (SupplierId)      REFERENCES dbo.Suppliers (Id),
    CONSTRAINT FK_GoodsReceipts_Warehouses     FOREIGN KEY (WarehouseId)     REFERENCES dbo.Warehouses (Id)
);
GO
CREATE INDEX IX_GoodsReceipts_PurchaseOrderId ON dbo.GoodsReceipts (PurchaseOrderId);
CREATE INDEX IX_GoodsReceipts_SupplierId      ON dbo.GoodsReceipts (SupplierId);
CREATE INDEX IX_GoodsReceipts_WarehouseId     ON dbo.GoodsReceipts (WarehouseId);
CREATE INDEX IX_GoodsReceipts_ReceiptDate     ON dbo.GoodsReceipts (ReceiptDate);
GO

CREATE TABLE dbo.GoodsReceiptLines (
    Id                  INT IDENTITY(1,1) NOT NULL,
    GoodsReceiptId      INT           NOT NULL,
    ItemId              INT           NOT NULL,
    PurchaseOrderLineId INT           NULL,
    Quantity            DECIMAL(18,2) NOT NULL,
    CONSTRAINT PK_GoodsReceiptLines PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT CK_GoodsReceiptLines_Quantity CHECK (Quantity > 0),
    CONSTRAINT FK_GoodsReceiptLines_GoodsReceipts      FOREIGN KEY (GoodsReceiptId)      REFERENCES dbo.GoodsReceipts (Id) ON DELETE CASCADE,
    CONSTRAINT FK_GoodsReceiptLines_Items              FOREIGN KEY (ItemId)              REFERENCES dbo.Items (Id),
    CONSTRAINT FK_GoodsReceiptLines_PurchaseOrderLines FOREIGN KEY (PurchaseOrderLineId) REFERENCES dbo.PurchaseOrderLines (Id)
);
GO
CREATE INDEX IX_GoodsReceiptLines_GoodsReceiptId      ON dbo.GoodsReceiptLines (GoodsReceiptId);
CREATE INDEX IX_GoodsReceiptLines_ItemId              ON dbo.GoodsReceiptLines (ItemId);
CREATE INDEX IX_GoodsReceiptLines_PurchaseOrderLineId ON dbo.GoodsReceiptLines (PurchaseOrderLineId);
GO

/* ============================================================================
   6. PENGELUARAN BARANG (GI)
   ============================================================================ */

CREATE TABLE dbo.GoodsIssues (
    Id          INT IDENTITY(1,1) NOT NULL,
    GiNumber    NVARCHAR(30)  NOT NULL,
    WarehouseId INT           NOT NULL,
    IssueDate   DATE          NOT NULL,
    IssuedTo    NVARCHAR(150) NOT NULL,
    Purpose     NVARCHAR(200) NULL,
    Status      NVARCHAR(20)  NOT NULL CONSTRAINT DF_GoodsIssues_Status DEFAULT (N'Draft'),
    PostedBy    NVARCHAR(450) NULL,
    PostedAt    DATETIME2(7)  NULL,
    CreatedBy   NVARCHAR(450) NULL,
    CreatedAt   DATETIME2(7)  NOT NULL CONSTRAINT DF_GoodsIssues_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedBy   NVARCHAR(450) NULL,
    UpdatedAt   DATETIME2(7)  NULL,
    [RowVersion] ROWVERSION   NOT NULL,
    CONSTRAINT PK_GoodsIssues PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_GoodsIssues_GiNumber UNIQUE (GiNumber),
    CONSTRAINT CK_GoodsIssues_Status CHECK (Status IN (N'Draft', N'Diposting', N'Dibatalkan')),
    CONSTRAINT FK_GoodsIssues_Warehouses FOREIGN KEY (WarehouseId) REFERENCES dbo.Warehouses (Id)
);
GO
CREATE INDEX IX_GoodsIssues_WarehouseId ON dbo.GoodsIssues (WarehouseId);
CREATE INDEX IX_GoodsIssues_IssueDate   ON dbo.GoodsIssues (IssueDate);
GO

CREATE TABLE dbo.GoodsIssueLines (
    Id           INT IDENTITY(1,1) NOT NULL,
    GoodsIssueId INT           NOT NULL,
    ItemId       INT           NOT NULL,
    Quantity     DECIMAL(18,2) NOT NULL,
    CONSTRAINT PK_GoodsIssueLines PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT CK_GoodsIssueLines_Quantity CHECK (Quantity > 0),
    CONSTRAINT FK_GoodsIssueLines_GoodsIssues FOREIGN KEY (GoodsIssueId) REFERENCES dbo.GoodsIssues (Id) ON DELETE CASCADE,
    CONSTRAINT FK_GoodsIssueLines_Items       FOREIGN KEY (ItemId)       REFERENCES dbo.Items (Id)
);
GO
CREATE INDEX IX_GoodsIssueLines_GoodsIssueId ON dbo.GoodsIssueLines (GoodsIssueId);
CREATE INDEX IX_GoodsIssueLines_ItemId       ON dbo.GoodsIssueLines (ItemId);
GO

/* ============================================================================
   7. STOCK OPNAME
   ============================================================================ */

CREATE TABLE dbo.StockOpnames (
    Id           INT IDENTITY(1,1) NOT NULL,
    OpnameNumber NVARCHAR(30)  NOT NULL,
    WarehouseId  INT           NOT NULL,
    OpnameDate   DATE          NOT NULL,
    Status       NVARCHAR(20)  NOT NULL CONSTRAINT DF_StockOpnames_Status DEFAULT (N'Draft'),
    Notes        NVARCHAR(500) NULL,
    ApprovedBy   NVARCHAR(450) NULL,
    ApprovedAt   DATETIME2(7)  NULL,
    CreatedBy    NVARCHAR(450) NULL,
    CreatedAt    DATETIME2(7)  NOT NULL CONSTRAINT DF_StockOpnames_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedBy    NVARCHAR(450) NULL,
    UpdatedAt    DATETIME2(7)  NULL,
    [RowVersion] ROWVERSION    NOT NULL,
    CONSTRAINT PK_StockOpnames PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_StockOpnames_OpnameNumber UNIQUE (OpnameNumber),
    CONSTRAINT CK_StockOpnames_Status CHECK (Status IN (N'Draft', N'Diajukan', N'Disetujui', N'Ditolak', N'Dibatalkan')),
    CONSTRAINT FK_StockOpnames_Warehouses FOREIGN KEY (WarehouseId) REFERENCES dbo.Warehouses (Id)
);
GO
CREATE INDEX IX_StockOpnames_WarehouseId ON dbo.StockOpnames (WarehouseId);
CREATE INDEX IX_StockOpnames_OpnameDate  ON dbo.StockOpnames (OpnameDate);
GO

CREATE TABLE dbo.StockOpnameLines (
    Id             INT IDENTITY(1,1) NOT NULL,
    StockOpnameId  INT           NOT NULL,
    ItemId         INT           NOT NULL,
    SystemQty      DECIMAL(18,2) NOT NULL,   -- stok sistem saat opname dibuat (disalin)
    CountedQty     DECIMAL(18,2) NOT NULL,   -- hasil hitung fisik
    Note           NVARCHAR(200) NULL,
    CONSTRAINT PK_StockOpnameLines PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_StockOpnameLines_Item UNIQUE (StockOpnameId, ItemId),
    CONSTRAINT CK_StockOpnameLines_CountedQty CHECK (CountedQty >= 0),
    CONSTRAINT FK_StockOpnameLines_StockOpnames FOREIGN KEY (StockOpnameId) REFERENCES dbo.StockOpnames (Id) ON DELETE CASCADE,
    CONSTRAINT FK_StockOpnameLines_Items        FOREIGN KEY (ItemId)        REFERENCES dbo.Items (Id)
);
GO
CREATE INDEX IX_StockOpnameLines_ItemId ON dbo.StockOpnameLines (ItemId);
GO

/* ============================================================================
   8. LEDGER STOK
   Hanya boleh INSERT. Positif = masuk, negatif = keluar.
   ============================================================================ */

CREATE TABLE dbo.StockMovements (
    Id                 BIGINT IDENTITY(1,1) NOT NULL,
    ItemId             INT           NOT NULL,
    WarehouseId        INT           NOT NULL,
    MovementType       NVARCHAR(20)  NOT NULL,
    Quantity           DECIMAL(18,2) NOT NULL,
    MovementDate       DATETIME2(7)  NOT NULL CONSTRAINT DF_StockMovements_MovementDate DEFAULT (SYSUTCDATETIME()),
    SourceType         NVARCHAR(30)  NOT NULL,
    SourceId           INT           NOT NULL,
    SourceNumber       NVARCHAR(30)  NOT NULL,
    ReversesMovementId BIGINT        NULL,
    CreatedBy          NVARCHAR(450) NULL,
    CreatedAt          DATETIME2(7)  NOT NULL CONSTRAINT DF_StockMovements_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_StockMovements PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT CK_StockMovements_Quantity     CHECK (Quantity <> 0),
    CONSTRAINT CK_StockMovements_MovementType CHECK (MovementType IN (N'Receipt', N'Issue', N'Adjustment', N'Reversal')),
    CONSTRAINT CK_StockMovements_SourceType   CHECK (SourceType IN (N'GoodsReceipt', N'GoodsIssue', N'StockOpname')),
    CONSTRAINT FK_StockMovements_Items      FOREIGN KEY (ItemId)             REFERENCES dbo.Items (Id),
    CONSTRAINT FK_StockMovements_Warehouses FOREIGN KEY (WarehouseId)        REFERENCES dbo.Warehouses (Id),
    CONSTRAINT FK_StockMovements_Reverses   FOREIGN KEY (ReversesMovementId) REFERENCES dbo.StockMovements (Id)
);
GO
CREATE INDEX IX_StockMovements_Item_Warehouse_Date ON dbo.StockMovements (ItemId, WarehouseId, MovementDate) INCLUDE (Quantity);
CREATE INDEX IX_StockMovements_Source              ON dbo.StockMovements (SourceType, SourceId);
GO

-- Pengaman tambahan: baris ledger tidak boleh diubah atau dihapus.
CREATE TRIGGER dbo.TR_StockMovements_Immutable
ON dbo.StockMovements
AFTER UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    THROW 50001, N'StockMovements hanya boleh ditambah, tidak boleh diubah atau dihapus. Buat mutasi pembalik.', 1;
END
GO

-- Stok saat ini per barang dan gudang.
CREATE VIEW dbo.vw_StockBalance
AS
SELECT ItemId, WarehouseId, SUM(Quantity) AS Quantity
FROM dbo.StockMovements
GROUP BY ItemId, WarehouseId;
GO

/* ============================================================================
   9. LOG
   ============================================================================ */

CREATE TABLE dbo.ActivityLogs (
    Id         BIGINT IDENTITY(1,1) NOT NULL,
    UserId     NVARCHAR(450) NULL,
    UserName   NVARCHAR(256) NOT NULL,
    Action     NVARCHAR(20)  NOT NULL,
    EntityName NVARCHAR(100) NOT NULL,
    EntityId   NVARCHAR(50)  NOT NULL,
    Summary    NVARCHAR(300) NULL,
    OldValues  NVARCHAR(MAX) NULL,
    NewValues  NVARCHAR(MAX) NULL,
    IpAddress  NVARCHAR(64)  NULL,
    CreatedAt  DATETIME2(7)  NOT NULL CONSTRAINT DF_ActivityLogs_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_ActivityLogs PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT CK_ActivityLogs_Action CHECK (Action IN (N'Create', N'Update', N'Delete', N'Read', N'Post', N'Cancel', N'Approve'))
);
GO
CREATE INDEX IX_ActivityLogs_CreatedAt ON dbo.ActivityLogs (CreatedAt);
CREATE INDEX IX_ActivityLogs_Entity    ON dbo.ActivityLogs (EntityName, EntityId);
CREATE INDEX IX_ActivityLogs_UserId    ON dbo.ActivityLogs (UserId);
GO

CREATE TABLE dbo.ErrorLogs (
    Id            BIGINT IDENTITY(1,1) NOT NULL,
    CreatedAt     DATETIME2(7)  NOT NULL CONSTRAINT DF_ErrorLogs_CreatedAt DEFAULT (SYSUTCDATETIME()),
    Source        NVARCHAR(20)  NOT NULL,
    [Level]       NVARCHAR(20)  NOT NULL,
    Message       NVARCHAR(1000) NOT NULL,
    ExceptionType NVARCHAR(200) NULL,
    StackTrace    NVARCHAR(MAX) NULL,
    RequestPath   NVARCHAR(300) NULL,
    HttpMethod    NVARCHAR(10)  NULL,
    StatusCode    INT           NULL,
    UserId        NVARCHAR(450) NULL,
    TraceId       NVARCHAR(64)  NULL,
    CONSTRAINT PK_ErrorLogs PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT CK_ErrorLogs_Source CHECK (Source IN (N'Api', N'Web')),
    CONSTRAINT CK_ErrorLogs_Level  CHECK ([Level] IN (N'Warning', N'Error', N'Critical'))
);
GO
CREATE INDEX IX_ErrorLogs_CreatedAt ON dbo.ErrorLogs (CreatedAt);
CREATE INDEX IX_ErrorLogs_TraceId   ON dbo.ErrorLogs (TraceId);
GO

GO


/* ============================================================================
   10. KARYAWAN, LOG LOGIN, DAN AKUN LOGIN
   ============================================================================ */

CREATE TABLE dbo.Employees (
    Id          INT IDENTITY(1,1) NOT NULL,
    Nik         NVARCHAR(30)  NOT NULL,
    Name        NVARCHAR(150) NOT NULL,
    Email       NVARCHAR(150) NOT NULL CONSTRAINT DF_Employees_Email     DEFAULT (N''),
    Position    NVARCHAR(100) NOT NULL CONSTRAINT DF_Employees_Position  DEFAULT (N''),
    WarehouseId INT           NULL,                                                       -- relasi ke Warehouses
    IsActive    BIT           NOT NULL CONSTRAINT DF_Employees_IsActive  DEFAULT (1),
    CreatedAt   DATETIME2(7)  NOT NULL CONSTRAINT DF_Employees_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt   DATETIME2(7)  NULL,
    [RowVersion] ROWVERSION   NOT NULL,
    CONSTRAINT PK_Employees PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_Employees_Nik UNIQUE (Nik),
    CONSTRAINT FK_Employees_Warehouses FOREIGN KEY (WarehouseId) REFERENCES dbo.Warehouses (Id)
);
GO
CREATE INDEX IX_Employees_WarehouseId ON dbo.Employees (WarehouseId);
GO

CREATE TABLE dbo.LoginLogs (
    Id         BIGINT IDENTITY(1,1) NOT NULL,
    UserName   NVARCHAR(256) NOT NULL,
    UserId     NVARCHAR(450) NULL,
    Success    BIT           NOT NULL,
    FailReason NVARCHAR(100) NULL,
    IpAddress  NVARCHAR(64)  NULL,
    UserAgent  NVARCHAR(512) NULL,
    CreatedAt  DATETIME2(7)  NOT NULL CONSTRAINT DF_LoginLogs_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_LoginLogs PRIMARY KEY CLUSTERED (Id)
);
GO
CREATE INDEX IX_LoginLogs_CreatedAt ON dbo.LoginLogs (CreatedAt);
GO

CREATE TABLE dbo.UserAuth (
    Id                 INT IDENTITY(1,1) NOT NULL,
    EmployeeId         INT           NOT NULL,   -- join ke Employees.Id
    UserName           NVARCHAR(100) NOT NULL,
    PasswordHash       NVARCHAR(500) NOT NULL,   -- format PasswordHasher .NET (PBKDF2-HMAC-SHA512)
    IsActive           BIT           NOT NULL CONSTRAINT DF_UserAuth_IsActive    DEFAULT (1),
    FailedCount        INT           NOT NULL CONSTRAINT DF_UserAuth_FailedCount DEFAULT (0),
    LockoutEnd         DATETIME2(7)  NULL,
    LastLoginAt        DATETIME2(7)  NULL,
    CreatedAt          DATETIME2(7)  NOT NULL CONSTRAINT DF_UserAuth_CreatedAt   DEFAULT (SYSUTCDATETIME()),
    UpdatedAt          DATETIME2(7)  NULL,
    [RowVersion]       ROWVERSION    NOT NULL,
    MustChangePassword BIT           NOT NULL CONSTRAINT DF_UserAuth_MustChangePassword DEFAULT (0),
    CONSTRAINT PK_UserAuth PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_UserAuth_UserName   UNIQUE (UserName),
    CONSTRAINT UQ_UserAuth_EmployeeId UNIQUE (EmployeeId),   -- 1 karyawan = 1 akun
    CONSTRAINT FK_UserAuth_Employees FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees (Id)
);
GO

/* One-time password reset links sent by email (forgot password). Only the SHA-256 hash of the token is stored. */
CREATE TABLE dbo.PasswordResetTokens (
    Id         BIGINT IDENTITY(1,1) NOT NULL,
    UserAuthId INT           NOT NULL,
    TokenHash  CHAR(64)      NOT NULL,
    ExpiresAt  DATETIME2(7)  NOT NULL,
    UsedAt     DATETIME2(7)  NULL,
    IpAddress  NVARCHAR(64)  NULL,
    CreatedAt  DATETIME2(7)  NOT NULL CONSTRAINT DF_PasswordResetTokens_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_PasswordResetTokens PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_PasswordResetTokens_TokenHash UNIQUE (TokenHash),
    CONSTRAINT FK_PasswordResetTokens_UserAuth FOREIGN KEY (UserAuthId) REFERENCES dbo.UserAuth (Id) ON DELETE CASCADE
);
CREATE INDEX IX_PasswordResetTokens_UserAuthId ON dbo.PasswordResetTokens (UserAuthId);
GO

/* Every email the system sends (or tries to send). The subject is stored, the body is not. */
CREATE TABLE dbo.EmailLogs (
    Id           BIGINT IDENTITY(1,1) NOT NULL,
    CreatedAt    DATETIME2(7)   NOT NULL CONSTRAINT DF_EmailLogs_CreatedAt DEFAULT (SYSUTCDATETIME()),
    ToAddress    NVARCHAR(256)  NOT NULL,
    Subject      NVARCHAR(200)  NOT NULL,
    Purpose      NVARCHAR(50)   NOT NULL CONSTRAINT DF_EmailLogs_Purpose DEFAULT (N'General'),
    Status       NVARCHAR(20)   NOT NULL,
    ErrorMessage NVARCHAR(1000) NULL,
    CONSTRAINT PK_EmailLogs PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT CK_EmailLogs_Status CHECK (Status IN (N'Sent', N'Failed', N'Not configured'))
);
CREATE INDEX IX_EmailLogs_CreatedAt ON dbo.EmailLogs (CreatedAt);
GO

/* ============================================================================
   11. APP PARAMETERS
   ============================================================================ */

CREATE TABLE dbo.AppParameters (
    Id           INT IDENTITY(1,1) NOT NULL,
    Code         VARCHAR(10)   NOT NULL,      -- kode singkat, dipakai program, mis. PASS
    Name         NVARCHAR(150) NOT NULL,      -- nama yang tampil di halaman
    Description  NVARCHAR(300) NULL,
    IsEditable   BIT           NOT NULL CONSTRAINT DF_AppParameters_IsEditable   DEFAULT (1),  -- 0 = data parameter (header) tidak bisa diubah
    IsAddable    BIT           NOT NULL CONSTRAINT DF_AppParameters_IsAddable    DEFAULT (1),  -- 0 = nilai (detail) baru tidak bisa ditambah
    IsEditableChild BIT        NOT NULL CONSTRAINT DF_AppParameters_IsEditableChild DEFAULT (1), -- 0 = nilai (detail) yang ada tidak bisa diubah
    IsActive     BIT           NOT NULL CONSTRAINT DF_AppParameters_IsActive     DEFAULT (1),
    CreatedAt    DATETIME2(7)  NOT NULL CONSTRAINT DF_AppParameters_CreatedAt    DEFAULT (SYSUTCDATETIME()),
    UpdatedAt    DATETIME2(7)  NULL,
    UpdatedBy    NVARCHAR(100) NULL,
    CONSTRAINT PK_AppParameters PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_AppParameters_Code UNIQUE (Code)
);
GO

CREATE TABLE dbo.AppParameterValues (
    Id          INT IDENTITY(1,1) NOT NULL,
    Code        VARCHAR(20)   NOT NULL,       -- kode parameter + urutan, mis. PASS0001
    ParameterId INT           NOT NULL,
    [Value]     NVARCHAR(500) NOT NULL,
    Label       NVARCHAR(150) NULL,           -- teks tampilan (opsional)
    SortOrder   INT           NOT NULL CONSTRAINT DF_AppParameterValues_SortOrder DEFAULT (0),
    IsActive    BIT           NOT NULL CONSTRAINT DF_AppParameterValues_IsActive  DEFAULT (1),
    CreatedAt   DATETIME2(7)  NOT NULL CONSTRAINT DF_AppParameterValues_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt   DATETIME2(7)  NULL,
    UpdatedBy   NVARCHAR(100) NULL,
    CONSTRAINT PK_AppParameterValues PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_AppParameterValues_Code UNIQUE (Code),
    CONSTRAINT UQ_AppParameterValues_Param_Value UNIQUE (ParameterId, [Value]),
    CONSTRAINT FK_AppParameterValues_AppParameters FOREIGN KEY (ParameterId)
        REFERENCES dbo.AppParameters (Id) ON DELETE CASCADE
);
GO

-- Aturan yang dijaga oleh API (bukan oleh database):
--  * IsEditable      = 0: header tidak boleh diubah
--  * IsAddable       = 0: nilai baru tidak boleh ditambah
--  * IsEditableChild = 0: nilai yang ada tidak boleh diubah
--  * salah satu dari ketiganya 0: parameter tidak boleh dinonaktifkan dan nilainya tidak boleh dihapus
--  * parameter punya minimal satu nilai
--  * parameter dinonaktifkan (IsActive = 0), bukan dihapus

/* ---- data awal ---- */
INSERT INTO dbo.AppParameters (Code, Name, Description) VALUES
 (N'PASS',        N'Password awal akun baru',       N'Dipakai saat akun dibuat otomatis dari karyawan. Pengguna wajib menggantinya saat login pertama.'),
 (N'MAXFAIL',      N'Batas salah password',       N'Akun terkunci setelah salah password sebanyak ini.'),
 (N'LOCKMIN',         N'Lama akun terkunci',       N'Dalam menit.'),
 (N'FILETYPE', N'Jenis file lampiran', N'Ekstensi file yang boleh diunggah sebagai lampiran.'),
 (N'FILEMAX',        N'Ukuran maksimal lampiran', N'Dalam MB per file.'),
 (N'STOKMINUS',          N'Izinkan stok minus',       N'Kalau false, pengeluaran barang ditolak bila stok tidak cukup.'),
 (N'LOGINRET',    N'Masa simpan login log',        N'Dalam bulan.'),
 (N'ERRORRET',    N'Masa simpan error log',        N'Dalam bulan.'),
 (N'RESETMIN',    N'Password reset link lifetime',  N'In minutes. After this time the link in the email no longer works.'),
 (N'VATPCT',      N'VAT percent',                   N'VAT (PPN) percent added to a Purchase Order when "Include VAT" is checked.');

GO

INSERT INTO dbo.AppParameterValues (Code, ParameterId, [Value], Label, SortOrder)
SELECT p.Code + RIGHT('0000' + CAST(ROW_NUMBER() OVER (PARTITION BY p.Id ORDER BY v.SortOrder) AS VARCHAR(4)), 4),
       p.Id, v.[Value], v.Label, v.SortOrder
FROM (VALUES
 (N'PASS',        N'P@ssw0rd',        NULL,                 1),
 (N'MAXFAIL',      N'5',                NULL,                 1),
 (N'LOCKMIN',         N'15',               NULL,                 1),
 (N'FILETYPE', N'pdf',              N'PDF',               1),
 (N'FILETYPE', N'zip',              N'ZIP',               2),
 (N'FILETYPE', N'jpg',              N'Gambar JPG',        3),
 (N'FILETYPE', N'png',              N'Gambar PNG',        4),
 (N'FILETYPE', N'xlsx',             N'Excel',             5),
 (N'FILETYPE', N'docx',             N'Word',              6),
 (N'FILEMAX',        N'10',               NULL,                 1),
 (N'STOKMINUS',          N'false',            NULL,                 1),
 (N'LOGINRET',    N'24',               NULL,                 1),
 (N'ERRORRET',    N'12',               NULL,                 1),
 (N'RESETMIN',    N'30',               NULL,                 1),
 (N'VATPCT',      N'11',               NULL,                 1)
) AS v (Code, [Value], Label, SortOrder)
JOIN dbo.AppParameters p ON p.Code = v.Code;
GO

GO

/* ============================================================================
   12. DATA AWAL: gudang, karyawan, akun admin
   ============================================================================ */

INSERT INTO dbo.Warehouses (Code, Name, Address) VALUES
    (N'GU', N'Gudang Utama', N'Jl. Contoh No. 1, Jakarta'),
    (N'GB', N'Gudang B',     N'Jl. Contoh No. 2, Jakarta'),
    (N'GC', N'Gudang C',     NULL);
GO

INSERT INTO dbo.Employees (Nik, Name, Email, Position, WarehouseId)
SELECT v.Nik, v.Name, v.Email, v.Position, w.Id
FROM (VALUES
    (N'EMP-001', N'Ian Keefe',      N'ian@perusahaan.co.id',  N'IT Manager',     N'GU'),
    (N'EMP-002', N'Budi Santoso',   N'budi@perusahaan.co.id', N'Staf Gudang',    N'GU'),
    (N'EMP-003', N'Sari Wulandari', N'sari@perusahaan.co.id', N'Staf Pembelian', N'GB'),
    (N'EMP-004', N'Andi Pratama',   N'andi@perusahaan.co.id', N'Kepala Gudang',  N'GB')
) AS v (Nik, Name, Email, Position, WhCode)
LEFT JOIN dbo.Warehouses w ON w.Code = v.WhCode;
GO

-- Akun admin tersambung ke EMP-001. Password: Admin123!
INSERT INTO dbo.UserAuth (EmployeeId, UserName, PasswordHash)
SELECT e.Id, N'admin', N'AQAAAAIAAYagAAAAEFqUG2ZmpeCD/MtKcJgcIIgtwD8SHGHjkkFjyJ6E6anvgHwpCL809o8GIsJrwFWwAQ=='
FROM dbo.Employees e
WHERE e.Nik = N'EMP-001';
GO

/* ============================================================================
   12b. ROLES, MENUS, ROLE USER, ROLE MENU (scripts 16-19)
   Moves Employees.Role into RoleUsers and drops the old column.
   ============================================================================ */

/* ----- 16. Roles ----- */
/* Roles table. Seeded from the old ROLE parameter and the roles employees already have.
   Nothing is removed yet (Employees.Role and parameter ROLE stay until Role User is built).
   Safe to run more than once. */

IF OBJECT_ID('dbo.Roles', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Roles (
        Id          INT IDENTITY(1,1) NOT NULL,
        Name        NVARCHAR(50)  NOT NULL,
        Description NVARCHAR(300) NULL,
        IsActive    BIT           NOT NULL CONSTRAINT DF_Roles_IsActive  DEFAULT (1),
        CreatedAt   DATETIME2(7)  NOT NULL CONSTRAINT DF_Roles_CreatedAt DEFAULT (SYSUTCDATETIME()),
        UpdatedAt   DATETIME2(7)  NULL,
        [RowVersion] ROWVERSION   NOT NULL,
        CONSTRAINT PK_Roles PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT UQ_Roles_Name UNIQUE (Name)
    );
END
GO

INSERT INTO dbo.Roles (Name, Description)
SELECT v.Name, v.Description
FROM (VALUES
    (N'Administrator', N'Full access. Can change data and manage roles. Cannot be renamed or deactivated.'),
    (N'Admin Gudang',  N'Warehouse admin.'),
    (N'Staf Gudang',   N'Warehouse staff.'),
    (N'Pembelian',     N'Purchasing.'),
    (N'Owner',         N'Owner: reports.')
) AS v (Name, Description)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Roles r WHERE r.Name = v.Name);
GO

IF COL_LENGTH('dbo.Employees', 'Role') IS NOT NULL
    EXEC (N'
        INSERT INTO dbo.Roles (Name)
        SELECT DISTINCT LTRIM(RTRIM(e.Role)) FROM dbo.Employees e
        WHERE LTRIM(RTRIM(e.Role)) <> N'''' AND NOT EXISTS (SELECT 1 FROM dbo.Roles r WHERE r.Name = LTRIM(RTRIM(e.Role)));');
GO

/* ----- 17. Menus (pages) ----- */
/* Menus: one row per page of the application (rows are seeded here; the app cannot add or delete them).
   The Menu page edits only Title and Description. The page header texts are read from this table.
   Does not touch PageInfos (it is simply no longer used). Safe to run more than once. */

IF OBJECT_ID('dbo.Menus', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Menus (
        Id          INT IDENTITY(1,1) NOT NULL,
        Path        NVARCHAR(100) NOT NULL,   -- page address without the leading slash, e.g. master/product (cannot be edited)
        Title       NVARCHAR(100) NOT NULL,   -- page name (editable)
        Description NVARCHAR(300) NULL,       -- page description (editable)
        Icon        NVARCHAR(30)  NULL,
        GroupName   NVARCHAR(50)  NOT NULL,   -- sidebar group
        SortOrder   INT           NOT NULL CONSTRAINT DF_Menus_SortOrder DEFAULT (0),
        IsMenu      BIT           NOT NULL CONSTRAINT DF_Menus_IsMenu    DEFAULT (1),  -- 1 = shown in sidebar and in Role Access; 0 = sub page / always allowed
        IsActive    BIT           NOT NULL CONSTRAINT DF_Menus_IsActive  DEFAULT (1),
        CreatedAt   DATETIME2(7)  NOT NULL CONSTRAINT DF_Menus_CreatedAt DEFAULT (SYSUTCDATETIME()),
        UpdatedAt   DATETIME2(7)  NULL,
        [RowVersion] ROWVERSION   NOT NULL,
        CONSTRAINT PK_Menus PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT UQ_Menus_Path UNIQUE (Path)
    );
END
GO

INSERT INTO dbo.Menus (Path, Title, Description, Icon, GroupName, SortOrder, IsMenu)
SELECT v.Path, v.Title, v.Description, v.Icon, v.GroupName, v.SortOrder, v.IsMenu
FROM (VALUES
 (N'dashboard',                       N'Dashboard',             N'Stock and activity summary: low-stock items and today''s incoming and outgoing documents.', N'dashboard', N'General', 0, 0),

 (N'master/employee',                 N'Employee',              N'Manage the company''s employees and their login accounts.', N'employee',  N'Master Data', 110, 1),
 (N'master/product',                  N'Product',               N'Manage the items whose stock is tracked: code, category, unit, minimum stock and picture.', N'inventory', N'Master Data', 120, 1),
 (N'master/supplier',                 N'Supplier',              N'Manage suppliers: contact, address and active status.', N'truck', N'Master Data', 130, 1),
 (N'master/gudang',                   N'Warehouse',             N'Manage storage locations.', N'warehouse', N'Master Data', 140, 1),
 (N'master/productcategory',          N'Product Category',      N'Group items into categories.', N'category', N'Master Data', 150, 1),
 (N'master/applicationparameter',     N'Application Parameter', N'Set application parameter values (application settings).', N'settings', N'Master Data', 160, 1),

 (N'transaksi/po',                    N'Purchase Order',        N'Create and track purchase orders to suppliers and their status.', N'po', N'Transactions', 210, 1),
 (N'transaksi/penerimaan',            N'Goods Receipt',         N'Record incoming goods against a PO; stock increases automatically.', N'inbox', N'Transactions', 220, 1),
 (N'transaksi/pengeluaran',           N'Goods Issue',           N'Record outgoing goods; the system rejects quantities above available stock.', N'outbox', N'Transactions', 230, 1),
 (N'transaksi/opname',                N'Stock Opname',          N'Compare physical stock with system stock and request adjustments.', N'opname', N'Transactions', 240, 1),

 (N'laporan/stok',                    N'Current Stock',         N'Stock position per item and warehouse with minimum stock status.', N'chart', N'Reports', 310, 1),
 (N'laporan/kartu-stok',              N'Stock Card',            N'Movement history per item: in, out and balance.', N'book', N'Reports', 320, 1),
 (N'laporan/pergerakan',              N'Stock Movement',        N'Summary of opening balance, in, out and closing balance per period.', N'swap', N'Reports', 330, 1),

 (N'admin/role',                      N'Role',                  N'The roles that exist in this application.', N'users', N'Administration', 410, 1),
 (N'admin/menu',                      N'Menu',                  N'The pages of this application. Only the page name and description can be changed.', N'settings', N'Administration', 440, 1),
 (N'audit-trail/activity-log',             N'Activity Log',          N'History of user actions: who changed what and when.', N'history', N'Audit Trail', 510, 1),
 (N'audit-trail/login-log',                 N'Login Log',             N'History of successful and failed logins with IP addresses.', N'key', N'Audit Trail', 520, 1),
 (N'audit-trail/error-log',                 N'Error Log',             N'Application error records for monitoring and fixes.', N'bug', N'Audit Trail', 530, 1),
 (N'audit-trail/email-log',                 N'Email Log',             N'Emails sent by the system, with the result and the error if sending failed.', N'mail', N'Audit Trail', 540, 1)
) AS v (Path, Title, Description, Icon, GroupName, SortOrder, IsMenu)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus m WHERE m.Path = v.Path);
GO

-- Add/edit pages are not menus: their header comes from the parent page (see ApiPageInfoService).
DELETE FROM dbo.Menus WHERE Path LIKE N'%/add' OR Path LIKE N'%/edit';
GO

PRINT N'Menus ready.';
GO

/* ----- 18. Role User (one role per employee) ----- */
/* Role User: which role each employee has (ONE role per employee).
   - creates dbo.RoleUsers and copies the current Employees.Role values into it
   - removes Employees.Role and application parameter ROLE (replaced by the Role and Role User pages)
   - adds the Role User page to Menus
   Requires script 16 (Roles). Safe to run more than once. */

IF OBJECT_ID('dbo.RoleUsers', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.RoleUsers (
        Id          INT IDENTITY(1,1) NOT NULL,
        RoleId      INT           NOT NULL,
        EmployeeId  INT           NOT NULL,
        IsActive    BIT           NOT NULL CONSTRAINT DF_RoleUsers_IsActive  DEFAULT (1),
        CreatedAt   DATETIME2(7)  NOT NULL CONSTRAINT DF_RoleUsers_CreatedAt DEFAULT (SYSUTCDATETIME()),
        UpdatedAt   DATETIME2(7)  NULL,
        [RowVersion] ROWVERSION   NOT NULL,
        CONSTRAINT PK_RoleUsers PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT UQ_RoleUsers_EmployeeId UNIQUE (EmployeeId),      -- one role per employee
        CONSTRAINT FK_RoleUsers_Roles     FOREIGN KEY (RoleId)     REFERENCES dbo.Roles (Id),
        CONSTRAINT FK_RoleUsers_Employees FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees (Id)
    );
    CREATE INDEX IX_RoleUsers_RoleId ON dbo.RoleUsers (RoleId);
END
GO

IF COL_LENGTH('dbo.Employees', 'Role') IS NOT NULL
BEGIN
    -- roles employees already have but that are missing in Roles
    EXEC (N'
        INSERT INTO dbo.Roles (Name)
        SELECT DISTINCT LTRIM(RTRIM(e.Role)) FROM dbo.Employees e
        WHERE LTRIM(RTRIM(e.Role)) <> N'''' AND NOT EXISTS (SELECT 1 FROM dbo.Roles r WHERE r.Name = LTRIM(RTRIM(e.Role)));

        INSERT INTO dbo.RoleUsers (RoleId, EmployeeId)
        SELECT r.Id, e.Id FROM dbo.Employees e
        JOIN dbo.Roles r ON r.Name = LTRIM(RTRIM(e.Role))
        WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleUsers x WHERE x.EmployeeId = e.Id);');

    IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = N'DF_Employees_Role')
        EXEC (N'ALTER TABLE dbo.Employees DROP CONSTRAINT DF_Employees_Role;');
    EXEC (N'ALTER TABLE dbo.Employees DROP COLUMN Role;');
END
GO

DELETE v FROM dbo.AppParameterValues v JOIN dbo.AppParameters p ON p.Id = v.ParameterId WHERE p.Code = N'ROLE';
DELETE FROM dbo.AppParameters WHERE Code = N'ROLE';
GO

IF OBJECT_ID('dbo.Menus', 'U') IS NOT NULL
    INSERT INTO dbo.Menus (Path, Title, Description, Icon, GroupName, SortOrder, IsMenu)
    SELECT N'admin/role-user', N'Role User', N'Which users have each role. A user has exactly one role.', N'employee', N'Administration', 420, 1
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Path = N'admin/role-user');
GO

/* ----- seed roles of the sample employees ----- */
INSERT INTO dbo.RoleUsers (RoleId, EmployeeId)
SELECT r.Id, e.Id
FROM (VALUES (N'EMP-001', N'Administrator'), (N'EMP-002', N'Staf Gudang'),
             (N'EMP-003', N'Pembelian'),     (N'EMP-004', N'Admin Gudang')) AS v (Nik, RoleName)
JOIN dbo.Employees e ON e.Nik = v.Nik
JOIN dbo.Roles r ON r.Name = v.RoleName
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleUsers x WHERE x.EmployeeId = e.Id);
GO

/* ----- 19. Role Menu (menus per role + default access) ----- */
/* Role Menu: which menus each role can access.
   - dbo.RoleMenus (RoleId, MenuId). Administrator always has access to everything; it is not stored.
   - default access for the seeded roles (editable on the Role Menu page), only while no access exists yet
   - adds the Role Menu page to Menus
   Requires scripts 16, 17 and 18. Safe to run more than once. */

IF OBJECT_ID('dbo.RoleMenus', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.RoleMenus (
        RoleId INT NOT NULL,
        MenuId INT NOT NULL,
        CONSTRAINT PK_RoleMenus PRIMARY KEY CLUSTERED (RoleId, MenuId),
        CONSTRAINT FK_RoleMenus_Roles FOREIGN KEY (RoleId) REFERENCES dbo.Roles (Id),
        CONSTRAINT FK_RoleMenus_Menus FOREIGN KEY (MenuId) REFERENCES dbo.Menus (Id)
    );
    CREATE INDEX IX_RoleMenus_MenuId ON dbo.RoleMenus (MenuId);
END
GO

-- if an earlier version of this script already added the page as admin/role-access, rename it
UPDATE dbo.Menus SET Path = N'admin/role-menu', Title = N'Role Menu' WHERE Path = N'admin/role-access'
  AND NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Path = N'admin/role-menu');
GO

INSERT INTO dbo.Menus (Path, Title, Description, Icon, GroupName, SortOrder, IsMenu)
SELECT N'admin/role-menu', N'Role Menu', N'Which menus each role can access.', N'key', N'Administration', 430, 1
WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Path = N'admin/role-menu');
GO

IF NOT EXISTS (SELECT 1 FROM dbo.RoleMenus)
BEGIN
    INSERT INTO dbo.RoleMenus (RoleId, MenuId)
    SELECT r.Id, m.Id FROM dbo.Roles r
    JOIN dbo.Menus m ON m.IsMenu = 1 AND m.Path NOT LIKE N'admin/%'
    WHERE r.Name = N'Admin Gudang';

    INSERT INTO dbo.RoleMenus (RoleId, MenuId)
    SELECT r.Id, m.Id FROM dbo.Roles r
    JOIN dbo.Menus m ON m.Path IN (N'master/product', N'master/productcategory', N'master/gudang',
                                   N'transaksi/penerimaan', N'transaksi/pengeluaran', N'transaksi/opname',
                                   N'laporan/stok', N'laporan/kartu-stok', N'laporan/pergerakan')
    WHERE r.Name = N'Staf Gudang';

    INSERT INTO dbo.RoleMenus (RoleId, MenuId)
    SELECT r.Id, m.Id FROM dbo.Roles r
    JOIN dbo.Menus m ON m.Path IN (N'master/product', N'master/supplier', N'transaksi/po',
                                   N'laporan/stok', N'laporan/kartu-stok', N'laporan/pergerakan')
    WHERE r.Name = N'Pembelian';

    INSERT INTO dbo.RoleMenus (RoleId, MenuId)
    SELECT r.Id, m.Id FROM dbo.Roles r
    JOIN dbo.Menus m ON m.Path LIKE N'laporan/%'
    WHERE r.Name = N'Owner';
END
GO

/* ============================================================================
   13. GENERATOR KODE (dipanggil manual, mis. EXEC dbo.usp_GenerateController 'Warehouses')
   ============================================================================ */

CREATE OR ALTER PROCEDURE dbo.usp_GenerateController
    @TableName  SYSNAME,
    @EntityName SYSNAME = NULL,
    @WithDto    BIT = 0
AS
BEGIN
    SET NOCOUNT ON;

    /* ---------- 1. cari tabel (nama persis, atau + s / es / ies) ---------- */
    DECLARE @table SYSNAME;

    SELECT TOP (1) @table = t.name
    FROM (VALUES (@TableName),
                 (CONCAT(@TableName, N's')),
                 (CONCAT(@TableName, N'es')),
                 (CASE WHEN @TableName LIKE N'%y' THEN CONCAT(LEFT(@TableName, LEN(@TableName) - 1), N'ies') END)
         ) AS c (n)
    JOIN sys.tables t ON t.name = c.n AND t.schema_id = SCHEMA_ID(N'dbo')
    ORDER BY CASE WHEN t.name = @TableName THEN 0 ELSE 1 END;

    IF @table IS NULL
        THROW 50001, N'Tabel tidak ditemukan di skema dbo. Periksa nama tabel.', 1;

    DECLARE @oid INT = OBJECT_ID(N'dbo.' + QUOTENAME(@table));

    /* ---------- 2. nama entity (tunggal) dan route ---------- */
    IF NULLIF(@EntityName, N'') IS NULL
        SET @EntityName = CASE
            WHEN @table LIKE N'%ies'                            THEN LEFT(@table, LEN(@table) - 3) + N'y'
            WHEN @table LIKE N'%sses'                           THEN LEFT(@table, LEN(@table) - 2)
            WHEN @table LIKE N'%s' AND @table NOT LIKE N'%ss'   THEN LEFT(@table, LEN(@table) - 1)
            ELSE @table END;

    -- PurchaseOrders -> purchase-orders
    DECLARE @route NVARCHAR(200) = N'', @i INT = 1, @ch NCHAR(1);
    WHILE @i <= LEN(@table)
    BEGIN
        SET @ch = SUBSTRING(@table, @i, 1);
        IF @i > 1 AND @ch COLLATE Latin1_General_BIN LIKE N'[A-Z]'
            SET @route += N'-';
        SET @route += LOWER(@ch);
        SET @i += 1;
    END

    /* ---------- 3. kolom tabel ---------- */
    DECLARE @cols TABLE (
        ColumnId   INT,
        Name       SYSNAME,
        CsBase     NVARCHAR(30),     -- tipe C# tanpa tanda ?
        Cs         NVARCHAR(30),     -- tipe C# lengkap
        Kind       NVARCHAR(10),     -- string / bool / number / date / other
        IsNullable BIT,
        IsIdentity BIT,
        IsPk       BIT,
        HasDefault BIT,
        MaxChars   INT,
        IsDto      BIT);

    INSERT INTO @cols (ColumnId, Name, CsBase, Cs, Kind, IsNullable, IsIdentity, IsPk, HasDefault, MaxChars, IsDto)
    SELECT c.column_id, c.name, x.CsBase,
           x.CsBase + CASE WHEN c.is_nullable = 1 AND x.CsBase <> N'object' THEN N'?' ELSE N'' END,
           x.Kind, c.is_nullable, c.is_identity,
           CASE WHEN pk.column_id IS NOT NULL THEN 1 ELSE 0 END,
           CASE WHEN c.default_object_id <> 0 THEN 1 ELSE 0 END,
           CASE WHEN x.Kind <> N'string' OR c.max_length = -1 THEN NULL
                WHEN t.name IN (N'nvarchar', N'nchar') THEN c.max_length / 2
                ELSE c.max_length END,
           CASE WHEN c.is_computed = 1 OR x.CsBase = N'object'
                  OR c.name IN (N'CreatedAt', N'UpdatedAt', N'CreatedBy', N'UpdatedBy', N'RowVersion') THEN 0 ELSE 1 END
    FROM sys.columns c
    JOIN sys.types t ON t.user_type_id = c.user_type_id
    CROSS APPLY (SELECT
        CASE t.name
            WHEN N'int' THEN N'int'        WHEN N'bigint' THEN N'long'    WHEN N'smallint' THEN N'short'
            WHEN N'tinyint' THEN N'byte'   WHEN N'bit' THEN N'bool'
            WHEN N'decimal' THEN N'decimal' WHEN N'numeric' THEN N'decimal'
            WHEN N'money' THEN N'decimal'   WHEN N'smallmoney' THEN N'decimal'
            WHEN N'float' THEN N'double'    WHEN N'real' THEN N'float'
            WHEN N'date' THEN N'DateTime'   WHEN N'datetime' THEN N'DateTime'
            WHEN N'datetime2' THEN N'DateTime' WHEN N'smalldatetime' THEN N'DateTime'
            WHEN N'uniqueidentifier' THEN N'Guid'
            WHEN N'nvarchar' THEN N'string' WHEN N'varchar' THEN N'string'
            WHEN N'nchar' THEN N'string'    WHEN N'char' THEN N'string'
            WHEN N'ntext' THEN N'string'    WHEN N'text' THEN N'string'
            ELSE N'object' END AS CsBase,
        CASE
            WHEN t.name IN (N'nvarchar', N'varchar', N'nchar', N'char', N'ntext', N'text') THEN N'string'
            WHEN t.name = N'bit' THEN N'bool'
            WHEN t.name IN (N'int', N'bigint', N'smallint', N'tinyint', N'decimal', N'numeric', N'money', N'smallmoney', N'float', N'real') THEN N'number'
            WHEN t.name IN (N'date', N'datetime', N'datetime2', N'smalldatetime') THEN N'date'
            ELSE N'other' END AS Kind) x
    LEFT JOIN (SELECT ic.column_id
               FROM sys.indexes i
               JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
               WHERE i.object_id = @oid AND i.is_primary_key = 1) pk ON pk.column_id = c.column_id
    WHERE c.object_id = @oid;

    IF (SELECT COUNT(*) FROM @cols WHERE IsPk = 1) <> 1
        THROW 50001, N'Tabel harus punya tepat satu kolom primary key (primary key gabungan belum didukung).', 1;

    DECLARE @pk SYSNAME, @pkCs NVARCHAR(30);
    SELECT @pk = Name, @pkCs = CsBase FROM @cols WHERE IsPk = 1;

    DECLARE @routeCon NVARCHAR(20) = CASE @pkCs
        WHEN N'int' THEN N'{id:int}' WHEN N'long' THEN N'{id:long}' WHEN N'Guid' THEN N'{id:guid}'
        ELSE N'{id}' END;

    DECLARE @orderCol SYSNAME = CASE
        WHEN EXISTS (SELECT 1 FROM @cols WHERE Name = N'Code' AND IsDto = 1) THEN N'Code'
        WHEN EXISTS (SELECT 1 FROM @cols WHERE Name = N'Name' AND IsDto = 1) THEN N'Name'
        ELSE @pk END;

    DECLARE @orderBy NVARCHAR(200) = CASE WHEN @orderCol = @pk
        THEN N'.OrderBy(e => e.' + @pk + N')'
        ELSE N'.OrderBy(e => e.' + @orderCol + N').ThenBy(e => e.' + @pk + N')' END;

    DECLARE @softDelete BIT = CASE WHEN EXISTS (SELECT 1 FROM @cols WHERE Name = N'IsActive' AND Kind = N'bool') THEN 1 ELSE 0 END;

    /* ---------- 4. potongan kode yang berulang per kolom ---------- */
    -- pemisah antar baris (STRING_AGG hanya menerima literal atau variabel)
    DECLARE @sep16 NVARCHAR(40) = NCHAR(10) + REPLICATE(N' ', 16),
            @sep12 NVARCHAR(40) = NCHAR(10) + REPLICATE(N' ', 12),
            @sepBlank NVARCHAR(10) = NCHAR(10) + NCHAR(10);

    DECLARE @filters NVARCHAR(MAX), @dtoInit NVARCHAR(MAX), @createInit NVARCHAR(MAX),
            @updateAssign NVARCHAR(MAX), @dtoProps NVARCHAR(MAX);

    SELECT @filters = STRING_AGG(CAST(
        CASE
            WHEN IsPk = 1 THEN NULL
            WHEN Kind = N'string'                      THEN N'["' + LOWER(LEFT(Name, 1)) + SUBSTRING(Name, 2, 200) + N'"] = FilterFields.Text<'   + @EntityName + N'>(x => x.' + Name + N'),'
            WHEN Kind = N'bool' AND IsNullable = 0    THEN N'["' + LOWER(LEFT(Name, 1)) + SUBSTRING(Name, 2, 200) + N'"] = FilterFields.Bool<'   + @EntityName + N'>(x => x.' + Name + N'),'
            WHEN Kind = N'number' AND IsNullable = 0   THEN N'["' + LOWER(LEFT(Name, 1)) + SUBSTRING(Name, 2, 200) + N'"] = FilterFields.Number<' + @EntityName + N', ' + CsBase + N'>(x => x.' + Name + N'),'
            WHEN Kind = N'date' AND IsNullable = 0     THEN N'["' + LOWER(LEFT(Name, 1)) + SUBSTRING(Name, 2, 200) + N'"] = FilterFields.Date<'   + @EntityName + N'>(x => x.' + Name + N'),'
            ELSE NULL END AS NVARCHAR(MAX)), @sep16) WITHIN GROUP (ORDER BY ColumnId)
    FROM @cols WHERE IsDto = 1;

    SELECT @dtoInit = STRING_AGG(CAST(Name + N' = e.' + Name + N',' AS NVARCHAR(MAX)), @sep12)
                      WITHIN GROUP (ORDER BY ColumnId)
    FROM @cols WHERE IsDto = 1;

    SELECT @createInit = STRING_AGG(CAST(Name + N' = dto.' + Name + N',' AS NVARCHAR(MAX)), @sep16)
                         WITHIN GROUP (ORDER BY ColumnId)
    FROM @cols WHERE IsDto = 1 AND IsIdentity = 0;

    SELECT @updateAssign = STRING_AGG(CAST(N'entity.' + Name + N' = dto.' + Name + N';' AS NVARCHAR(MAX)), @sep12)
                           WITHIN GROUP (ORDER BY ColumnId)
    FROM @cols WHERE IsDto = 1 AND IsPk = 0;

    SELECT @dtoProps = STRING_AGG(CAST(CONCAT(
            CASE WHEN Kind = N'string' AND IsNullable = 0 AND HasDefault = 0 AND IsPk = 0
                 THEN N'        [Required]' + NCHAR(10) END,
            CASE WHEN MaxChars IS NOT NULL
                 THEN N'        [StringLength(' + CAST(MaxChars AS NVARCHAR(10)) + N')]' + NCHAR(10) END,
            N'        public ', Cs, N' ', Name, N' { get; set; }',
            CASE WHEN Kind = N'string' AND IsNullable = 0 THEN N' = "";'
                 WHEN Name = N'IsActive' AND Kind = N'bool' THEN N' = true;' END
        ) AS NVARCHAR(MAX)), @sepBlank) WITHIN GROUP (ORDER BY ColumnId)
    FROM @cols WHERE IsDto = 1;

    SET @filters      = COALESCE(@filters,      N'// (tidak ada kolom yang bisa difilter)');
    SET @dtoInit      = COALESCE(@dtoInit,      N'');
    SET @createInit   = COALESCE(@createInit,   N'');
    SET @updateAssign = COALESCE(@updateAssign, N'');
    SET @dtoProps     = COALESCE(@dtoProps,     N'');

    DECLARE @deleteBody NVARCHAR(MAX) = CASE WHEN @softDelete = 1
        THEN N'            // Dinonaktifkan, bukan dihapus, supaya riwayat transaksi tetap utuh.
            entity.IsActive = false;
            await db.SaveChangesAsync();
            return NoContent();'
        ELSE N'            db.' + @table + N'.Remove(entity);
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Data tidak bisa dihapus karena masih dipakai." });
            }
            return NoContent();' END;

    /* ---------- 5. template controller ---------- */
    DECLARE @tpl NVARCHAR(MAX) = N'using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockApp.Api.Querying;
using StockApp.Data;
using StockApp.Data.Entities;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using System.Linq.Expressions;

namespace StockApp.Api.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/@ROUTE@")]
    public class @T@Controller(AppDbContext db) : ControllerBase
    {
        // Kolom yang boleh difilter dari halaman (nama kolom = Field di FilterCriterion).
        private static readonly Dictionary<string, FilterField<@E@>> FilterColumns =
            new(StringComparer.OrdinalIgnoreCase)
            {
                @FILTERS@
            };

        private static readonly Expression<Func<@E@, @E@Dto>> ToDto = e => new @E@Dto
        {
            @DTOINIT@
        };
';

    SET @tpl += N'
        /// <summary>Semua data tanpa filter (untuk pilihan dropdown di halaman lain).</summary>
        [HttpGet]
        public async Task<List<@E@Dto>> GetAll() =>
            await db.@T@
                .AsNoTracking()
                @ORDERBY@
                .Select(ToDto)
                .ToListAsync();

        /// <summary>Daftar dengan filter per kolom dan paging, diproses di SQL.</summary>
        [HttpPost("search")]
        public async Task<ActionResult<PagedResult<@E@Dto>>> Search(PagedRequest request)
        {
            var page = Math.Max(request.Page, 1);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);

            IQueryable<@E@> query = db.@T@.AsNoTracking();
            try
            {
                query = query.ApplyFilters(request.Filters, FilterColumns);
            }
            catch (FilterException ex)
            {
                return BadRequest(new { message = ex.Message });
            }

            var total = await query.CountAsync();

            var items = await query
                @ORDERBY@
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(ToDto)
                .ToListAsync();

            return new PagedResult<@E@Dto> { Items = items, TotalCount = total };
        }

        [HttpGet("@RCON@")]
        public async Task<ActionResult<@E@Dto>> GetById(@PKCS@ id)
        {
            var dto = await db.@T@
                .AsNoTracking()
                .Where(e => e.@PK@ == id)
                .Select(ToDto)
                .FirstOrDefaultAsync();

            if (dto is null) return NotFound();
            return dto;
        }
';

    SET @tpl += N'
        [HttpPost]
        public async Task<ActionResult<@E@Dto>> Create(@E@Dto dto)
        {
            var entity = new @E@
            {
                @CREATEINIT@
            };
            db.@T@.Add(entity);

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Data tidak bisa disimpan. Pastikan kode atau nama belum dipakai." });
            }

            dto.@PK@ = entity.@PK@;
            return CreatedAtAction(nameof(GetById), new { id = entity.@PK@ }, dto);
        }

        [HttpPut("@RCON@")]
        public async Task<IActionResult> Update(@PKCS@ id, @E@Dto dto)
        {
            var entity = await db.@T@.FirstOrDefaultAsync(e => e.@PK@ == id);
            if (entity is null) return NotFound();

            @UPDATEASSIGN@

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Data tidak bisa disimpan. Pastikan kode atau nama belum dipakai." });
            }

            return NoContent();
        }

        [HttpDelete("@RCON@")]
        public async Task<IActionResult> Delete(@PKCS@ id)
        {
            var entity = await db.@T@.FirstOrDefaultAsync(e => e.@PK@ == id);
            if (entity is null) return NotFound();

@DELETE@
        }
    }
}';

    SET @tpl = REPLACE(@tpl, N'@FILTERS@',      @filters);
    SET @tpl = REPLACE(@tpl, N'@DTOINIT@',      @dtoInit);
    SET @tpl = REPLACE(@tpl, N'@CREATEINIT@',   @createInit);
    SET @tpl = REPLACE(@tpl, N'@UPDATEASSIGN@', @updateAssign);
    SET @tpl = REPLACE(@tpl, N'@DELETE@',       @deleteBody);
    SET @tpl = REPLACE(@tpl, N'@ORDERBY@',      @orderBy);
    SET @tpl = REPLACE(@tpl, N'@RCON@',         @routeCon);
    SET @tpl = REPLACE(@tpl, N'@PKCS@',         @pkCs);
    SET @tpl = REPLACE(@tpl, N'@PK@',           @pk);
    SET @tpl = REPLACE(@tpl, N'@ROUTE@',        @route);
    SET @tpl = REPLACE(@tpl, N'@T@',            @table);
    SET @tpl = REPLACE(@tpl, N'@E@',            @EntityName);

    /* ---------- 6. DTO (opsional) ---------- */
    DECLARE @code NVARCHAR(MAX) = N'';

    IF @WithDto = 1
    BEGIN
        SET @code = N'// ===== StockApp.Shared/Dtos/' + @EntityName + N'Dto.cs =====
using System.ComponentModel.DataAnnotations;

namespace StockApp.Shared.Dtos
{
    public class ' + @EntityName + N'Dto
    {
' + @dtoProps + N'
    }
}

// ===== StockApp.Api/Controllers/' + @table + N'Controller.cs =====
';
    END

    SET @code = REPLACE(@code + @tpl, NCHAR(13), N'');

    /* ---------- 7. keluarkan per baris ---------- */
    DECLARE @out TABLE (Seq INT IDENTITY(1, 1), Line NVARCHAR(MAX));
    DECLARE @len INT = LEN(@code + N'x') - 1, @pos INT = 1, @next INT;

    WHILE @pos <= @len
    BEGIN
        SET @next = CHARINDEX(NCHAR(10), @code, @pos);
        IF @next = 0 SET @next = @len + 1;
        INSERT INTO @out (Line) VALUES (SUBSTRING(@code, @pos, @next - @pos));
        SET @pos = @next + 1;
    END

    SELECT Line FROM @out ORDER BY Seq;
END
GO

-- Contoh:
-- EXEC dbo.usp_GenerateController @TableName = 'Warehouses';
-- EXEC dbo.usp_GenerateController @TableName = 'Suppliers', @WithDto = 1;

CREATE OR ALTER PROCEDURE dbo.usp_GenerateService
    @TableName  SYSNAME,
    @EntityName SYSNAME = NULL
AS
BEGIN
    SET NOCOUNT ON;

    /* ---------- 1. cari tabel (nama persis, atau + s / es / ies) ---------- */
    DECLARE @table SYSNAME;

    SELECT TOP (1) @table = t.name
    FROM (VALUES (@TableName),
                 (CONCAT(@TableName, N's')),
                 (CONCAT(@TableName, N'es')),
                 (CASE WHEN @TableName LIKE N'%y' THEN CONCAT(LEFT(@TableName, LEN(@TableName) - 1), N'ies') END)
         ) AS c (n)
    JOIN sys.tables t ON t.name = c.n AND t.schema_id = SCHEMA_ID(N'dbo')
    ORDER BY CASE WHEN t.name = @TableName THEN 0 ELSE 1 END;

    IF @table IS NULL
        THROW 50001, N'Tabel tidak ditemukan di skema dbo. Periksa nama tabel.', 1;

    DECLARE @oid INT = OBJECT_ID(N'dbo.' + QUOTENAME(@table));

    /* ---------- 2. nama entity (tunggal) dan route ---------- */
    IF NULLIF(@EntityName, N'') IS NULL
        SET @EntityName = CASE
            WHEN @table LIKE N'%ies'                            THEN LEFT(@table, LEN(@table) - 3) + N'y'
            WHEN @table LIKE N'%sses'                           THEN LEFT(@table, LEN(@table) - 2)
            WHEN @table LIKE N'%s' AND @table NOT LIKE N'%ss'   THEN LEFT(@table, LEN(@table) - 1)
            ELSE @table END;

    -- PurchaseOrders -> purchase-orders (sama dengan usp_GenerateController)
    DECLARE @route NVARCHAR(200) = N'', @i INT = 1, @ch NCHAR(1);
    WHILE @i <= LEN(@table)
    BEGIN
        SET @ch = SUBSTRING(@table, @i, 1);
        IF @i > 1 AND @ch COLLATE Latin1_General_BIN LIKE N'[A-Z]'
            SET @route += N'-';
        SET @route += LOWER(@ch);
        SET @i += 1;
    END

    /* ---------- 3. tipe primary key ---------- */
    DECLARE @pkCount INT, @pkCs NVARCHAR(30);

    SELECT @pkCount = COUNT(*),
           @pkCs = MAX(CASE t.name
                WHEN N'int' THEN N'int'  WHEN N'bigint' THEN N'long'  WHEN N'smallint' THEN N'short'
                WHEN N'tinyint' THEN N'byte'  WHEN N'uniqueidentifier' THEN N'Guid'
                WHEN N'nvarchar' THEN N'string'  WHEN N'varchar' THEN N'string'
                WHEN N'nchar' THEN N'string'  WHEN N'char' THEN N'string'
                ELSE N'int' END)
    FROM sys.indexes i
    JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
    JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
    JOIN sys.types t ON t.user_type_id = c.user_type_id
    WHERE i.object_id = @oid AND i.is_primary_key = 1;

    IF @pkCount <> 1
        THROW 50001, N'Tabel harus punya tepat satu kolom primary key (primary key gabungan belum didukung).', 1;

    /* ---------- 4. template ---------- */
    DECLARE @tpl NVARCHAR(MAX) = N'// ===== StockApp.Web/Services/MasterData/Service/@E@Service.cs =====
using System.Net;
using System.Net.Http.Json;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Services.MasterData.Interface;

namespace StockApp.Web.Services.MasterData.Service
{
    public class @E@Service(HttpClient http) : I@E@Service
    {
        private const string Url = "api/@ROUTE@";

        public async Task<List<@E@Dto>> GetAllAsync() =>
            await http.GetFromJsonAsync<List<@E@Dto>>(Url) ?? [];

        public async Task<PagedResult<@E@Dto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
        {
            var response = await http.PostAsJsonAsync($"{Url}/search", request, ct);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<PagedResult<@E@Dto>>(ct) ?? new();
        }
';

    SET @tpl += N'
        public async Task<@E@Dto?> GetByIdAsync(@PKCS@ id)
        {
            var response = await http.GetAsync($"{Url}/{id}");
            if (response.StatusCode == HttpStatusCode.NotFound) return null;

            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<@E@Dto>();
        }

        public async Task<@E@Dto> CreateAsync(@E@Dto dto)
        {
            var response = await http.PostAsJsonAsync(Url, dto);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<@E@Dto>() ?? dto;
        }

        public async Task UpdateAsync(@PKCS@ id, @E@Dto dto)
        {
            var response = await http.PutAsJsonAsync($"{Url}/{id}", dto);
            await EnsureSuccessAsync(response);
        }

        public async Task DeleteAsync(@PKCS@ id)
        {
            var response = await http.DeleteAsync($"{Url}/{id}");
            await EnsureSuccessAsync(response);
        }

        // Kesalahan dari API (mis. 409 kode sudah dipakai) dilempar sebagai pesan yang siap ditampilkan.
        private static async Task EnsureSuccessAsync(HttpResponseMessage response)
        {
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(await ApiError.ReadAsync(response));
        }
    }
}

// ===== Daftarkan di StockApp.Web/Program.cs =====
// builder.Services.AddScoped<I@E@Service, @E@Service>();';

    SET @tpl = REPLACE(@tpl, N'@PKCS@',  @pkCs);
    SET @tpl = REPLACE(@tpl, N'@ROUTE@', @route);
    SET @tpl = REPLACE(@tpl, N'@E@',     @EntityName);

    DECLARE @code NVARCHAR(MAX) = REPLACE(@tpl, NCHAR(13), N'');

    /* ---------- 5. keluarkan per baris ---------- */
    DECLARE @out TABLE (Seq INT IDENTITY(1, 1), Line NVARCHAR(MAX));
    DECLARE @len INT = LEN(@code + N'x') - 1, @pos INT = 1, @next INT;

    WHILE @pos <= @len
    BEGIN
        SET @next = CHARINDEX(NCHAR(10), @code, @pos);
        IF @next = 0 SET @next = @len + 1;
        INSERT INTO @out (Line) VALUES (SUBSTRING(@code, @pos, @next - @pos));
        SET @pos = @next + 1;
    END

    SELECT Line FROM @out ORDER BY Seq;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GenerateServiceInterface
    @TableName  SYSNAME,
    @EntityName SYSNAME = NULL
AS
BEGIN
    SET NOCOUNT ON;

    /* ---------- 1. cari tabel (nama persis, atau + s / es / ies) ---------- */
    DECLARE @table SYSNAME;

    SELECT TOP (1) @table = t.name
    FROM (VALUES (@TableName),
                 (CONCAT(@TableName, N's')),
                 (CONCAT(@TableName, N'es')),
                 (CASE WHEN @TableName LIKE N'%y' THEN CONCAT(LEFT(@TableName, LEN(@TableName) - 1), N'ies') END)
         ) AS c (n)
    JOIN sys.tables t ON t.name = c.n AND t.schema_id = SCHEMA_ID(N'dbo')
    ORDER BY CASE WHEN t.name = @TableName THEN 0 ELSE 1 END;

    IF @table IS NULL
        THROW 50001, N'Tabel tidak ditemukan di skema dbo. Periksa nama tabel.', 1;

    DECLARE @oid INT = OBJECT_ID(N'dbo.' + QUOTENAME(@table));

    /* ---------- 2. nama entity (tunggal) ---------- */
    IF NULLIF(@EntityName, N'') IS NULL
        SET @EntityName = CASE
            WHEN @table LIKE N'%ies'                            THEN LEFT(@table, LEN(@table) - 3) + N'y'
            WHEN @table LIKE N'%sses'                           THEN LEFT(@table, LEN(@table) - 2)
            WHEN @table LIKE N'%s' AND @table NOT LIKE N'%ss'   THEN LEFT(@table, LEN(@table) - 1)
            ELSE @table END;

    /* ---------- 3. tipe primary key ---------- */
    DECLARE @pkCount INT, @pkCs NVARCHAR(30);

    SELECT @pkCount = COUNT(*),
           @pkCs = MAX(CASE t.name
                WHEN N'int' THEN N'int'  WHEN N'bigint' THEN N'long'  WHEN N'smallint' THEN N'short'
                WHEN N'tinyint' THEN N'byte'  WHEN N'uniqueidentifier' THEN N'Guid'
                WHEN N'nvarchar' THEN N'string'  WHEN N'varchar' THEN N'string'
                WHEN N'nchar' THEN N'string'  WHEN N'char' THEN N'string'
                ELSE N'int' END)
    FROM sys.indexes i
    JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
    JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
    JOIN sys.types t ON t.user_type_id = c.user_type_id
    WHERE i.object_id = @oid AND i.is_primary_key = 1;

    IF @pkCount <> 1
        THROW 50001, N'Tabel harus punya tepat satu kolom primary key (primary key gabungan belum didukung).', 1;

    /* ---------- 4. template ---------- */
    DECLARE @tpl NVARCHAR(MAX) = N'using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;

namespace StockApp.Web.Services.MasterData.Interface
{
    public interface I@E@Service
    {
        Task<List<@E@Dto>> GetAllAsync();
        Task<PagedResult<@E@Dto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
        Task<@E@Dto?> GetByIdAsync(@PKCS@ id);
        Task<@E@Dto> CreateAsync(@E@Dto dto);
        Task UpdateAsync(@PKCS@ id, @E@Dto dto);
        Task DeleteAsync(@PKCS@ id);
    }
}';

    SET @tpl = REPLACE(@tpl, N'@PKCS@', @pkCs);
    SET @tpl = REPLACE(@tpl, N'@E@',    @EntityName);

    DECLARE @code NVARCHAR(MAX) = REPLACE(@tpl, NCHAR(13), N'');

    /* ---------- 5. keluarkan per baris ---------- */
    DECLARE @out TABLE (Seq INT IDENTITY(1, 1), Line NVARCHAR(MAX));
    DECLARE @len INT = LEN(@code + N'x') - 1, @pos INT = 1, @next INT;

    WHILE @pos <= @len
    BEGIN
        SET @next = CHARINDEX(NCHAR(10), @code, @pos);
        IF @next = 0 SET @next = @len + 1;
        INSERT INTO @out (Line) VALUES (SUBSTRING(@code, @pos, @next - @pos));
        SET @pos = @next + 1;
    END

    SELECT Line FROM @out ORDER BY Seq;
END
GO

PRINT N'Selesai: database StockApp siap. Login: admin / Admin123!';
SET NOEXEC OFF;
GO

-- Cek cepat:
-- SELECT name FROM sys.tables ORDER BY name;
-- SELECT u.UserName, e.Nik, e.Name, e.Email FROM dbo.UserAuth u JOIN dbo.Employees e ON e.Id = u.EmployeeId;