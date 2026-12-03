/* ============================================================================
   StockApp - SKRIP LENGKAP DATABASE (untuk membangun dari nol di komputer lain)

   Isi, berurutan:
     1. Database StockApp
     2. Tabel master, transaksi, stok, log (rancangan database)
     3. Employees, LoginLogs, UserAuth (login buatan sendiri, tanpa ASP.NET Identity)
     4. AppParameters + AppParameterValues (kode singkat, IsEditable, IsAddable)
     5. Data awal: 3 gudang, 4 karyawan, akun admin, 10 parameter
     6. Generator kode: usp_GenerateEntity, usp_GenerateDto, usp_GenerateController, usp_GenerateService, usp_GenerateServiceInterface

   Login pertama:  username  admin   password  Admin123!   (ganti setelah masuk)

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
    Unit        NVARCHAR(20)  NOT NULL,   -- unit code from application parameter UNIT, e.g. PCS
    MinStock    DECIMAL(18,2) NOT NULL CONSTRAINT DF_Items_MinStock DEFAULT (0),
    Description NVARCHAR(500) NULL,
    ImageData        VARBINARY(MAX) NULL,   -- product picture (JPEG or PNG bytes)
    ImageContentType VARCHAR(50)    NULL,   -- image/jpeg or image/png
    ImageFileName    NVARCHAR(200)  NULL,   -- original file name (display only)
    IsActive    BIT           NOT NULL CONSTRAINT DF_Items_IsActive  DEFAULT (1),
    CreatedAt   DATETIME2(7)  NOT NULL CONSTRAINT DF_Items_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt   DATETIME2(7)  NULL,
    [RowVersion] ROWVERSION   NOT NULL,
    CONSTRAINT PK_Items PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_Items_Code UNIQUE (Code),
    CONSTRAINT CK_Items_MinStock CHECK (MinStock >= 0),
    CONSTRAINT CK_Items_Image CHECK ((ImageData IS NULL AND ImageContentType IS NULL)
        OR (ImageData IS NOT NULL AND ImageContentType IN ('image/jpeg', 'image/png'))),
    CONSTRAINT FK_Items_Categories FOREIGN KEY (CategoryId) REFERENCES dbo.Categories (Id)
);
GO
CREATE INDEX IX_Items_CategoryId ON dbo.Items (CategoryId);
GO

/* ============================================================================
   3. TABEL PENDUKUNG
   ============================================================================ */

CREATE TABLE dbo.PageInfos (
    Id          INT IDENTITY(1,1) NOT NULL,
    [Key]       NVARCHAR(100) NOT NULL,   -- sama dengan alamat halaman, mis. master/barang
    Title       NVARCHAR(100) NOT NULL,
    Description NVARCHAR(300) NULL,
    Icon        NVARCHAR(30)  NULL,
    IsActive    BIT           NOT NULL CONSTRAINT DF_PageInfos_IsActive DEFAULT (1),
    CONSTRAINT PK_PageInfos PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_PageInfos_Key UNIQUE ([Key])
);
GO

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
    CONSTRAINT CK_PurchaseOrders_Status CHECK (Status IN (N'Draft', N'Disetujui', N'Diterima sebagian', N'Selesai', N'Dibatalkan')),
    CONSTRAINT FK_PurchaseOrders_Suppliers FOREIGN KEY (SupplierId) REFERENCES dbo.Suppliers (Id)
);
GO
CREATE INDEX IX_PurchaseOrders_SupplierId ON dbo.PurchaseOrders (SupplierId);
CREATE INDEX IX_PurchaseOrders_OrderDate  ON dbo.PurchaseOrders (OrderDate);
GO

