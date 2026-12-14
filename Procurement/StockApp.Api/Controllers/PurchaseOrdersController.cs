using System.Data;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StockApp.Api.Querying;
using StockApp.Data;
using StockApp.Data.Entities;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;

namespace StockApp.Api.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/purchase-orders")]
    public class PurchaseOrdersController(AppDbContext db) : ControllerBase
    {
        // Roles allowed to create, change, approve and cancel purchase orders.
        private const string EditRoles = "Administrator,Pembelian";

        private const string VatParameter = "VATPCT";
        private const decimal DefaultVatPercent = 11m;
        private const decimal MaxAmount = 9_999_999_999_999m;

        private const string Draft = "Draft";
        private const string Approved = "Approved";
        private const string Cancelled = "Cancelled";

        private static readonly Dictionary<string, FilterField<PurchaseOrder>> FilterColumns =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["poNumber"] = FilterFields.Text<PurchaseOrder>(x => x.PoNumber),
                ["supplier"] = FilterFields.Text<PurchaseOrder>(x => x.Supplier.Name),
                ["orderDate"] = FilterFields.Date<PurchaseOrder>(x => x.OrderDate),
                ["expectedDate"] = FilterFields.Date<PurchaseOrder>(x => x.ExpectedDate ?? x.OrderDate),
                ["orderType"] = FilterFields.Text<PurchaseOrder>(x => x.OrderType),
                ["status"] = FilterFields.Text<PurchaseOrder>(x => x.Status),
            };

        // ---------------- read ----------------

        /// <summary>List with per-column filters and paging. Newest first. No lines, only the totals.</summary>
        [HttpPost("search")]
        public async Task<ActionResult<PagedResult<PurchaseOrderDto>>> Search(PagedRequest request)
        {
            var page = Math.Max(request.Page, 1);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);

            IQueryable<PurchaseOrder> query = db.PurchaseOrders.AsNoTracking();
            try
            {
                query = query.ApplyFilters(request.Filters, FilterColumns);
            }
            catch (FilterException ex)
            {
                return BadRequest(new { message = ex.Message });
            }

            var total = await query.CountAsync();

            var rows = await query
                .OrderByDescending(x => x.OrderDate).ThenByDescending(x => x.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new
                {
                    x.Id,
                    x.PoNumber,
                    x.SupplierId,
                    SupplierName = x.Supplier.Name,
                    x.OrderDate,
                    x.ExpectedDate,
                    x.OrderType,
                    x.IncludeVat,
                    x.VatPercent,
                    x.Status,
                    x.Notes,
                    x.CreatedBy,
                    x.CreatedAt,
                    x.ApprovedBy,
                    x.ApprovedAt,
                    // Rounded per line, the same way PurchaseOrderLineDto.LineTotal does, so the list and the form show the same total.
                    Subtotal = x.Lines.Sum(l => (decimal?)Math.Round(l.Quantity * l.UnitPrice, 2)) ?? 0m,
                })
                .ToListAsync();

            var items = rows.Select(r =>
            {
                var dto = new PurchaseOrderDto
                {
                    Id = r.Id,
                    PoNumber = r.PoNumber,
                    SupplierId = r.SupplierId,
                    SupplierName = r.SupplierName,
                    OrderDate = r.OrderDate,
                    ExpectedDate = r.ExpectedDate,
                    OrderType = r.OrderType,
                    IncludeVat = r.IncludeVat,
                    VatPercent = r.VatPercent,
                    Status = r.Status,
                    Notes = r.Notes,
                    CreatedBy = r.CreatedBy,
                    CreatedAt = r.CreatedAt,
                    ApprovedBy = r.ApprovedBy,
                    ApprovedAt = r.ApprovedAt,
                };
                Totals(dto, r.Subtotal);
                return dto;
            }).ToList();

            return new PagedResult<PurchaseOrderDto> { Items = items, TotalCount = total };
        }

        [HttpGet("get-by-id/{id:int}")]
        public async Task<ActionResult<PurchaseOrderDto>> GetById(int id)
        {
            var dto = await LoadAsync(id);
            if (dto is null) return NotFound();
            return dto;
        }

        // ---------------- write ----------------

        [HttpPost("create")]
        [Authorize(Roles = EditRoles)]
        public async Task<ActionResult<PurchaseOrderDto>> Create(PurchaseOrderDto dto)
        {
            var error = await ValidateAsync(dto, isNew: true);
            if (error is not null) return BadRequest(new { message = error });

            var vat = dto.IncludeVat ? await VatPercentAsync() : 0m;
            var now = DateTime.UtcNow;
            var user = CurrentUser();

            await using var tx = await db.Database.BeginTransactionAsync();

            var number = await NextNumberAsync(now.Year);
            var entity = new PurchaseOrder
            {
                PoNumber = number,
                SupplierId = dto.SupplierId,
                OrderDate = dto.OrderDate.Date,
                ExpectedDate = dto.ExpectedDate!.Value.Date,
                OrderType = dto.OrderType,
                IncludeVat = dto.IncludeVat,
                VatPercent = vat,
                Status = Draft,
                Notes = Clean(dto.Notes),
                CreatedBy = user,
                CreatedAt = now,
                Lines = dto.Lines.Select(ToEntity).ToList(),
            };
            db.PurchaseOrders.Add(entity);

            try
            {
                await db.SaveChangesAsync();
                await tx.CommitAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "The purchase order could not be saved. Check the products: each product can only be on one line." });
            }

            var saved = await LoadAsync(entity.Id);
            return CreatedAtAction(nameof(GetById), new { id = entity.Id }, saved);
        }

        /// <summary>Only a Draft can be changed. The order type cannot be changed.</summary>
        [HttpPut("update/{id:int}")]
        [Authorize(Roles = EditRoles)]
        public async Task<IActionResult> Update(int id, PurchaseOrderDto dto)
        {
            var entity = await db.PurchaseOrders.Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == id);
            if (entity is null) return NotFound();

            if (entity.Status != Draft)
                return BadRequest(new { message = $"Only a Draft purchase order can be changed. This one is {entity.Status}." });

            dto.OrderType = entity.OrderType;   // fixed after creation
            var error = await ValidateAsync(dto, isNew: false);
            if (error is not null) return BadRequest(new { message = error });

            entity.SupplierId = dto.SupplierId;
            entity.OrderDate = dto.OrderDate.Date;
            entity.ExpectedDate = dto.ExpectedDate!.Value.Date;
            entity.Notes = Clean(dto.Notes);
            entity.VatPercent = dto.IncludeVat ? (entity.IncludeVat && entity.VatPercent > 0 ? entity.VatPercent : await VatPercentAsync()) : 0m;
            entity.IncludeVat = dto.IncludeVat;
            entity.UpdatedBy = CurrentUser();
            entity.UpdatedAt = DateTime.UtcNow;

            // Lines: update the ones that stay (by Id), add the new ones, remove the others.
            var keep = dto.Lines.Where(l => l.Id != 0).Select(l => l.Id).ToHashSet();
            foreach (var gone in entity.Lines.Where(l => !keep.Contains(l.Id)).ToList())
                db.PurchaseOrderLines.Remove(gone);

            foreach (var line in dto.Lines)
            {
                var existing = line.Id == 0 ? null : entity.Lines.FirstOrDefault(l => l.Id == line.Id);
                if (existing is null)
                {
                    entity.Lines.Add(ToEntity(line));
                    continue;
                }
                existing.ItemId = entity.OrderType == "Goods" ? line.ItemId : null;
                existing.Description = Clean(line.Description);
                existing.Quantity = line.Quantity;
                existing.UnitPrice = line.UnitPrice;
            }

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "The purchase order could not be saved. Check the products: each product can only be on one line." });
            }

            return NoContent();
        }

        /// <summary>Draft -> Approved.</summary>
        [HttpPost("approve/{id:int}")]
        [Authorize(Roles = EditRoles)]
        public async Task<IActionResult> Approve(int id)
        {
            var entity = await db.PurchaseOrders.Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == id);
            if (entity is null) return NotFound();

            if (entity.Status != Draft)
                return BadRequest(new { message = $"Only a Draft purchase order can be approved. This one is {entity.Status}." });
            if (entity.Lines.Count == 0)
                return BadRequest(new { message = "Add at least one line before approving." });

            entity.Status = Approved;
            entity.ApprovedBy = CurrentUser();
            entity.ApprovedAt = DateTime.UtcNow;
            entity.UpdatedBy = entity.ApprovedBy;
            entity.UpdatedAt = entity.ApprovedAt;
            await db.SaveChangesAsync();
            return NoContent();
        }

        /// <summary>Draft or Approved -> Cancelled. Not possible after goods were received.</summary>
        [HttpPost("cancel/{id:int}")]
        [Authorize(Roles = EditRoles)]
        public async Task<IActionResult> Cancel(int id)
        {
            var entity = await db.PurchaseOrders.FirstOrDefaultAsync(x => x.Id == id);
            if (entity is null) return NotFound();

            if (entity.Status is not (Draft or Approved))
                return BadRequest(new { message = $"A purchase order that is {entity.Status} cannot be cancelled." });

            entity.Status = Cancelled;
            entity.UpdatedBy = CurrentUser();
            entity.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return NoContent();
        }

        // ---------------- helpers ----------------

        private async Task<PurchaseOrderDto?> LoadAsync(int id)
        {
            var po = await db.PurchaseOrders.AsNoTracking()
                .Include(x => x.Supplier)
                .Include(x => x.Lines).ThenInclude(l => l.Item)
                .FirstOrDefaultAsync(x => x.Id == id);
            if (po is null) return null;

            var dto = new PurchaseOrderDto
            {
                Id = po.Id,
                PoNumber = po.PoNumber,
                SupplierId = po.SupplierId,
                SupplierName = po.Supplier.Name,
                OrderDate = po.OrderDate,
                ExpectedDate = po.ExpectedDate,
                OrderType = po.OrderType,
                IncludeVat = po.IncludeVat,
                VatPercent = po.VatPercent,
                Status = po.Status,
                Notes = po.Notes,
                CreatedBy = po.CreatedBy,
                CreatedAt = po.CreatedAt,
                ApprovedBy = po.ApprovedBy,
                ApprovedAt = po.ApprovedAt,
                Lines = po.Lines.OrderBy(l => l.Id).Select(l => new PurchaseOrderLineDto
                {
                    Id = l.Id,
                    ItemId = l.ItemId,
                    ItemCode = l.Item?.Code,
                    ItemName = l.Item?.Name,
                    Unit = l.Item?.Unit,
                    Description = l.Description,
                    Quantity = l.Quantity,
                    UnitPrice = l.UnitPrice,
                }).ToList(),
            };
            Totals(dto, dto.Lines.Sum(l => l.LineTotal));
            return dto;
        }

        private static void Totals(PurchaseOrderDto dto, decimal subtotal)
        {
            dto.Subtotal = Math.Round(subtotal, 2, MidpointRounding.AwayFromZero);
            dto.VatAmount = dto.IncludeVat
                ? Math.Round(dto.Subtotal * dto.VatPercent / 100m, 2, MidpointRounding.AwayFromZero)
                : 0m;
            dto.Total = dto.Subtotal + dto.VatAmount;
        }

        private static PurchaseOrderLine ToEntity(PurchaseOrderLineDto l) => new()
        {
            ItemId = l.ItemId,
            Description = Clean(l.Description),
            Quantity = l.Quantity,
            UnitPrice = l.UnitPrice,
        };

        private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

        private string CurrentUser() => User.FindFirst("name")?.Value ?? "system";

        private async Task<decimal> VatPercentAsync()
        {
            var value = await db.AppParameterValues
                .Where(v => v.IsActive && v.Parameter.IsActive && v.Parameter.Code == VatParameter)
                .OrderBy(v => v.SortOrder).ThenBy(v => v.Id)
                .Select(v => v.Value)
                .FirstOrDefaultAsync();

            return decimal.TryParse(value, System.Globalization.NumberStyles.Number,
                       System.Globalization.CultureInfo.InvariantCulture, out var pct) && pct is >= 0 and <= 100
                ? pct
                : DefaultVatPercent;
        }

        /// <summary>PO-2026-0001. Runs in the same transaction as the insert, so numbers are never duplicated.</summary>
        private async Task<string> NextNumberAsync(int year)
        {
            var number = new SqlParameter("@Number", SqlDbType.NVarChar, 30) { Direction = ParameterDirection.Output };
            await db.Database.ExecuteSqlRawAsync(
                "EXEC dbo.usp_NextDocumentNumber @Prefix, @Year, @Number OUTPUT",
                new SqlParameter("@Prefix", "PO"), new SqlParameter("@Year", year), number);
            return (string)number.Value;
        }

        private async Task<string?> ValidateAsync(PurchaseOrderDto dto, bool isNew)
        {
            if (dto.OrderType is not ("Goods" or "Service"))
                return "Order type must be Goods or Service.";

            var supplier = await db.Suppliers.AsNoTracking().Where(s => s.Id == dto.SupplierId)
                .Select(s => new { s.IsActive }).FirstOrDefaultAsync();
            if (supplier is null) return "Choose a supplier.";
            if (!supplier.IsActive && isNew) return "The supplier is inactive.";

            if (dto.OrderDate.Year < 2000) return "Enter the order date.";
            if (dto.ExpectedDate is null) return "Enter the expected delivery date.";
            if (dto.ExpectedDate.Value.Date < dto.OrderDate.Date) return "The expected date cannot be before the order date.";

            if (dto.Notes is { Length: > 500 }) return "Notes can be at most 500 characters.";

            if (dto.Lines.Count == 0) return "Add at least one line.";
            if (dto.Lines.Count > 200) return "A purchase order can have at most 200 lines.";

            var goods = dto.OrderType == "Goods";
            var number = 0;
            foreach (var l in dto.Lines)
            {
                number++;
                if (l.Quantity <= 0) return $"Line {number}: quantity must be greater than 0.";
                if (l.UnitPrice < 0) return $"Line {number}: unit price cannot be negative.";
                if (l.Quantity > MaxAmount || l.UnitPrice > MaxAmount || l.Quantity * l.UnitPrice > MaxAmount)
                    return $"Line {number}: the amount is too large.";
                if (l.Description is { Length: > 300 }) return $"Line {number}: description can be at most 300 characters.";

                if (goods)
                {
                    if (l.ItemId is null) return $"Line {number}: choose a product.";
                }
                else
                {
                    l.ItemId = null;
                    if (string.IsNullOrWhiteSpace(l.Description)) return $"Line {number}: describe the service.";
                }
            }

            if (goods)
            {
                var ids = dto.Lines.Select(l => l.ItemId!.Value).ToList();
                if (ids.Distinct().Count() != ids.Count) return "Each product can only be on one line.";

                var active = await db.Items.AsNoTracking().Where(i => ids.Contains(i.Id)).Select(i => new { i.Id, i.IsActive }).ToListAsync();
                if (active.Count != ids.Count) return "One of the products does not exist.";

                // A product that was already on this PO may have been deactivated since: keep it. New lines need an active product.
                var existingIds = dto.Lines.Where(l => l.Id != 0).Select(l => l.ItemId!.Value).ToHashSet();
                var inactive = active.FirstOrDefault(i => !i.IsActive && !existingIds.Contains(i.Id));
                if (inactive is not null) return "One of the products is inactive.";
            }

            return null;
        }
    }
}