CREATE TABLE dbo.PurchaseOrderLines (
    Id              INT IDENTITY(1,1) NOT NULL,
    PurchaseOrderId INT           NOT NULL,
    ItemId          INT           NOT NULL,
    Quantity        DECIMAL(18,2) NOT NULL,
    UnitPrice       DECIMAL(18,2) NOT NULL CONSTRAINT DF_PurchaseOrderLines_UnitPrice DEFAULT (0),
    CONSTRAINT PK_PurchaseOrderLines PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_PurchaseOrderLines_Item UNIQUE (PurchaseOrderId, ItemId),
    CONSTRAINT CK_PurchaseOrderLines_Quantity  CHECK (Quantity > 0),
    CONSTRAINT CK_PurchaseOrderLines_UnitPrice CHECK (UnitPrice >= 0),
    CONSTRAINT FK_PurchaseOrderLines_PurchaseOrders FOREIGN KEY (PurchaseOrderId) REFERENCES dbo.PurchaseOrders (Id) ON DELETE CASCADE,
    CONSTRAINT FK_PurchaseOrderLines_Items          FOREIGN KEY (ItemId)          REFERENCES dbo.Items (Id)
);
GO
CREATE INDEX IX_PurchaseOrderLines_ItemId ON dbo.PurchaseOrderLines (ItemId);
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
    CONSTRAINT CK_ActivityLogs_Action CHECK (Action IN (N'Create', N'Update', N'Delete', N'Post', N'Cancel', N'Approve'))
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
    Role        NVARCHAR(50)  NOT NULL CONSTRAINT DF_Employees_Role      DEFAULT (N''),  -- sementara teks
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
 (N'ROLE',                N'Daftar role',     N'Role bawaan sistem. Dipakai kode untuk otorisasi, tidak boleh diubah dari halaman.'),
 (N'UNIT',                N'Units of measure', N'Unit choices for items, e.g. PCS or KG. Value is the unit code, label is the display name.');
GO

INSERT INTO dbo.AppParameterValues (Code, ParameterId, [Value], Label, SortOrder)
SELECT p.Code + RIGHT('0000' + CAST(ROW_NUMBER() OVER (PARTITION BY p.Id ORDER BY v.SortOrder) AS VARCHAR(4)), 4),
       p.Id, v.[Value], v.Label, v.SortOrder
FROM (VALUES
 (N'PASS',        N'Ganti#123',        NULL,                 1),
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
 (N'ROLE',                N'Administrator',    NULL,                 1),
 (N'ROLE',                N'Admin Gudang',     NULL,                 2),
 (N'ROLE',                N'Staf Gudang',      NULL,                 3),
 (N'ROLE',                N'Pembelian',        NULL,                 4),
 (N'ROLE',                N'Owner',            NULL,                 5),
 (N'UNIT',                N'PCS', N'Pieces', 1),
 (N'UNIT',                N'BOX', N'Box', 2),
 (N'UNIT',                N'PACK', N'Pack', 3),
 (N'UNIT',                N'SET', N'Set', 4),
 (N'UNIT',                N'UNIT', N'Unit', 5),
 (N'UNIT',                N'ROLL', N'Roll', 6),
 (N'UNIT',                N'CARTON', N'Carton', 7),
 (N'UNIT',                N'KG', N'Kilogram', 8),
 (N'UNIT',                N'GRAM', N'Gram', 9),
 (N'UNIT',                N'LITER', N'Liter', 10),
 (N'UNIT',                N'METER', N'Meter', 11)
) AS v (Code, [Value], Label, SortOrder)
JOIN dbo.AppParameters p ON p.Code = v.Code;
GO

-- ROLE: daftar role bawaan sistem, terkunci penuh (tidak bisa diubah, ditambah, atau dihapus dari halaman)
UPDATE dbo.AppParameters SET IsEditable = 0, IsAddable = 0, IsEditableChild = 0 WHERE Code = N'ROLE';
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

INSERT INTO dbo.Employees (Nik, Name, Email, Position, WarehouseId, Role)
SELECT v.Nik, v.Name, v.Email, v.Position, w.Id, v.Role
FROM (VALUES
    (N'EMP-001', N'Ian Keefe',      N'ian@perusahaan.co.id',  N'IT Manager',     N'GU', N'Administrator'),
    (N'EMP-002', N'Budi Santoso',   N'budi@perusahaan.co.id', N'Staf Gudang',    N'GU', N'Staf Gudang'),
    (N'EMP-003', N'Sari Wulandari', N'sari@perusahaan.co.id', N'Staf Pembelian', N'GB', N'Pembelian'),
    (N'EMP-004', N'Andi Pratama',   N'andi@perusahaan.co.id', N'Kepala Gudang',  N'GB', N'Admin Gudang')
) AS v (Nik, Name, Email, Position, WhCode, Role)
LEFT JOIN dbo.Warehouses w ON w.Code = v.WhCode;
GO

-- Akun admin tersambung ke EMP-001. Password: Admin123!
INSERT INTO dbo.UserAuth (EmployeeId, UserName, PasswordHash)
SELECT e.Id, N'admin', N'AQAAAAIAAYagAAAAEFqUG2ZmpeCD/MtKcJgcIIgtwD8SHGHjkkFjyJ6E6anvgHwpCL809o8GIsJrwFWwAQ=='
FROM dbo.Employees e
WHERE e.Nik = N'EMP-001';
GO

/* ============================================================================
   13. CODE GENERATORS (run manually, e.g. EXEC dbo.usp_GenerateController 'Warehouses')
       usp_GenerateEntity            -> StockApp.Data/Entities/<Entity>.cs
       usp_GenerateDto               -> StockApp.Shared/Dtos/<Entity>Dto.cs
       usp_GenerateController        -> StockApp.Api/Controllers/<Table>Controller.cs
       usp_GenerateServiceInterface  -> StockApp.Web/Services/MasterData/Interface/I<Entity>Service.cs
       usp_GenerateService           -> StockApp.Web/Services/MasterData/Service/<Entity>Service.cs
       Endpoints: POST search, GET get-all, GET get-by-id/{id}, POST create, PUT update/{id}, DELETE delete/{id}
   ============================================================================ */

CREATE OR ALTER PROCEDURE dbo.usp_GenerateEntity
    @TableName  SYSNAME,
    @EntityName SYSNAME = NULL
AS
BEGIN
    SET NOCOUNT ON;

    /* ---------- 1. find the table (exact name, or + s / es / ies) ---------- */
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
        THROW 50001, N'Table not found in schema dbo. Check the table name.', 1;

    DECLARE @oid INT = OBJECT_ID(N'dbo.' + QUOTENAME(@table));

    /* ---------- 2. entity name (singular) ---------- */
    IF NULLIF(@EntityName, N'') IS NULL
        SET @EntityName = CASE
            WHEN @table LIKE N'%ies'                            THEN LEFT(@table, LEN(@table) - 3) + N'y'
            WHEN @table LIKE N'%sses'                           THEN LEFT(@table, LEN(@table) - 2)
            WHEN @table LIKE N'%s' AND @table NOT LIKE N'%ss'   THEN LEFT(@table, LEN(@table) - 1)
            ELSE @table END;

    /* ---------- 3. columns ---------- */
    DECLARE @cols TABLE (
        ColumnId   INT,
        Name       SYSNAME,
        Cs         NVARCHAR(30),
        CsBase     NVARCHAR(30),
        IsNullable BIT,
        IsBase     BIT);

    INSERT INTO @cols (ColumnId, Name, Cs, CsBase, IsNullable, IsBase)
    SELECT c.column_id, c.name,
           x.CsBase + CASE WHEN c.is_nullable = 1 AND x.CsBase <> N'object' THEN N'?' ELSE N'' END,
           x.CsBase, c.is_nullable,
           CASE WHEN c.name IN (N'Id', N'IsActive', N'CreatedAt', N'UpdatedAt', N'RowVersion') THEN 1 ELSE 0 END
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
            WHEN N'varbinary' THEN N'byte[]'  WHEN N'binary' THEN N'byte[]'  WHEN N'timestamp' THEN N'byte[]'
            ELSE N'object' END AS CsBase) x
    WHERE c.object_id = @oid;

    -- A table that has all five audit columns inherits AuditableEntity (Id, IsActive, CreatedAt, UpdatedAt, RowVersion).
    DECLARE @useBase BIT = CASE WHEN (SELECT COUNT(*) FROM @cols WHERE IsBase = 1) = 5 THEN 1 ELSE 0 END;

    /* ---------- 4. properties ---------- */
    DECLARE @sep8 NVARCHAR(20) = NCHAR(10) + REPLICATE(N' ', 8);
    DECLARE @props NVARCHAR(MAX), @navProps NVARCHAR(MAX);

    SELECT @props = STRING_AGG(CAST(CONCAT(
            N'public ', Cs, N' ', Name, N' { get; set; }',
            CASE WHEN Cs = N'string'  THEN N' = "";'
                 WHEN Cs = N'byte[]'  THEN N' = [];'
                 WHEN Name = N'IsActive' AND Cs = N'bool' THEN N' = true;' END
        ) AS NVARCHAR(MAX)), @sep8) WITHIN GROUP (ORDER BY ColumnId)
    FROM @cols WHERE @useBase = 0 OR IsBase = 0;

    -- Navigation property for every single-column foreign key (WarehouseId -> Warehouse).
    SELECT @navProps = STRING_AGG(CAST(CONCAT(
            N'public ', re.RefEntity, CASE WHEN c.IsNullable = 1 THEN N'?' ELSE N'' END, N' ', nv.NavName, N' { get; set; }',
            CASE WHEN c.IsNullable = 0 THEN N' = null!;' END
        ) AS NVARCHAR(MAX)), @sep8) WITHIN GROUP (ORDER BY c.ColumnId)
    FROM sys.foreign_key_columns fkc
    JOIN sys.tables rt ON rt.object_id = fkc.referenced_object_id
    JOIN @cols c ON c.ColumnId = fkc.parent_column_id
    CROSS APPLY (SELECT CASE
            WHEN rt.name LIKE N'%ies'                          THEN LEFT(rt.name, LEN(rt.name) - 3) + N'y'
            WHEN rt.name LIKE N'%sses'                         THEN LEFT(rt.name, LEN(rt.name) - 2)
            WHEN rt.name LIKE N'%s' AND rt.name NOT LIKE N'%ss' THEN LEFT(rt.name, LEN(rt.name) - 1)
            ELSE rt.name END AS RefEntity) re
    CROSS APPLY (SELECT CASE WHEN c.Name LIKE N'%Id' AND LEN(c.Name) > 2
                             THEN LEFT(c.Name, LEN(c.Name) - 2) ELSE re.RefEntity END AS NavName) nv
    WHERE fkc.parent_object_id = @oid
      AND (SELECT COUNT(*) FROM sys.foreign_key_columns x WHERE x.constraint_object_id = fkc.constraint_object_id) = 1;

    DECLARE @body NVARCHAR(MAX) = COALESCE(@props, N'')
        + CASE WHEN @navProps IS NULL THEN N'' ELSE NCHAR(10) + @sep8 + @navProps END;

    DECLARE @code NVARCHAR(MAX) = N'// ===== StockApp.Data/Entities/' + @EntityName + N'.cs =====
namespace StockApp.Data.Entities
{
    public class ' + @EntityName + CASE WHEN @useBase = 1 THEN N' : AuditableEntity' ELSE N'' END + N'
    {
        ' + @body + N'
    }
}

// ===== StockApp.Data/AppDbContext.cs =====
// DbSet<' + @EntityName + N'> ' + @table + N' => Set<' + @EntityName + N'>();
// Add table mapping and relations in OnModelCreating (max lengths, unique indexes, HasOne/WithMany).';

    SET @code = REPLACE(@code, NCHAR(13), N'');

    /* ---------- output one row per line ---------- */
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

CREATE OR ALTER PROCEDURE dbo.usp_GenerateDto
    @TableName  SYSNAME,
    @EntityName SYSNAME = NULL
AS
BEGIN
    SET NOCOUNT ON;

    /* ---------- 1. find the table (exact name, or + s / es / ies) ---------- */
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
        THROW 50001, N'Table not found in schema dbo. Check the table name.', 1;

    DECLARE @oid INT = OBJECT_ID(N'dbo.' + QUOTENAME(@table));

    /* ---------- 2. entity name (singular) ---------- */
    IF NULLIF(@EntityName, N'') IS NULL
        SET @EntityName = CASE
            WHEN @table LIKE N'%ies'                            THEN LEFT(@table, LEN(@table) - 3) + N'y'
            WHEN @table LIKE N'%sses'                           THEN LEFT(@table, LEN(@table) - 2)
            WHEN @table LIKE N'%s' AND @table NOT LIKE N'%ss'   THEN LEFT(@table, LEN(@table) - 1)
            ELSE @table END;

    /* ---------- 3. columns ---------- */
    DECLARE @cols TABLE (
        ColumnId   INT,
        Name       SYSNAME,
        Cs         NVARCHAR(30),
        Kind       NVARCHAR(10),
        IsNullable BIT,
        IsPk       BIT,
        HasDefault BIT,
        MaxChars   INT,
        IsDto      BIT);

    INSERT INTO @cols (ColumnId, Name, Cs, Kind, IsNullable, IsPk, HasDefault, MaxChars, IsDto)
    SELECT c.column_id, c.name,
           x.CsBase + CASE WHEN c.is_nullable = 1 AND x.CsBase <> N'object' THEN N'?' ELSE N'' END,
           x.Kind, c.is_nullable,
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
            ELSE N'other' END AS Kind) x
    LEFT JOIN (SELECT ic.column_id
               FROM sys.indexes i
               JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
               WHERE i.object_id = @oid AND i.is_primary_key = 1) pk ON pk.column_id = c.column_id
    WHERE c.object_id = @oid;

    /* ---------- 4. properties ---------- */
    DECLARE @sepBlank NVARCHAR(10) = NCHAR(10) + NCHAR(10);
    DECLARE @props NVARCHAR(MAX);

    SELECT @props = STRING_AGG(CAST(CONCAT(
            CASE WHEN Kind = N'string' AND IsNullable = 0 AND HasDefault = 0 AND IsPk = 0
                 THEN N'        [Required]' + NCHAR(10) END,
            CASE WHEN MaxChars IS NOT NULL
                 THEN N'        [StringLength(' + CAST(MaxChars AS NVARCHAR(10)) + N')]' + NCHAR(10) END,
            N'        public ', Cs, N' ', Name, N' { get; set; }',
            CASE WHEN Kind = N'string' AND IsNullable = 0 THEN N' = "";'
                 WHEN Name = N'IsActive' AND Kind = N'bool' THEN N' = true;' END
        ) AS NVARCHAR(MAX)), @sepBlank) WITHIN GROUP (ORDER BY ColumnId)
    FROM @cols WHERE IsDto = 1;

    DECLARE @code NVARCHAR(MAX) = N'// ===== StockApp.Shared/Dtos/' + @EntityName + N'Dto.cs =====
using System.ComponentModel.DataAnnotations;

namespace StockApp.Shared.Dtos
{
    public class ' + @EntityName + N'Dto
    {
' + COALESCE(@props, N'') + N'
    }
}';

    SET @code = REPLACE(@code, NCHAR(13), N'');

    /* ---------- output one row per line ---------- */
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
        THROW 50001, N'Table not found in schema dbo. Check the table name.', 1;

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
        THROW 50001, N'The table must have exactly one primary key column (composite keys are not supported).', 1;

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

    SET @filters      = COALESCE(@filters,      N'// (no filterable columns)');
    SET @dtoInit      = COALESCE(@dtoInit,      N'');
    SET @createInit   = COALESCE(@createInit,   N'');
    SET @updateAssign = COALESCE(@updateAssign, N'');
    SET @dtoProps     = COALESCE(@dtoProps,     N'');

    DECLARE @deleteBody NVARCHAR(MAX) = CASE WHEN @softDelete = 1
        THEN N'            // Deactivated, not deleted, so transaction history stays intact.
            entity.IsActive = false;
            await db.SaveChangesAsync();
            return NoContent();'
        ELSE N'            db.' + @table + N'.Remove(entity);
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Data cannot be deleted because it is still in use." });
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
        // Roles allowed to create, update and deactivate records.
        private const string EditRole = "Administrator";

        // Columns that can be filtered from the page (key = Field in FilterCriterion).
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
        /// <summary>All records without filters (for dropdowns on other pages).</summary>
        [HttpGet("get-all")]
        public async Task<List<@E@Dto>> GetAll() =>
            await db.@T@
                .AsNoTracking()
                @ORDERBY@
                .Select(ToDto)
                .ToListAsync();

        /// <summary>List with per-column filters and paging, processed in SQL.</summary>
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

        [HttpGet("get-by-id/@RCON@")]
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
        [HttpPost("create")]
        [Authorize(Roles = EditRole)]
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
                return Conflict(new { message = "Data could not be saved. Make sure the code or name is not already in use." });
            }

            dto.@PK@ = entity.@PK@;
            return CreatedAtAction(nameof(GetById), new { id = entity.@PK@ }, dto);
        }

        [HttpPut("update/@RCON@")]
        [Authorize(Roles = EditRole)]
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
                return Conflict(new { message = "Data could not be saved. Make sure the code or name is not already in use." });
            }

            return NoContent();
        }

        /// <summary>Deactivates the record when the table has IsActive, otherwise deletes it.</summary>
        [HttpDelete("delete/@RCON@")]
        [Authorize(Roles = EditRole)]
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

-- Example:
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
        THROW 50001, N'Table not found in schema dbo. Check the table name.', 1;

    DECLARE @oid INT = OBJECT_ID(N'dbo.' + QUOTENAME(@table));

    /* ---------- 2. nama entity (tunggal) dan route ---------- */
    IF NULLIF(@EntityName, N'') IS NULL
        SET @EntityName = CASE
            WHEN @table LIKE N'%ies'                            THEN LEFT(@table, LEN(@table) - 3) + N'y'
            WHEN @table LIKE N'%sses'                           THEN LEFT(@table, LEN(@table) - 2)
            WHEN @table LIKE N'%s' AND @table NOT LIKE N'%ss'   THEN LEFT(@table, LEN(@table) - 1)
            ELSE @table END;

    -- PurchaseOrders -> purchase-orders (same as usp_GenerateController)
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
        THROW 50001, N'The table must have exactly one primary key column (composite keys are not supported).', 1;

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
            await http.GetFromJsonAsync<List<@E@Dto>>($"{Url}/get-all") ?? [];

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
            var response = await http.GetAsync($"{Url}/get-by-id/{id}");
            if (response.StatusCode == HttpStatusCode.NotFound) return null;

            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<@E@Dto>();
        }

        public async Task<@E@Dto> CreateAsync(@E@Dto dto)
        {
            var response = await http.PostAsJsonAsync($"{Url}/create", dto);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<@E@Dto>() ?? dto;
        }

        public async Task UpdateAsync(@PKCS@ id, @E@Dto dto)
        {
            var response = await http.PutAsJsonAsync($"{Url}/update/{id}", dto);
            await EnsureSuccessAsync(response);
        }

        public async Task DeleteAsync(@PKCS@ id)
        {
            var response = await http.DeleteAsync($"{Url}/delete/{id}");
            await EnsureSuccessAsync(response);
        }

        // API errors (e.g. 409 code already in use) are thrown as ready-to-display messages.
        private static async Task EnsureSuccessAsync(HttpResponseMessage response)
        {
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(await ApiError.ReadAsync(response));
        }
    }
}

// ===== Register in StockApp.Web/Program.cs =====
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
        THROW 50001, N'Table not found in schema dbo. Check the table name.', 1;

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
        THROW 50001, N'The table must have exactly one primary key column (composite keys are not supported).', 1;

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


-- Example: all five generators for one table
-- EXEC dbo.usp_GenerateEntity            @TableName = 'Warehouses';
-- EXEC dbo.usp_GenerateDto               @TableName = 'Warehouses';
-- EXEC dbo.usp_GenerateController        @TableName = 'Warehouses';
-- EXEC dbo.usp_GenerateServiceInterface  @TableName = 'Warehouses';
-- EXEC dbo.usp_GenerateService           @TableName = 'Warehouses';

PRINT N'Selesai: database StockApp siap. Login: admin / Admin123!';
SET NOEXEC OFF;
GO

-- Cek cepat:
-- SELECT name FROM sys.tables ORDER BY name;
-- SELECT u.UserName, e.Nik, e.Name, e.Role FROM dbo.UserAuth u JOIN dbo.Employees e ON e.Id = u.EmployeeId;